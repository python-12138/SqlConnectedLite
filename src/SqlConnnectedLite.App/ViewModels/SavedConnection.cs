using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json.Serialization;
using SqlConnnectedLite.Models;

namespace SqlConnnectedLite.ViewModels;

public sealed record SavedConnection(
    DatabaseKind Kind,
    string Server,
    int Port,
    string Database,
    string Username,
    bool UseWindowsAuthentication,
    bool TrustServerCertificate)
{
    [JsonIgnore]
    public ObservableCollection<string> Databases { get; } = new();

    [JsonIgnore]
    public string DisplayName => Kind == DatabaseKind.Sqlite
        ? $"SQLite - {Path.GetFileName(Database)}"
        : $"{(Kind == DatabaseKind.SqlServer ? "SQL Server" : "MySQL")} - {Server}:{Port}";
}
