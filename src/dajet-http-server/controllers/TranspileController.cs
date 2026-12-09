using DaJet.Http.Model;
using DaJet.Json;
using DaJet.Metadata;
using DaJet.Scripting;
using DaJet.Scripting.Model;
using DaJet.TypeSystem;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Npgsql;
using System.Collections;
using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using MetadataCache = DaJet.Metadata.MetadataProvider;

namespace DaJet.Http.Server
{
    [ApiController]
    [Route("transpile")]
    public class TranspileController : ControllerBase
    {
        private readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
        };
        public TranspileController()
        {
            JsonOptions.Converters.Add(new EntityJsonConverter());
            JsonOptions.Converters.Add(new DataTypeJsonConverter());
            JsonOptions.Converters.Add(new DataObjectJsonConverter());
        }

        [HttpPost("")]
        public async Task<ActionResult> Transpile()
        {
            DataObject parameters;

            try
            {
                parameters = await HttpContext.Request.GetParametersFromBody();
            }
            catch
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, "Failed to get parameters from request body");
            }

            if (!(parameters.TryGetValue("database", out object value1) && value1 is string database))
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, $"Database name is not provided");
            }

            MetadataProvider provider;

            try
            {
                provider = MetadataCache.Get(in database);
            }
            catch (Exception exception)
            {
                return CreateErrorResult(HttpStatusCode.NotFound, exception.Message);
            }

            if (provider is null)
            {
                return CreateErrorResult(HttpStatusCode.NotFound, $"Database '{database}' is not found");
            }

            if (!(parameters.TryGetValue("script", out object value2) && value2 is string script))
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, $"Script is not provided");
            }

            if (string.IsNullOrWhiteSpace(script))
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, "Script is empty");
            }

            if (!(parameters.TryGetValue("parameters", out object value3) && value3 is DataObject input))
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, $"Script parameters is not provided");
            }

            Parser parser = new();

            if (!parser.TryParse(in script, out Script query, out string error))
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, error);
            }

            if (!query.IsReadOnly)
            {
                return CreateErrorResult(HttpStatusCode.BadRequest, "Read-only mode violation");
            }

            ContentResult result;

            try
            {
                Script model = AssembleScript(in database, in query, in input);

                model = new ScriptBuilder().FromScript(in model).Build();

                result = CreateSuccessResult(in model, in input);
            }
            catch (Exception exception)
            {
                result = CreateErrorResult(HttpStatusCode.BadRequest, exception.Message);
            }

            return result;
        }
        private ContentResult CreateErrorResult(HttpStatusCode code, string message)
        {
            QueryResponse response = new()
            {
                Success = false,
                Message = message,
                Result = null
            };

            string json = JsonSerializer.Serialize(response, JsonOptions);

            ContentResult result = Content(json, "application/json", Encoding.UTF8);

            result.StatusCode = (int)code;

            return result;
        }
        private static Script AssembleScript(in string database, in Script query, in DataObject input)
        {
            Script script = new();

            foreach (var parameter in input)
            {
                DeclareStatement declare = new()
                {
                    Identifier = string.Format("@{0}", parameter.Key)
                };

                object value = parameter.Value;

                declare.Type = DataType.FromType(value.GetType());

                script.Statements.Add(declare);
            }

            string outputTable = "@query_output_table";

            script.Statements.Add(new DeclareStatement()
            {
                Type = DataType.Array(),
                Identifier = outputTable
            });

            UseStatement use = new() { Source = database };

            SelectExpression output = null;

            foreach (SyntaxNode statement in query.Statements)
            {
                if (statement is not SelectStatement select)
                {
                    throw new InvalidOperationException("Any statements, except SELECT, are not supported");
                }
                else
                {
                    use.Statements.Add(select);
                    
                    output = GetSelectExpression(in select);
                }
            }

            if (output is null)
            {
                throw new InvalidOperationException("SELECT statement is missing");
            }

            output.Into = new IntoClause()
            {
                Value = new VariableReference()
                {
                    Identifier = outputTable
                }
            };

            script.Statements.Add(use);

            script.Statements.Add(new ReturnStatement()
            {
                Expression = new VariableReference()
                {
                    Identifier = outputTable
                }
            });

            return script;
        }
        private static SelectExpression GetSelectExpression(in SelectStatement statement)
        {
            if (statement.Expression is SelectExpression select)
            {
                return select;
            }
            
            if (statement.Expression is TableUnionOperator union)
            {
                return union.Expression1 as SelectExpression;
            }

            return null;
        }
        private ContentResult CreateSuccessResult(in Script script, in DataObject input)
        {
            TranspileResponse response = new()
            {
                Success = true,
                Message = string.Empty
            };

            QueryContext query = new(in input);

            List<SqlStatement> statements = script.GetStatements<SqlStatement>();

            foreach (SqlStatement statement in statements)
            {
                TranspileResult result = new()
                {
                    Database = statement.Use?.Source,
                    Dialect = statement.Dialect.ToString()
                };

                if (!query.TryPrepare(in statement, out DbCommand command, out string error))
                {
                    response.Success = false;
                    response.Message = error;
                    break;
                }

                result.Sql = command.CommandText;

                if (command is SqlCommand ms_command)
                {
                    ProcessTranspileResult(in ms_command, in statement, in result);
                }
                else if (command is NpgsqlCommand pg_command)
                {
                    ProcessTranspileResult(in pg_command, in statement, in result);
                }
                else
                {
                    response.Success = false;
                    response.Message = $"Unsupported SQL command type: {command.GetType()}.";
                    break;
                }

                response.Result.Add(result);
            }

            string json = JsonSerializer.Serialize(response, JsonOptions);

            ContentResult content = Content(json, "application/json", Encoding.UTF8);

            content.StatusCode = response.Success
                        ? (int)HttpStatusCode.OK
                        : (int)HttpStatusCode.BadRequest;

            return content;
        }
        private static void ProcessTranspileResult(in SqlCommand command, in SqlStatement statement, in TranspileResult result)
        {
            int current = -1;
            SyntaxNode source = null;

            foreach (SqlParameter parameter in command.Parameters)
            {
                string parameterName = parameter.ParameterName;

                if (!parameterName.Contains('_') || parameterName.EndsWith("_0"))
                {
                    current++;

                    if (current < statement.Input.Count)
                    {
                        source = statement.Input[current];
                    }
                }

                QueryParameter input = new()
                {
                    Name = parameterName,
                    Type = parameter.SqlDbType.ToString().ToLowerInvariant(),
                    Value = ParameterValueToString(parameter.Value),
                    Source = source is not null ? source.ToString() : string.Empty
                };

                result.Input.Add(input);
            }
        }
        private static void ProcessTranspileResult(in NpgsqlCommand command, in SqlStatement statement, in TranspileResult result)
        {
            int count = 0;
            SyntaxNode source = null;

            foreach (NpgsqlParameter parameter in command.Parameters)
            {
                if (count < statement.Input.Count)
                {
                    source = statement.Input[count];
                }

                count++;

                QueryParameter input = new()
                {
                    Name = $"${count}",
                    Type = parameter.DataTypeName,
                    Value = ParameterValueToString(parameter.Value),
                    Source = source is not null ? source.ToString() : string.Empty
                };

                result.Input.Add(input);
            }
        }
        private static string ParameterValueToString(in object value)
        {
            string result;

            if (value is DBNull || value is null)
            {
                result = "NULL";
            }
            else if (value is bool boolean)
            {
                result = boolean ? "TRUE" : "FALSE";
            }
            else if (value is decimal numeric)
            {
                result = numeric.ToString(CultureInfo.InvariantCulture);
            }
            else if (value is int integer)
            {
                result = integer.ToString(CultureInfo.InvariantCulture);
            }
            else if (value is DateTime datetime)
            {
                result = datetime.ToString("yyyy-MM-dd HH:mm:ss");
            }
            else if (value is string text)
            {
                result = text;
            }
            else if (value is byte[] binary)
            {
                result = $"0x{Convert.ToHexString(binary)}";
            }
            else if (value is Guid uuid)
            {
                result = uuid.ToString("D");
            }
            else if (value is IEnumerable array)
            {
                IEnumerator enumerator = array.GetEnumerator();

                StringBuilder builder = new();

                while (enumerator.MoveNext())
                {
                    string item = ParameterValueToString(enumerator.Current);

                    if (builder.Length > 0)
                    {
                        builder.Append(',');
                    }

                    builder.Append(item);
                }

                result = builder.ToString();
            }
            else
            {
                result = value.ToString();
            }

            return result;
        }
    }
}