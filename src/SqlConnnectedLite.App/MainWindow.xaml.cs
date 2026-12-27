using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using SqlConnnectedLite.Models;
using SqlConnnectedLite.ViewModels;

namespace SqlConnnectedLite
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
        }

        private void PasswordInput_OnPasswordChanged(object sender, RoutedEventArgs e)
        {
            _viewModel.Password = PasswordInput.Password;
        }

        private void NewConnection_OnClick(object sender, RoutedEventArgs e)
        {
            PasswordInput.Clear();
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

        private void ObjectTree_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is DatabaseTable table)
            {
                _viewModel.SelectedTable = table;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _viewModel.Dispose();
            base.OnClosed(e);
        }
    }
}