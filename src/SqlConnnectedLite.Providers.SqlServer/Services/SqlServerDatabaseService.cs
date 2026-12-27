using System.Data;
using Microsoft.Data.SqlClient;
using SqlConnnectedLite.Models;

namespace SqlConnnectedLite.Services;

public sealed class SqlServerDatabaseService : IDatabaseService
{
    private SqlConnection? _connection;

    public async Task TestConnectionAsync(ConnectionProfile profile, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(CreateConnectionString(profile));
        await connection.OpenAsync(cancellationToken);
    }

    public async Task ConnectAsync(ConnectionProfile profile, CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(CreateConnectionString(profile));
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
        const string sql = """
            SELECT s.name AS SchemaName, t.name AS TableName
            FROM sys.tables AS t
            INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
            ORDER BY s.name, t.name;
            """;

        await using var command = new SqlCommand(sql, connection);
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
        const string sql = "SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' ORDER BY name;";
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var databases = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            databases.Add(reader.GetString(0));
        }

        return databases;
    }

    public Task SelectDatabaseAsync(string database, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new ArgumentException("数据库名称不能为空。", nameof(database));
        }

        cancellationToken.ThrowIfCancellationRequested();
        GetOpenConnection().ChangeDatabase(database);
        return Task.CompletedTask;
    }

    public async Task<QueryResult> ExecuteSqlAsync(string sql, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentException("SQL 语句不能为空。", nameof(sql));
        }

        var connection = GetOpenConnection();
        await using var command = new SqlCommand(sql, connection);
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
        await using var command = new SqlCommand("SET SHOWPLAN_XML ON;", connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
        try
        {
            command.CommandText = sql;
            var plans = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    plans.Add(reader.GetString(0));
                }
            }

            if (plans.Count == 0)
            {
                throw new InvalidOperationException("SQL Server 未返回执行计划。");
            }

            return string.Join(Environment.NewLine, plans);
        }
        finally
        {
            command.CommandText = "SET SHOWPLAN_XML OFF;";
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    public void Disconnect()
    {
        _connection?.Dispose();
        _connection = null;
    }

    public void Dispose() => Disconnect();

    private SqlConnection GetOpenConnection()
    {
        if (_connection is null || _connection.State != ConnectionState.Open)
        {
            throw new InvalidOperationException("请先连接到数据库。");
        }

        return _connection;
    }

    private static string CreateConnectionString(ConnectionProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Server))
        {
            throw new ArgumentException("服务器名称不能为空。", nameof(profile));
        }

        var server = profile.Server.Trim();
        var dataSource = server.Contains('\\') || profile.Port == 1433
            ? server
            : $"{server},{profile.Port}";
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = dataSource,
            InitialCatalog = profile.Database.Trim(),
            IntegratedSecurity = profile.UseWindowsAuthentication,
            Encrypt = true,
            TrustServerCertificate = profile.TrustServerCertificate,
            ConnectTimeout = 15
        };

        if (!profile.UseWindowsAuthentication)
        {
            builder.UserID = profile.Username;
            builder.Password = profile.Password;
        }

        return builder.ConnectionString;
    }
}
