using Microsoft.Win32;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SqlConnnectedLite.Models;
using SqlConnnectedLite.ViewModels;

namespace SqlConnnectedLite
{
    public partial class MainWindow : Window
    {
        private static readonly Regex TableContextPattern = new("""\b(?:FROM|JOIN|UPDATE|INTO)\s+(?<identifier>[\w.$\[\]`"]*)$""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private readonly MainViewModel _viewModel;
        private bool _isApplyingTableSuggestion;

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

        private async void ExportExecutionPlan_OnClick(object sender, RoutedEventArgs e)
        {
            var extension = _viewModel.SelectedDatabaseKind switch
            {
                DatabaseKind.SqlServer => "sqlplan",
                DatabaseKind.MySql => "json",
                _ => "txt"
            };
            var format = _viewModel.SelectedDatabaseKind switch
            {
                DatabaseKind.SqlServer => "SQL Server 执行计划 (*.sqlplan)|*.sqlplan|XML 文件 (*.xml)|*.xml",
                DatabaseKind.MySql => "JSON 文件 (*.json)|*.json",
                _ => "文本文件 (*.txt)|*.txt"
            };
            var dialog = new SaveFileDialog
            {
                Title = "导出执行计划",
                Filter = $"{format}|所有文件 (*.*)|*.*",
                DefaultExt = extension,
                AddExtension = true,
                FileName = $"execution-plan.{extension}"
            };

            if (dialog.ShowDialog(this) == true)
            {
                await _viewModel.ExportExecutionPlanAsync(dialog.FileName);
            }
        }

        private void MinimizeWindow_OnClick(object sender, RoutedEventArgs e)
        {
            WindowState = System.Windows.WindowState.Minimized;
        }

        private void MaximizeRestoreWindow_OnClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == System.Windows.WindowState.Maximized
                ? System.Windows.WindowState.Normal
                : System.Windows.WindowState.Maximized;
        }

        private void CloseWindow_OnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_OnStateChanged(object? sender, EventArgs e)
        {
            var isMaximized = WindowState == System.Windows.WindowState.Maximized;
            MaximizeWindowGlyph.Text = isMaximized ? "\uE923" : "\uE922";
            MaximizeWindowButton.ToolTip = isMaximized ? "还原" : "最大化";
        }

        private void SqlEditor_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isApplyingTableSuggestion)
            {
                return;
            }

            var caretIndex = SqlEditor.CaretIndex;
            var context = TableContextPattern.Match(SqlEditor.Text[..caretIndex]);
            if (!context.Success)
            {
                TableSuggestionsPopup.IsOpen = false;
                return;
            }

            var typedName = context.Groups["identifier"].Value
                .Replace("[", string.Empty, StringComparison.Ordinal)
                .Replace("]", string.Empty, StringComparison.Ordinal)
                .Replace("`", string.Empty, StringComparison.Ordinal)
                .Replace("\"", string.Empty, StringComparison.Ordinal);
            var suggestions = _viewModel.Tables
                .Where(table => string.IsNullOrEmpty(typedName)
                    || table.Name.StartsWith(typedName, StringComparison.OrdinalIgnoreCase)
                    || table.DisplayName.StartsWith(typedName, StringComparison.OrdinalIgnoreCase))
                .Take(30)
                .ToArray();

            if (suggestions.Length == 0)
            {
                TableSuggestionsPopup.IsOpen = false;
                return;
            }

            TableSuggestions.ItemsSource = suggestions;
            TableSuggestions.SelectedIndex = -1;
            var caretBounds = SqlEditor.GetRectFromCharacterIndex(caretIndex);
            if (caretBounds.IsEmpty)
            {
                TableSuggestionsPopup.IsOpen = false;
                return;
            }

            TableSuggestionsPopup.HorizontalOffset = caretBounds.Left;
            TableSuggestionsPopup.VerticalOffset = caretBounds.Bottom;
            TableSuggestionsPopup.IsOpen = true;
        }

        private void SqlEditor_OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!TableSuggestionsPopup.IsOpen)
            {
                return;
            }

            if (e.Key == Key.Down)
            {
                TableSuggestions.SelectedIndex = (TableSuggestions.SelectedIndex + 1) % TableSuggestions.Items.Count;
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                TableSuggestions.SelectedIndex = TableSuggestions.SelectedIndex <= 0
                    ? TableSuggestions.Items.Count - 1
                    : TableSuggestions.SelectedIndex - 1;
                e.Handled = true;
            }
            else if (e.Key == Key.Enter || e.Key == Key.Tab)
            {
                if (TableSuggestions.SelectedItem is DatabaseTable table)
                {
                    InsertTableSuggestion(table);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Escape)
            {
                TableSuggestionsPopup.IsOpen = false;
                e.Handled = true;
            }
        }

        private void TableSuggestions_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (TableSuggestions.SelectedItem is DatabaseTable table)
            {
                InsertTableSuggestion(table);
            }
        }

        private void InsertTableSuggestion(DatabaseTable table)
        {
            var caretIndex = SqlEditor.CaretIndex;
            var context = TableContextPattern.Match(SqlEditor.Text[..caretIndex]);
            if (!context.Success)
            {
                TableSuggestionsPopup.IsOpen = false;
                return;
            }

            var tokenStart = context.Groups["identifier"].Index;
            var tokenEnd = caretIndex;
            while (tokenEnd < SqlEditor.Text.Length && IsTableIdentifierCharacter(SqlEditor.Text[tokenEnd]))
            {
                tokenEnd++;
            }

            var replacement = _viewModel.SelectedDatabaseKind == DatabaseKind.SqlServer
                ? $"[{table.SchemaName.Replace("]", "]]", StringComparison.Ordinal)}].[{table.Name.Replace("]", "]]", StringComparison.Ordinal)}]"
                : $"`{table.Name.Replace("`", "``", StringComparison.Ordinal)}`";
            _isApplyingTableSuggestion = true;
            try
            {
                SqlEditor.Text = SqlEditor.Text[..tokenStart] + replacement + SqlEditor.Text[tokenEnd..];
                SqlEditor.CaretIndex = tokenStart + replacement.Length;
            }
            finally
            {
                _isApplyingTableSuggestion = false;
                TableSuggestionsPopup.IsOpen = false;
            }

            SqlEditor.Focus();
        }

        private static bool IsTableIdentifierCharacter(char character) =>
            char.IsLetterOrDigit(character) || character is '_' or '$' or '.' or '[' or ']' or '`' or '"';

        protected override void OnClosed(EventArgs e)
        {
            _viewModel.Dispose();
            base.OnClosed(e);
        }
    }
}