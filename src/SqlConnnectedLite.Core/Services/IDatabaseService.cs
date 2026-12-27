using System.Data;
using SqlConnnectedLite.Models;

namespace SqlConnnectedLite.Services;

public sealed record QueryResult(DataTable Data, int RowsAffected, bool HasResultSet);

public interface IDatabaseService : IDisposable
{
    Task TestConnectionAsync(ConnectionProfile profile, CancellationToken cancellationToken = default);
    Task ConnectAsync(ConnectionProfile profile, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DatabaseTable>> GetTablesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default);
    Task SelectDatabaseAsync(string database, CancellationToken cancellationToken = default);
    Task<QueryResult> ExecuteSqlAsync(string sql, CancellationToken cancellationToken = default);
    Task<string> GetExecutionPlanAsync(string sql, CancellationToken cancellationToken = default);
    void Disconnect();
}
