using System.Data;
using MySqlConnector;
using SqlConnnectedLite.Models;

namespace SqlConnnectedLite.Services;

public sealed class MySqlDatabaseService : IDatabaseService
{
    private MySqlConnection? _connection;

    public async Task TestConnectionAsync(ConnectionProfile profile, CancellationToken cancellationToken = default)
    {
        await using var connection = new MySqlConnection(CreateConnectionString(profile));
        await connection.OpenAsync(cancellationToken);
    }

    public async Task ConnectAsync(ConnectionProfile profile, CancellationToken cancellationToken = default)
    {
        var connection = new MySqlConnection(CreateConnectionString(profile));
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
        const string sql = "SELECT TABLE_SCHEMA, TABLE_NAME FROM information_schema.tables WHERE TABLE_SCHEMA = DATABASE() ORDER BY TABLE_NAME;";
        await using var command = new MySqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var tables = new List<DatabaseTable>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(new DatabaseTable(reader.GetString(0), reader.GetString(1)));
        }

        return tables;
    }

    public async Task<IReadOnlyList<string>> GetDatabasesAsync(CancellationToken cancellationToken = default)
    {
        var connection = GetOpenConnection();
        await using var command = new MySqlCommand("SHOW DATABASES;", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var databases = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            databases.Add(reader.GetString(0));
        }

        return databases;
    }

    public async Task SelectDatabaseAsync(string database, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new ArgumentException("数据库名称不能为空。", nameof(database));
        }

        await GetOpenConnection().ChangeDatabaseAsync(database, cancellationToken);
    }

    public async Task<QueryResult> ExecuteSqlAsync(string sql, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentException("SQL 语句不能为空。", nameof(sql));
        }

        var connection = GetOpenConnection();
        await using var command = new MySqlCommand(sql, connection);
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
        var explainSql = $"EXPLAIN FORMAT=JSON {sql.Trim().TrimEnd(';')}";
        await using var command = new MySqlCommand(explainSql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || reader.IsDBNull(0))
        {
            throw new InvalidOperationException("MySQL 未返回执行计划。");
        }

        return reader.GetString(0);
    }

    public void Disconnect()
    {
        _connection?.Dispose();
        _connection = null;
    }

    public void Dispose() => Disconnect();

    private MySqlConnection GetOpenConnection()
    {
        if (_connection is null || _connection.State != ConnectionState.Open)
        {
            throw new InvalidOperationException("请先连接到 MySQL 数据库。");
        }

        return _connection;
    }

    private static string CreateConnectionString(ConnectionProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Server))
        {
            throw new ArgumentException("服务器名称不能为空。", nameof(profile));
        }

        var builder = new MySqlConnectionStringBuilder
        {
            Server = profile.Server.Trim(),
            Port = checked((uint)profile.Port),
            Database = profile.Database.Trim(),
            UserID = profile.Username,
            Password = profile.Password,
            SslMode = MySqlSslMode.Preferred,
            ConnectionTimeout = 15
        };
        return builder.ConnectionString;
    }
}
