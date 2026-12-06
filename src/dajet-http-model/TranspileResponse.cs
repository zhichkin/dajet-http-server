using System.Text.Json.Serialization;

namespace DaJet.Http.Model
{
    public sealed class TranspileResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("result")]
        public List<TranspileResult> Result { get; set; } = new();
    }
    public sealed class TranspileResult
    {
        [JsonPropertyName("database")]
        public string Database { get; set; } = string.Empty;

        [JsonPropertyName("dialect")]
        public string Dialect { get; set; } = string.Empty;

        [JsonPropertyName("sql")]
        public string Sql { get; set; } = string.Empty;

        [JsonPropertyName("input")]
        public List<QueryParameter> Input { get; set; } = new();
    }
    public sealed class QueryParameter
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;

        [JsonPropertyName("value")]
        public string Value { get; set; } = string.Empty;

        [JsonPropertyName("source")]
        public string Source { get; set; } = string.Empty;
    }
}