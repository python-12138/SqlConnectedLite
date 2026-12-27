using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Runtime.CompilerServices;
using SqlConnnectedLite.Models;
using SqlConnnectedLite.Services;

namespace SqlConnnectedLite.ViewModels;

public sealed record DatabaseOption(DatabaseKind Kind, string DisplayName);

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabaseService _databaseService;
    private readonly Func<DatabaseKind, IDatabaseService> _serviceFactory;
    private DatabaseKind _selectedDatabaseKind = DatabaseKind.SqlServer;
    private string _server = "localhost";
    private int _port = 1433;
    private string _database = string.Empty;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private bool _useWindowsAuthentication = true;
    private bool _trustServerCertificate;
    private bool _isConnected;
    private bool _isBusy;
    private string _connectionStatus = "未连接";
    private string _statusMessage = "填写 SQL Server 连接信息后，可测试并连接数据库。";
    private string _sqlText = "SELECT TOP (100) * FROM [dbo].[YourTable];";
    private DatabaseTable? _selectedTable;
    private DataTable _result = new();

    public MainViewModel(
        IDatabaseService? databaseService = null,
        Func<DatabaseKind, IDatabaseService>? serviceFactory = null)
    {
        _serviceFactory = serviceFactory ?? CreateDatabaseService;
        _databaseService = databaseService ?? _serviceFactory(_selectedDatabaseKind);
        NewConnectionCommand = new RelayCommand(CreateNewConnection, () => !IsBusy);
        TestConnectionCommand = new AsyncCommand(TestConnectionAsync, () => !IsBusy, ReportUnexpectedError);
        ConnectCommand = new AsyncCommand(ConnectAsync, () => !IsBusy, ReportUnexpectedError);
        RefreshTablesCommand = new AsyncCommand(RefreshTablesAsync, () => !IsBusy && IsConnected, ReportUnexpectedError);
        ExecuteSqlCommand = new AsyncCommand(ExecuteSqlAsync, () => !IsBusy && IsConnected, ReportUnexpectedError);
        DisconnectCommand = new RelayCommand(Disconnect, () => !IsBusy && IsConnected);
        PreviewTableCommand = new RelayCommand(PreviewSelectedTable, () => !IsBusy && SelectedTable is not null);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DatabaseTable> Tables { get; } = new();
    public IReadOnlyList<DatabaseOption> DatabaseOptions { get; } =
    [
        new(DatabaseKind.Sqlite, "SQLite"),
        new(DatabaseKind.SqlServer, "SQL Server"),
        new(DatabaseKind.MySql, "MySQL")
    ];

    public RelayCommand NewConnectionCommand { get; }
    public AsyncCommand TestConnectionCommand { get; }
    public AsyncCommand ConnectCommand { get; }
    public AsyncCommand RefreshTablesCommand { get; }
    public AsyncCommand ExecuteSqlCommand { get; }
    public RelayCommand DisconnectCommand { get; }
    public RelayCommand PreviewTableCommand { get; }

    public DatabaseKind SelectedDatabaseKind
    {
        get => _selectedDatabaseKind;
        set
        {
            if (!SetProperty(ref _selectedDatabaseKind, value))
            {
                return;
            }

            if (IsConnected)
            {
                _databaseService.Disconnect();
                IsConnected = false;
                Tables.Clear();
                Result = new DataTable();
            }

            _databaseService.Dispose();
            _databaseService = _serviceFactory(value);
            OnPropertyChanged(nameof(IsSqlite));
            OnPropertyChanged(nameof(IsSqlServer));
            OnPropertyChanged(nameof(IsNetworkDatabase));
            OnPropertyChanged(nameof(DatabaseLabel));
            OnPropertyChanged(nameof(ServerLabel));
            OnPropertyChanged(nameof(DefaultSqlText));
            OnPropertyChanged(nameof(UseSqlAuthentication));
            if (value == DatabaseKind.SqlServer)
            {
                Port = 1433;
            }
            else if (value == DatabaseKind.MySql)
            {
                Port = 3306;
            }

            Database = string.Empty;
            SqlText = DefaultSqlText;
            SelectedTable = null;
            StatusMessage = $"已选择 {DatabaseOptions.First(option => option.Kind == value).DisplayName}，请填写连接信息。";
            RefreshCommands();
        }
    }

    public bool IsSqlite => SelectedDatabaseKind == DatabaseKind.Sqlite;
    public bool IsSqlServer => SelectedDatabaseKind == DatabaseKind.SqlServer;
    public bool IsNetworkDatabase => !IsSqlite;
    public string DatabaseLabel => IsSqlite ? "数据库文件" : "数据库名称";
    public string ServerLabel => SelectedDatabaseKind == DatabaseKind.MySql ? "主机名 / IP" : "服务器 / 实例";
    public string DefaultSqlText => SelectedDatabaseKind == DatabaseKind.SqlServer
        ? "SELECT TOP (100) * FROM [dbo].[YourTable];"
        : "SELECT * FROM `YourTable` LIMIT 100;";

    public string Server { get => _server; set => SetProperty(ref _server, value); }
    public int Port { get => _port; set => SetProperty(ref _port, value); }
    public string Database { get => _database; set => SetProperty(ref _database, value); }
    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public bool TrustServerCertificate { get => _trustServerCertificate; set => SetProperty(ref _trustServerCertificate, value); }
    public string ConnectionStatus { get => _connectionStatus; private set => SetProperty(ref _connectionStatus, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string SqlText { get => _sqlText; set => SetProperty(ref _sqlText, value); }
    public DataTable Result { get => _result; private set => SetProperty(ref _result, value); }
    public bool CanExportExecutionPlan => IsConnected && !IsBusy;

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (SetProperty(ref _isConnected, value))
            {
                OnPropertyChanged(nameof(CanExportExecutionPlan));
                RefreshCommands();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanExportExecutionPlan));
                RefreshCommands();
            }
        }
    }

    public bool UseWindowsAuthentication
    {
        get => _useWindowsAuthentication;
        set
        {
            if (SetProperty(ref _useWindowsAuthentication, value))
            {
                OnPropertyChanged(nameof(UseSqlAuthentication));
            }
        }
    }

    public bool UseSqlAuthentication => SelectedDatabaseKind == DatabaseKind.MySql || !UseWindowsAuthentication;

    public DatabaseTable? SelectedTable
    {
        get => _selectedTable;
        set
        {
            if (SetProperty(ref _selectedTable, value))
            {
                PreviewTableCommand.Refresh();
            }
        }
    }

    public async Task TestConnectionAsync()
    {
        if (!TryCreateProfile(out var profile))
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _databaseService.TestConnectionAsync(profile);
            ConnectionStatus = "测试连接成功";
            StatusMessage = $"已成功连接到 {GetConnectionTarget(profile)}。";
        }, isConnectionOperation: true);
    }

    public async Task ConnectAsync()
    {
        if (!TryCreateProfile(out var profile))
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _databaseService.ConnectAsync(profile);
            IsConnected = true;
            ConnectionStatus = $"已连接：{GetConnectionTarget(profile)}";
            await RefreshTablesCoreAsync();
            StatusMessage = $"连接成功，已加载 {Tables.Count} 张表。";
        }, isConnectionOperation: true);
    }

    public async Task RefreshTablesAsync()
    {
        await RunBusyAsync(async () =>
        {
            await RefreshTablesCoreAsync();
            StatusMessage = $"已刷新表列表，共 {Tables.Count} 张表。";
        });
    }

    public async Task ExecuteSqlAsync()
    {
        if (string.IsNullOrWhiteSpace(SqlText))
        {
            StatusMessage = "请输入要执行的 SQL 语句。";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var queryResult = await _databaseService.ExecuteSqlAsync(SqlText);
            Result = queryResult.Data;
            StatusMessage = queryResult.HasResultSet
                ? $"查询完成，返回 {queryResult.Data.Rows.Count} 行。"
                : queryResult.RowsAffected >= 0
                    ? $"执行完成，影响 {queryResult.RowsAffected} 行。"
                    : "执行完成。";
        });
    }

    public async Task ExportExecutionPlanAsync(string filePath)
    {
        if (!IsConnected)
        {
            StatusMessage = "请先连接数据库，再导出执行计划。";
            return;
        }

        if (string.IsNullOrWhiteSpace(SqlText))
        {
            StatusMessage = "请输入要分析的 SQL 语句。";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var plan = await _databaseService.GetExecutionPlanAsync(SqlText);
            await File.WriteAllTextAsync(filePath, plan);
            StatusMessage = $"执行计划已导出：{filePath}";
        });
    }

    public void Disconnect()
    {
        _databaseService.Disconnect();
        IsConnected = false;
        Tables.Clear();
        SelectedTable = null;
        Result = new DataTable();
        ConnectionStatus = "已断开";
        StatusMessage = "数据库连接已关闭。";
    }

    public void CreateNewConnection()
    {
        if (IsConnected)
        {
            Disconnect();
        }

        Server = "localhost";
        Port = SelectedDatabaseKind == DatabaseKind.MySql ? 3306 : 1433;
        Database = string.Empty;
        Username = string.Empty;
        Password = string.Empty;
        UseWindowsAuthentication = true;
        TrustServerCertificate = false;
        ConnectionStatus = "未连接";
        StatusMessage = "填写连接信息后，可测试并打开数据库连接。";
    }

    public void Dispose() => _databaseService.Dispose();

    private async Task RefreshTablesCoreAsync()
    {
        var tables = await _databaseService.GetTablesAsync();
        Tables.Clear();
        foreach (var table in tables)
        {
            Tables.Add(table);
        }
    }

    private async Task RunBusyAsync(Func<Task> operation, bool isConnectionOperation = false)
    {
        IsBusy = true;
        try
        {
            await operation();
        }
        catch (Exception exception)
        {
            StatusMessage = $"操作失败：{exception.Message}";
            if (isConnectionOperation)
            {
                ConnectionStatus = "连接失败";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool TryCreateProfile(out ConnectionProfile profile)
    {
        profile = new ConnectionProfile(
            SelectedDatabaseKind,
            Server.Trim(),
            Port,
            Database.Trim(),
            Username.Trim(),
            Password,
            UseWindowsAuthentication && IsSqlServer,
            TrustServerCertificate);

        if (IsSqlite)
        {
            if (string.IsNullOrWhiteSpace(profile.Database))
            {
                ConnectionStatus = "请选择 SQLite 数据库文件";
                return false;
            }

            return true;
        }

        if (string.IsNullOrWhiteSpace(profile.Server))
        {
            ConnectionStatus = "请填写服务器名称";
            return false;
        }

        if (profile.Port is < 1 or > 65535)
        {
            ConnectionStatus = "端口范围必须为 1 到 65535";
            return false;
        }

        if (SelectedDatabaseKind == DatabaseKind.MySql && string.IsNullOrWhiteSpace(profile.Database))
        {
            ConnectionStatus = "请填写 MySQL 数据库名称";
            return false;
        }

        if (!profile.UseWindowsAuthentication && string.IsNullOrWhiteSpace(profile.Username))
        {
            ConnectionStatus = "请填写数据库用户名";
            return false;
        }

        return true;
    }

    private void PreviewSelectedTable()
    {
        if (SelectedTable is null)
        {
            return;
        }

        if (SelectedDatabaseKind == DatabaseKind.SqlServer)
        {
            var schema = SelectedTable.SchemaName.Replace("]", "]]", StringComparison.Ordinal);
            var table = SelectedTable.Name.Replace("]", "]]", StringComparison.Ordinal);
            SqlText = $"SELECT TOP (100) * FROM [{schema}].[{table}];";
            return;
        }

        var escapedTable = SelectedTable.Name.Replace("`", "``", StringComparison.Ordinal);
        SqlText = $"SELECT * FROM `{escapedTable}` LIMIT 100;";
    }

    private void ReportUnexpectedError(Exception exception)
    {
        StatusMessage = $"操作失败：{exception.Message}";
    }

    private static IDatabaseService CreateDatabaseService(DatabaseKind kind) => kind switch
    {
        DatabaseKind.Sqlite => new SqliteDatabaseService(),
        DatabaseKind.SqlServer => new SqlServerDatabaseService(),
        DatabaseKind.MySql => new MySqlDatabaseService(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "不支持的数据库类型。")
    };

    private static string GetConnectionTarget(ConnectionProfile profile) => profile.Kind == DatabaseKind.Sqlite
        ? profile.Database
        : $"{profile.Server}:{profile.Port}/{profile.Database}";

    private void RefreshCommands()
    {
        NewConnectionCommand.Refresh();
        TestConnectionCommand.Refresh();
        ConnectCommand.Refresh();
        RefreshTablesCommand.Refresh();
        ExecuteSqlCommand.Refresh();
        DisconnectCommand.Refresh();
        PreviewTableCommand.Refresh();
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
