namespace SqlConnnectedLite.Models;

public enum DatabaseKind
{
    Sqlite,
    SqlServer,
    MySql
}

public sealed record ConnectionProfile(
    DatabaseKind Kind,
    string Server,
    int Port,
    string Database,
    string Username,
    string Password,
    bool UseWindowsAuthentication,
    bool TrustServerCertificate);
