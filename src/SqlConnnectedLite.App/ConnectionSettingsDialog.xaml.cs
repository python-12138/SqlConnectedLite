using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using SqlConnnectedLite.ViewModels;

namespace SqlConnnectedLite
{
    public partial class ConnectionSettingsDialog : Window
    {
        private readonly MainViewModel _viewModel;

        public ConnectionSettingsDialog(MainViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            PasswordInput.Password = viewModel.Password;
        }

        private void PasswordInput_OnPasswordChanged(object sender, RoutedEventArgs e)
        {
            _viewModel.Password = PasswordInput.Password;
        }

        private async void DatabaseSelector_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_viewModel.IsBusy && DatabaseSelector.SelectedItem is string database)
            {
                await _viewModel.SelectDatabaseAsync(database);
            }
        }

        private async void Connect_OnClick(object sender, RoutedEventArgs e)
        {
            await _viewModel.ConnectAsync();
            if (_viewModel.SelectedSavedConnection is not null
                && _viewModel.IsConnected
                && _viewModel.ConnectionStatus.StartsWith("已连接", StringComparison.Ordinal))
            {
                DialogResult = true;
            }
        }

        private void BrowseDatabase_OnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择或创建 SQLite 数据库文件",
                Filter = "SQLite 数据库 (*.db;*.sqlite;*.sqlite3)|*.db;*.sqlite;*.sqlite3|所有文件 (*.*)|*.*",
                CheckFileExists = false,
                FileName = string.IsNullOrWhiteSpace(_viewModel.Database) ? "database.db" : _viewModel.Database
            };

            if (dialog.ShowDialog(this) == true)
            {
                _viewModel.Database = dialog.FileName;
            }
        }

        private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();
    }
}
