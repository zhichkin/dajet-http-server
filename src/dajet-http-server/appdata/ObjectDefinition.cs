using DaJet.TypeSystem;

namespace DaJet.Http.Model
{
    public sealed class ObjectDefinition
    {
        public Guid Uuid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string DbName { get; set; } = string.Empty;
        public List<PropertyDefinition> Properties { get; set; } = new();
        public List<EntityDefinition> Entities { get; set; } = new();
        public Dictionary<string, Guid> Values { get; set; } = new();
        public override string ToString()
        {
            return $"[{DbName}] {Name}";
        }
    }
}