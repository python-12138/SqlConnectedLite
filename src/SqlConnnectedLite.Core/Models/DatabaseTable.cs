namespace SqlConnnectedLite.Models;

public sealed record DatabaseTable(string SchemaName, string Name)
{
    public string DisplayName => $"{SchemaName}.{Name}";
}
