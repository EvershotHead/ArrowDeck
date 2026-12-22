using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using ArrowDeck.Applications;
using ArrowDeck.Localization;

using ImageSource = System.Windows.Media.ImageSource;

namespace ArrowDeck.UI;

public partial class StartMenuPickerWindow : Wpf.Ui.Controls.FluentWindow
{
    private sealed class PickerRow : System.ComponentModel.INotifyPropertyChanged
    {
        private ImageSource _icon = ShellIconProvider.GetPlaceholderIcon();

        public required StartMenuShortcutItem Item { get; init; }
        public string Name => Item.Name;
        public string TargetSummary => string.IsNullOrWhiteSpace(Item.ResolvedTargetPath) ? Item.ShortcutPath : Item.ResolvedTargetPath;
        public ImageSource Icon
        {
            get => _icon;
            set { if (!ReferenceEquals(_icon, value)) { _icon = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Icon))); } }
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private List<PickerRow> _allRows = new();
    private readonly ShellIconProvider _iconProvider;

    public List<string> SelectedShortcutPaths { get; private set; } = new();

    public StartMenuPickerWindow(string iconsCacheDirectory)
    {
        InitializeComponent();
        _iconProvider = new ShellIconProvider(iconsCacheDirectory);
        Title = Localizer.Instance.Get("StartMenuPickerTitle");
        EmptyHintText.Text = Localizer.Instance.Get("NoStartMenuMatchHint");

        Loaded += async (_, _) =>
        {
            EmptyHintText.Text = Localizer.Instance.Get("SearchingStartMenuHint");
            EmptyHintText.Visibility = Visibility.Visible;

            var items = await Task.Run(() => ApplicationDiscovery.EnumerateStartMenuShortcuts());
            _allRows = items.Select(i => new PickerRow { Item = i }).ToList();
            ApplyFilter(string.Empty);
            LoadIconsSequentially();
        };
    }

    private void LoadIconsSequentially()
    {
        var snapshot = _allRows.ToList();
        _ = Task.Run(() =>
        {
            foreach (var row in snapshot)
            {
                var icon = _iconProvider.GetIcon(null, row.Item.ShortcutPath);
                Dispatcher.BeginInvoke(() => row.Icon = icon);
            }
        });
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded) return;
        ApplyFilter(SearchBox.Text.Trim());
    }

    private void ApplyFilter(string filter)
    {
        var filtered = string.IsNullOrEmpty(filter)
            ? _allRows
            : _allRows.Where(r => r.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) ||
                                  r.Item.ShortcutPath.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
        AppsListBox.ItemsSource = null;
        AppsListBox.ItemsSource = filtered;
        EmptyHintText.Text = Localizer.Instance.Get("NoStartMenuMatchHint");
        EmptyHintText.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AppsListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        ConfirmSelection();
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => ConfirmSelection();

    private void ConfirmSelection()
    {
        var selected = AppsListBox.SelectedItems.OfType<PickerRow>().ToList();
        if (selected.Count == 0) return;
        SelectedShortcutPaths = selected.Select(r => r.Item.ShortcutPath).ToList();
        DialogResult = true;
        Close();
    }
}
