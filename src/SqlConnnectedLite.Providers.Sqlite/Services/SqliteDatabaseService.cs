using System.Data;
using System.Text;
using Microsoft.Data.Sqlite;
using SqlConnnectedLite.Models;

namespace SqlConnnectedLite.Services;

public sealed class SqliteDatabaseService : IDatabaseService
{
    private SqliteConnection? _connection;

    public async Task TestConnectionAsync(ConnectionProfile profile, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(CreateConnectionString(profile));
        await connection.OpenAsync(cancellationToken);
    }

    public async Task ConnectAsync(ConnectionProfile profile, CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(CreateConnectionString(profile));
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        var previousConnection = _connection;
        _connection = connection;
        if (previousConnection is not null)
        {
            await previousConnection.DisposeAsync();
        }
    }

    public async Task<IReadOnlyList<DatabaseTable>> GetTablesAsync(CancellationToken cancellationToken = default)
    {
        var connection = GetOpenConnection();
        const string sql = "SELECT 'main' AS SchemaName, name AS TableName FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";
        await using var command = new SqliteCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var tables = new List<DatabaseTable>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(new DatabaseTable(reader.GetString(0), reader.GetString(1)));
        }

        return tables;
    }

    public Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

    public Task SelectDatabaseAsync(string database, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("SQLite 数据库由连接的文件路径决定，请新建连接以打开其他数据库文件。");

    public async Task<QueryResult> ExecuteSqlAsync(string sql, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentException("SQL 语句不能为空。", nameof(sql));
        }

        var connection = GetOpenConnection();
        await using var command = new SqliteCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var hasResultSet = reader.FieldCount > 0;
        var data = new DataTable();
        if (hasResultSet)
        {
            data.Load(reader);
        }

        return new QueryResult(data, reader.RecordsAffected, hasResultSet);
    }

    public async Task<string> GetExecutionPlanAsync(string sql, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentException("SQL 语句不能为空。", nameof(sql));
        }

        var connection = GetOpenConnection();
        await using var command = new SqliteCommand($"EXPLAIN QUERY PLAN {sql.Trim().TrimEnd(';')}", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var plan = new StringBuilder("id\tparent\tdetail");
        var hasPlan = false;
        while (await reader.ReadAsync(cancellationToken))
        {
            plan.AppendLine()
                .Append(reader.GetValue(0)).Append('\t')
                .Append(reader.GetValue(1)).Append('\t')
                .Append(reader.GetValue(3));
            hasPlan = true;
        }

        if (!hasPlan)
        {
            throw new InvalidOperationException("SQLite 未返回执行计划。");
        }

        return plan.ToString();
    }

    public void Disconnect()
    {
        _connection?.Dispose();
        _connection = null;
    }

    public void Dispose() => Disconnect();

    private SqliteConnection GetOpenConnection()
    {
        if (_connection is null || _connection.State != ConnectionState.Open)
        {
            throw new InvalidOperationException("请先连接到 SQLite 数据库。");
        }

        return _connection;
    }

    private static string CreateConnectionString(ConnectionProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Database))
        {
            throw new ArgumentException("请选择或填写 SQLite 数据库文件路径。", nameof(profile));
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(profile.Database.Trim()),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };
        return builder.ConnectionString;
    }
}
