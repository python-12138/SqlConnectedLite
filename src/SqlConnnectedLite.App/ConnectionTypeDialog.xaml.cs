using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using SqlConnnectedLite.Models;
using SqlConnnectedLite.ViewModels;

namespace SqlConnnectedLite
{
    public partial class ConnectionTypeDialog : Window
    {
        private readonly IReadOnlyList<DatabaseOption> _options;
        private readonly ObservableCollection<DatabaseOption> _visibleOptions = [];
        private readonly ObservableCollection<DatabaseOption> _visibleRecentOptions = [];
        private DatabaseKind? _selectedKind;
        private DatabaseKind? _recentKind;
        private bool _isUpdatingSelection;

        public ConnectionTypeDialog(
            IReadOnlyList<DatabaseOption> options,
            DatabaseKind selectedKind,
            DatabaseKind? recentKind)
        {
            InitializeComponent();
            _options = options;
            _selectedKind = selectedKind;
            AllTypesList.ItemsSource = _visibleOptions;
            RecentTypesList.ItemsSource = _visibleRecentOptions;

            foreach (var option in _options)
            {
                var filter = new CheckBox
                {
                    Content = option.DisplayName,
                    Tag = option.Kind,
                    IsChecked = true,
                    Margin = new Thickness(0, 4, 0, 4)
                };
                filter.Checked += Filter_OnChanged;
                filter.Unchecked += Filter_OnChanged;
                TypeFiltersPanel.Children.Add(filter);
            }

            _recentKind = recentKind;
            ApplyFilters();
        }

        public DatabaseKind? SelectedKind => _selectedKind;

        private void Filter_OnChanged(object sender, RoutedEventArgs e) => ApplyFilters();

        private void SearchBox_OnTextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();

        private void TypeList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSelection || sender is not ListBox source)
            {
                return;
            }

            _selectedKind = (source.SelectedItem as DatabaseOption)?.Kind;
            _isUpdatingSelection = true;
            var selectedOption = _options.FirstOrDefault(option => option.Kind == _selectedKind);
            AllTypesList.SelectedItem = selectedOption is not null && _visibleOptions.Contains(selectedOption) ? selectedOption : null;
            RecentTypesList.SelectedItem = selectedOption is not null && _visibleRecentOptions.Contains(selectedOption) ? selectedOption : null;
            _isUpdatingSelection = false;
            NextButton.IsEnabled = _selectedKind.HasValue;
        }

        private void ApplyFilters()
        {
            if (AllTypesList is null)
            {
                return;
            }

            var enabledKinds = TypeFiltersPanel.Children
                .OfType<CheckBox>()
                .Where(filter => filter.IsChecked == true)
                .Select(filter => (DatabaseKind)filter.Tag!)
                .ToHashSet();
            var search = SearchBox.Text.Trim();
            var matchingOptions = _options
                .Where(option => enabledKinds.Contains(option.Kind)
                    && (string.IsNullOrEmpty(search) || option.DisplayName.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
                .ToList();

            var selectedOption = matchingOptions.FirstOrDefault(option => option.Kind == _selectedKind);
            var recentOption = _options.FirstOrDefault(option => option.Kind == _recentKind);
            _isUpdatingSelection = true;
            _visibleOptions.Clear();
            foreach (var option in matchingOptions)
            {
                _visibleOptions.Add(option);
            }

            _visibleRecentOptions.Clear();
            if (recentOption is not null && matchingOptions.Contains(recentOption))
            {
                _visibleRecentOptions.Add(recentOption);
            }

            RecentSection.Visibility = _visibleRecentOptions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            NoTypesMessage.Visibility = matchingOptions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AllTypesList.SelectedItem = selectedOption;
            RecentTypesList.SelectedItem = selectedOption is not null && _visibleRecentOptions.Contains(selectedOption) ? selectedOption : null;
            _selectedKind = selectedOption?.Kind;
            _isUpdatingSelection = false;
            NextButton.IsEnabled = _selectedKind.HasValue;
        }

        private void NextButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_selectedKind.HasValue)
            {
                DialogResult = true;
            }
        }

        private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();
    }
}
