using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using ComboBox = System.Windows.Controls.ComboBox;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Brush = System.Windows.Media.Brush;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxResult = System.Windows.MessageBoxResult;
using MessageBoxImage = System.Windows.MessageBoxImage;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using DragEventArgs = System.Windows.DragEventArgs;
using DragDropEffects = System.Windows.DragDropEffects;
using DragDrop = System.Windows.DragDrop;
using ApplicationEditDialog = ArrowDeck.UI.ApplicationEditDialog;
using StartMenuPickerWindow = ArrowDeck.UI.StartMenuPickerWindow;
using System.Windows.Media;
using System.Windows.Navigation;

using ArrowDeck.Applications;
using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Localization;
using Glyph.App.Startup;
using Glyph.Core.Logging;

namespace Glyph.App.UI;

public partial class SettingsWindow : Wpf.Ui.Controls.FluentWindow
{
    private ApplicationRepository Repo => App.CurrentApp.Repository;

    private sealed class AppListRow : System.ComponentModel.INotifyPropertyChanged
    {
        private ImageSource _icon = ShellIconProvider.GetPlaceholderIcon();

        public required ApplicationEntry Entry { get; init; }
        public string Name => Entry.Name;
        public string TargetPath => Entry.TargetPath;
        public List<Direction> Sequence => Entry.Sequence;
        public string StatusText => Entry.Enabled ? Localizer.Instance.Get("StatusEnabled") : Localizer.Instance.Get("StatusDisabled");
        public Brush StatusBrush => new SolidColorBrush(Entry.Enabled ? Color.FromRgb(0x7D, 0xD8, 0x7A) : Color.FromRgb(0x8A, 0x96, 0xA4));
        public ImageSource Icon
        {
            get => _icon;
            set { _icon = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Icon))); }
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private bool _suppressEvents;
    private bool _isRecordingKey;
    private readonly List<AppListRow> _rows = new();
    private ShellIconProvider? _iconProvider;
    private int _iconLoadBatch;
    private System.Windows.Point? _dragStartPoint;
    private Guid? _dragCandidateId;

    public SettingsWindow()
    {
        InitializeComponent();

        try { Wpf.Ui.Appearance.ApplicationThemeManager.Apply(Wpf.Ui.Appearance.ApplicationTheme.Dark); } catch { }

        HookSliderLabels();
        Loaded += SettingsWindow_Loaded;
        Closed += SettingsWindow_Closed;
        Localizer.Instance.PropertyChanged += (_, _) => Dispatcher.Invoke(() =>
        {
            if (!IsLoaded) return;
            var selectedScreenTag = (HudScreenCombo.SelectedItem as ComboBoxItem)?.Tag;
            PopulateMonitorsCombo();
            SelectComboByTag(HudScreenCombo, selectedScreenTag);
            RefreshApplicationList(SelectedEntryId);
            UpdateHookStatusText();
            UpdateRecordingVisuals();
            UpdateActivationKeyFriendlyLabel();
            Title = Localizer.Instance.Get("SettingsWindowTitle");
        });
        Repo.Changed += (_, _) => Dispatcher.Invoke(() =>
        {
            if (IsLoaded) RefreshApplicationList(SelectedEntryId);
        });
    }

    private Guid? SelectedEntryId => (ApplicationsListBox.SelectedItem as AppListRow)?.Entry.Id;

    private void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Title = Localizer.Instance.Get("SettingsWindowTitle");
        PopulateMonitorsCombo();
        LoadSettingsToUi();
        RefreshApplicationList(null);
        UpdateHookStatusText();
        ShowRepositoryRecoveryNoticeIfNeeded();
        if (!_hostStateHooked && (System.Windows.Application.Current as App)?.Host is { } host)
        {
            _hostStateHooked = true;
            _hookedHost = host;
            host.StateChanged += Host_StateChanged;
        }
    }

    private bool _hostStateHooked;
    private ArrowDeckHost? _hookedHost;

    private void Host_StateChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(UpdateHookStatusText);
    }

    private void SettingsWindow_Closed(object? sender, EventArgs e)
    {
        StopKeyRecording(apply: false);
        if (_hostStateHooked && _hookedHost is not null)
        {
            _hookedHost.StateChanged -= Host_StateChanged;
            _hookedHost = null;
            _hostStateHooked = false;
        }
    }

    private void ActivationKeyBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateActivationKeyFriendlyLabel();
    }

    private void UpdateActivationKeyFriendlyLabel()
    {
        if (ActivationKeyFriendlyLabel is null || ActivationKeyBox is null) return;
        var text = ActivationKeyBox.Text.Trim();
        if (ActivationKeyHelper.TryParse(text, out var vk) && ActivationKeyHelper.IsMouseSideButtonVk(vk))
        {
            ActivationKeyFriendlyLabel.Text = Localizer.Instance.Get(
                vk == ActivationKeyHelper.VkXButton1 ? "MouseX1Friendly" : "MouseX2Friendly");
        }
        else
        {
            ActivationKeyFriendlyLabel.Text = string.Empty;
        }
    }

    private void HookSliderLabels()
    {
        var pairs = new (Slider slider, TextBlock label)[]
        {
            (HudOffsetXSlider, HudOffsetXValue), (HudOffsetYSlider, HudOffsetYValue),
            (HudScaleSlider, HudScaleValue), (HudOpacitySlider, HudOpacityValue),
            (ArrowSizeSlider, ArrowSizeValue), (AppIconSizeSlider, AppIconSizeValue),
            (NameFontSizeSlider, NameFontSizeValue), (RowHeightSlider, RowHeightValue),
            (RowSpacingSlider, RowSpacingValue), (InputTimeoutSlider, InputTimeoutValue),
            (SuccessFeedbackSlider, SuccessFeedbackValue), (ErrorFeedbackSlider, ErrorFeedbackValue)
        };
        foreach (var (s, l) in pairs)
        {
            l.Tag = s;
            s.Tag = l;
        }
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (sender is Slider s && s.Tag is TextBlock label)
        {
            label.Text = s.TickFrequency is >= 0.01 and < 0.1 ? s.Value.ToString("0.00") : s.Value.ToString("0.#");
        }
    }

    private void PopulateMonitorsCombo()
    {
        HudScreenCombo.Items.Clear();
        try
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var s = screens[i];
                var text = Localizer.Instance.Format("MonitorDisplayFormat", i + 1, s.Bounds.Width, s.Bounds.Height,
                    s.Primary ? Localizer.Instance.Get("MonitorPrimarySuffix") : string.Empty);
                HudScreenCombo.Items.Add(new ComboBoxItem { Tag = i, Content = text });
            }
        }
        catch
        {
            HudScreenCombo.Items.Add(new ComboBoxItem { Tag = 0, Content = Localizer.Instance.Format("MonitorDisplayFormat", 1, 1920, 1080, Localizer.Instance.Get("MonitorPrimarySuffix")) });
        }
    }

    private void LoadSettingsToUi()
    {
        _suppressEvents = true;
        try
        {
            var s = Repo.GetSettings();

            ActivationKeyBox.Text = s.ActivationKey;
            ActivationKeyStatusText.Text = string.Empty;
            HudVisibleCheck.IsChecked = s.HudVisible;
            TopmostCheck.IsChecked = s.Topmost;
            ShowHeaderCheck.IsChecked = s.ShowHeader;
            ShowStatusBarCheck.IsChecked = s.ShowStatusBar;

            SelectComboByTag(HudModeCombo, s.HudMode);
            SelectComboByTag(HudScreenCombo, Math.Max(0, s.HudScreen));

            var anchor = ArrowDeckSettings.NormalizeAnchor(s.HudAnchor);
            SelectComboByTag(HudSideCombo, anchor.StartsWith("Left", StringComparison.Ordinal) ? "Left" : "Right");
            string vertical = anchor.EndsWith("Top", StringComparison.Ordinal) ? "Top" :
                              anchor.EndsWith("Bottom", StringComparison.Ordinal) ? "Bottom" : "Center";
            SelectComboByTag(HudVAlignCombo, vertical);

            HudOffsetXSlider.Value = s.HudOffsetX;
            HudOffsetYSlider.Value = s.HudOffsetY;
            HudScaleSlider.Value = s.HudScale;
            HudOpacitySlider.Value = s.HudOpacity;
            ArrowSizeSlider.Value = s.ArrowSize;
            AppIconSizeSlider.Value = s.AppIconSize;
            NameFontSizeSlider.Value = s.NameFontSize;
            RowHeightSlider.Value = s.RowHeight;
            RowSpacingSlider.Value = s.RowSpacing;
            InputTimeoutSlider.Value = s.InputTimeoutMs;
            SuccessFeedbackSlider.Value = s.SuccessFeedbackMs;
            ErrorFeedbackSlider.Value = s.ErrorFeedbackMs;

            StartWithWindowsCheck.IsChecked = s.StartWithWindows || StartupManager.IsEnabled();
            ShowInputFeedbackCheck.IsChecked = s.ShowInputFeedback;
            AutoExitOnSuccessCheck.IsChecked = s.AutoExitOnSuccess;

            SelectComboByTag(LanguageCombo, s.Language);
            SelectComboByTag(ThemePresetCombo, s.ThemePreset);

            // Trigger label refresh manually for all slider label pairs.
            foreach (var pair in new[] { (HudOffsetXSlider, HudOffsetXValue), (HudOffsetYSlider, HudOffsetYValue),
                (HudScaleSlider, HudScaleValue), (HudOpacitySlider, HudOpacityValue), (ArrowSizeSlider, ArrowSizeValue),
                (AppIconSizeSlider, AppIconSizeValue), (NameFontSizeSlider, NameFontSizeValue), (RowHeightSlider, RowHeightValue),
                (RowSpacingSlider, RowSpacingValue), (InputTimeoutSlider, InputTimeoutValue),
                (SuccessFeedbackSlider, SuccessFeedbackValue), (ErrorFeedbackSlider, ErrorFeedbackValue) })
            {
                pair.Item2.Text = pair.Item1.TickFrequency is >= 0.01 and < 0.1 ? pair.Item1.Value.ToString("0.00") : pair.Item1.Value.ToString("0.#");
            }

            Title = Localizer.Instance.Get("SettingsWindowTitle");
            var version = typeof(SettingsWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                          ?? typeof(SettingsWindow).Assembly.GetName().Version?.ToString()
                          ?? "0.1.0";
            VersionText.Text = Localizer.Instance.Format("AboutVersionFormat", version);
        }
        finally
        {
            _suppressEvents = false;
        }
        UpdateRecordingVisuals();
        UpdateActivationKeyFriendlyLabel();
    }

    private static void SelectComboByTag(ComboBox combo, object? tag)
    {
        foreach (var item in combo.Items)
        {
            if (item is ComboBoxItem cbi && Equals(cbi.Tag, tag))
            {
                combo.SelectedItem = cbi;
                return;
            }
        }
        if (combo.Items.Count > 0 && combo.SelectedItem is null) combo.SelectedIndex = 0;
    }

    private static object? SelectedTag(ComboBox combo) => (combo.SelectedItem as ComboBoxItem)?.Tag ?? (combo.SelectedItem as string);

    private void RefreshApplicationList(Guid? keepSelectedId)
    {
        _iconProvider ??= new ShellIconProvider(Repo.IconsDirectory);
        var provider = _iconProvider;
        var apps = Repo.GetApplications().OrderBy(a => a.SortOrder).ToList();
        _rows.Clear();
        foreach (var a in apps) _rows.Add(new AppListRow { Entry = a });
        ApplicationsListBox.ItemsSource = null;
        ApplicationsListBox.ItemsSource = _rows;

        EmptyAppsHint.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (keepSelectedId.HasValue)
        {
            ApplicationsListBox.SelectedItem = _rows.FirstOrDefault(r => r.Entry.Id == keepSelectedId.Value);
        }

        // Load icons sequentially in background and push into existing row VMs.
        var batch = ++_iconLoadBatch;
        var snapshot = _rows.ToList();
        _ = Task.Run(() =>
        {
            foreach (var row in snapshot)
            {
                var icon = provider.GetIcon(row.Entry.IconPath, row.Entry.TargetPath);
                Dispatcher.BeginInvoke(() =>
                {
                    if (batch == _iconLoadBatch && _rows.Contains(row)) row.Icon = icon;
                });
            }
        });
    }

    private void ShowRepositoryRecoveryNoticeIfNeeded()
    {
        var kind = Repo.LastRecoveryKind;
        if (kind is ConfigRecoveryKind.CorruptBackedUp or ConfigRecoveryKind.UnsupportedSchemaBackedUp)
        {
            AppActionStatusText.Text = Localizer.Instance.Format(
                kind == ConfigRecoveryKind.CorruptBackedUp ? "ConfigRecoveredCorrupt" : "ConfigRecoveredUnsupportedSchema",
                Repo.LastBackupPath ?? string.Empty);
        }
    }

    private void UpdateHookStatusText()
    {
        var app = System.Windows.Application.Current as App;
        if (app is null) return;
        var host = app.Host;
        if (host is null) return;
        if (host.IsPaused)
        {
            HookStatusText.Text = Localizer.Instance.Get("HookStatusPaused");
            HookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
            MouseHookStatusText.Text = Localizer.Instance.Get("MouseHookStatusPaused");
            MouseHookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
            return;
        }
        if (string.IsNullOrEmpty(host.HookErrorMessage))
        {
            HookStatusText.Text = Localizer.Instance.Get("HookStatusOk");
            HookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        }
        else
        {
            HookStatusText.Text = Localizer.Instance.Format("HookStatusFailed", host.HookErrorMessage);
            HookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
        }

        if (!string.IsNullOrEmpty(host.MouseHookErrorMessage))
        {
            MouseHookStatusText.Text = Localizer.Instance.Format("MouseHookStatusFailed", host.MouseHookErrorMessage);
            MouseHookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
        }
        else if (host.IsMouseHookRunning)
        {
            MouseHookStatusText.Text = Localizer.Instance.Get("MouseHookStatusOk");
            MouseHookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        }
        else
        {
            MouseHookStatusText.Text = Localizer.Instance.Get("MouseHookStatusNotNeeded");
            MouseHookStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x98, 0xA6, 0xB6));
        }
    }

    private bool RequireSelectedEntry(out ApplicationEntry entry)
    {
        var id = SelectedEntryId;
        if (id.HasValue)
        {
            var found = Repo.GetApplication(id.Value);
            if (found is not null)
            {
                entry = found;
                return true;
            }
        }
        entry = new ApplicationEntry();
        AppActionStatusText.Text = Localizer.Instance.Get("SelectAppFirst");
        AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
        return false;
    }

    private void ApplicationsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        AppActionStatusText.Text = string.Empty;
    }

    private void ToggleEnable_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireSelectedEntry(out var entry)) return;
        var res = Repo.SetEnabled(entry.Id, !entry.Enabled);
        if (!res.Success)
        {
            AppActionStatusText.Text = ApplicationEditDialog.FormatRepoError(res);
            AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            return;
        }
        RefreshApplicationList(entry.Id);
    }

    private void AddExe_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localizer.Instance.Get("OpenExeDialogTitle"),
            Filter = Localizer.Instance.Get("ExeFileFilter"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) == true) StartAddFromTargetPath(dlg.FileName);
    }

    private void AddShortcut_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localizer.Instance.Get("OpenLnkDialogTitle"),
            Filter = Localizer.Instance.Get("LnkFileFilter"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) == true) StartAddFromTargetPath(dlg.FileName);
    }

    public void StartAddFromTargetPath(string path)
    {
        if (!ApplicationDiscovery.InspectTarget(path, out var draft, out var error, Repo.IconsDirectory))
        {
            AppActionStatusText.Text = Localizer.Instance.Format("ErrTargetPathNotFound", error ?? path);
            AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            return;
        }

        var draftEntry = new ApplicationEntry
        {
            Id = Guid.NewGuid(),
            Name = draft.Name,
            TargetPath = draft.TargetPath,
            Arguments = draft.Arguments,
            WorkingDirectory = draft.WorkingDirectory,
            IconPath = draft.IconPath,
            Enabled = true,
            Sequence = new List<Direction>()
        };

        var editDlg = new ApplicationEditDialog(Repo, null, draftEntry) { Owner = this };
        if (editDlg.ShowDialog() == true)
        {
            RefreshApplicationList(null);
            AppActionStatusText.Text = Localizer.Instance.Format("AppAddedMessage", editDlg.SavedEntryName);
            AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        }
    }

    private void AddStartMenu_Click(object sender, RoutedEventArgs e)
    {
        var picker = new StartMenuPickerWindow(Repo.IconsDirectory) { Owner = this };
        if (picker.ShowDialog() != true || picker.SelectedShortcutPaths.Count == 0) return;

        var addedNames = new List<string>();
        string? lastError = null;
        foreach (var shortcutPath in picker.SelectedShortcutPaths)
        {
            if (!ApplicationDiscovery.InspectTarget(shortcutPath, out var draft, out var err, Repo.IconsDirectory))
            {
                lastError = Localizer.Instance.Format("ErrTargetPathNotFound", err ?? shortcutPath);
                continue;
            }

            var entry = new ApplicationEntry
            {
                Name = draft.Name,
                TargetPath = draft.TargetPath,
                Arguments = draft.Arguments,
                WorkingDirectory = draft.WorkingDirectory,
                IconPath = draft.IconPath,
                Enabled = true
            };
            var res = Repo.AddApplication(entry, out _, autoAssignSequence: true);
            if (res.Success) addedNames.Add(entry.Name);
            else lastError = ApplicationEditDialog.FormatRepoError(res);
        }

        RefreshApplicationList(null);
        if (addedNames.Count > 0)
        {
            AppActionStatusText.Text = Localizer.Instance.Format("AppAddedMessage", string.Join("、", addedNames.Take(4)));
            AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        }
        else if (lastError is not null)
        {
            AppActionStatusText.Text = lastError;
            AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
        }
    }

    private void EditApp_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireSelectedEntry(out var entry)) return;
        var dlg = new ApplicationEditDialog(Repo, entry) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            RefreshApplicationList(entry.Id);
        }
    }

    private void AutoAssign_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireSelectedEntry(out var entry)) return;
        var res = Repo.AutoAssignSequence(entry.Id);
        if (!res.Success)
        {
            AppActionStatusText.Text = ApplicationEditDialog.FormatRepoError(res);
            AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            return;
        }
        RefreshApplicationList(entry.Id);
        AppActionStatusText.Text = Localizer.Instance.Get("SequenceValidText");
        AppActionStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
    }

    private void ApplicationsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ApplicationsListBox.SelectedItem is AppListRow) EditApp_Click(sender, e);
    }

    private void ApplicationsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = null;
        _dragCandidateId = null;

        // Don't start drag from scrollbar or interactive button chrome.
        var source = e.OriginalSource as DependencyObject;
        if (source is not null && FindVisualAncestor<System.Windows.Controls.Primitives.ScrollBar>(source) is not null) return;

        var item = source is null ? null : FindVisualAncestor<ListBoxItem>(source);
        if (item?.DataContext is AppListRow row)
        {
            _dragStartPoint = e.GetPosition(ApplicationsListBox);
            _dragCandidateId = row.Entry.Id;
        }
    }

    private void ApplicationsList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragStartPoint.HasValue || !_dragCandidateId.HasValue || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(ApplicationsListBox);
        var diff = pos - _dragStartPoint.Value;
        if (Math.Abs(diff.X) + Math.Abs(diff.Y) < 7) return;

        var draggedRow = _rows.FirstOrDefault(r => r.Entry.Id == _dragCandidateId.Value);
        if (draggedRow is null) return;

        var container = ApplicationsListBox.ItemContainerGenerator.ContainerFromItem(draggedRow) as UIElement
                        ?? ApplicationsListBox;
        _dragStartPoint = null;
        _dragCandidateId = null;

        DragDrop.DoDragDrop(container, draggedRow, DragDropEffects.Move);
    }

    private void ApplicationsList_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void ApplicationsList_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(typeof(AppListRow)) is not AppListRow dragged) return;

        var ordered = Repo.GetApplications().OrderBy(a => a.SortOrder).ToList();
        if (ordered.All(a => a.Id != dragged.Entry.Id)) return;

        var source = e.OriginalSource as DependencyObject;
        var targetItem = source is null ? null : FindVisualAncestor<ListBoxItem>(source);
        int targetIndex;
        if (targetItem?.DataContext is AppListRow targetRow)
        {
            targetIndex = ordered.FindIndex(a => a.Id == targetRow.Entry.Id);
        }
        else
        {
            targetIndex = ordered.Count - 1; // dropped on empty background -> move to end
        }

        if (targetIndex < 0) targetIndex = ordered.Count - 1;
        Repo.MoveApplication(dragged.Entry.Id, targetIndex);
        RefreshApplicationList(dragged.Entry.Id);
    }

    private static T? FindVisualAncestor<T>(DependencyObject start) where T : DependencyObject
    {
        var current = start;
        while (current is not null)
        {
            if (current is T typed) return typed;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private void RemoveApp_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireSelectedEntry(out var entry)) return;
        var answer = MessageBox.Show(this, Localizer.Instance.Format("ConfirmDeleteApp", entry.Name),
            Localizer.Instance.Get("ConfirmTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            Repo.RemoveApplication(entry.Id);
            RefreshApplicationList(null);
        }
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireSelectedEntry(out var entry)) return;
        var ordered = Repo.GetApplications().OrderBy(a => a.SortOrder).ToList();
        var idx = ordered.FindIndex(a => a.Id == entry.Id);
        if (idx > 0)
        {
            Repo.MoveApplication(entry.Id, idx - 1);
            RefreshApplicationList(entry.Id);
        }
    }

    private void MoveDown_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireSelectedEntry(out var entry)) return;
        var ordered = Repo.GetApplications().OrderBy(a => a.SortOrder).ToList();
        var idx = ordered.FindIndex(a => a.Id == entry.Id);
        if (idx >= 0 && idx < ordered.Count - 1)
        {
            Repo.MoveApplication(entry.Id, idx + 1);
            RefreshApplicationList(entry.Id);
        }
    }

    private void RecordKey_Click(object sender, RoutedEventArgs e)
    {
        if (_isRecordingKey) StopKeyRecording(apply: false);
        else StartKeyRecording();
    }

    private void StartKeyRecording()
    {
        _isRecordingKey = true;
        PreviewKeyDown += SettingsWindow_RecordPreviewKeyDown;
        PreviewMouseDown += SettingsWindow_RecordPreviewMouseDown;
        UpdateRecordingVisuals();
    }

    private void StopKeyRecording(bool apply)
    {
        if (!_isRecordingKey) return;
        _isRecordingKey = false;
        PreviewKeyDown -= SettingsWindow_RecordPreviewKeyDown;
        PreviewMouseDown -= SettingsWindow_RecordPreviewMouseDown;
        if (!apply)
        {
            ActivationKeyStatusText.Text = string.Empty;
        }
        UpdateRecordingVisuals();
    }

    public bool IsRecordingActivationKey => _isRecordingKey;
    public string ActivationKeyTextForTesting => ActivationKeyBox.Text;
    public string ActivationKeyFriendlyText => ActivationKeyFriendlyLabel?.Text ?? string.Empty;
    public ButtonBase RecordButtonForTesting => RecordKeyButton;
    public void StartActivationKeyRecordingForTest() => StartKeyRecording();

    /// <summary>
    /// Records a mouse button while in activation-key recording mode.
    /// Supports XButton1 (Back side button) and XButton2 (Forward side button).
    /// Left/right/middle clicks are rejected with a hint (and keep recording active).
    /// </summary>
    public bool TryRecordMouseButton(MouseButton button)
    {
        if (!_isRecordingKey) return false;

        int vk;
        if (button == MouseButton.XButton1) vk = ActivationKeyHelper.VkXButton1;
        else if (button == MouseButton.XButton2) vk = ActivationKeyHelper.VkXButton2;
        else
        {
            ActivationKeyStatusText.Text = Localizer.Instance.Get("ErrActivationKeyReserved");
            ActivationKeyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            return false;
        }

        ActivationKeyBox.Text = ActivationKeyHelper.ToDisplayName(vk);
        StopKeyRecording(apply: false);
        UpdateActivationKeyFriendlyLabel();
        return true;
    }

    private void SettingsWindow_RecordPreviewMouseDown(object? sender, MouseButtonEventArgs e)
    {
        var src = e.OriginalSource as DependencyObject;
        if (src is not null && FindVisualAncestor<ButtonBase>(src) == RecordKeyButton)
        {
            // Allow clicking the Record/Stop button itself to stop recording normally.
            return;
        }

        TryRecordMouseButton(e.ChangedButton);
        // Swallow left/right/middle clicks too during recording so user doesn't accidentally click other buttons.
        e.Handled = true;
    }

    private void UpdateRecordingVisuals()
    {
        RecordKeyButton.Content = Localizer.Instance.Get(_isRecordingKey ? "BtnStopRecord" : "BtnRecordKey");
        if (_isRecordingKey)
        {
            ActivationKeyStatusText.Text = Localizer.Instance.Get("RecordingPrompt");
            ActivationKeyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
        }
    }

    private void SettingsWindow_RecordPreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            StopKeyRecording(apply: false);
            return;
        }

        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (ActivationKeyHelper.IsAllowedActivationVk(vk))
        {
            ActivationKeyBox.Text = ActivationKeyHelper.ToDisplayName(vk);
            StopKeyRecording(apply: false);
        }
        else
        {
            ActivationKeyStatusText.Text = Localizer.Instance.Get("ErrActivationKeyReserved");
            ActivationKeyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
        }
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || LanguageCombo is null) return;
        var lang = SelectedTag(LanguageCombo)?.ToString();
        if (!string.IsNullOrWhiteSpace(lang))
        {
            // Apply live so the user can always read the UI, and persist immediately.
            Localizer.Instance.SetLanguage(lang);
            var s = Repo.GetSettings();
            s.Language = Localizer.NormalizeLanguage(lang);
            Repo.SaveSettings(s);
            LoadSettingsToUi();
        }
    }

    private void ApplySizePreset(double scale, double rowHeight, double arrowSize, double iconSize, double fontSize)
    {
        _suppressEvents = true;
        try
        {
            HudScaleSlider.Value = scale;
            RowHeightSlider.Value = rowHeight;
            ArrowSizeSlider.Value = arrowSize;
            AppIconSizeSlider.Value = iconSize;
            NameFontSizeSlider.Value = fontSize;
            foreach (var pair in new[] { (HudScaleSlider, HudScaleValue), (RowHeightSlider, RowHeightValue),
                (ArrowSizeSlider, ArrowSizeValue), (AppIconSizeSlider, AppIconSizeValue), (NameFontSizeSlider, NameFontSizeValue) })
            {
                pair.Item2.Text = pair.Item1.Value.ToString("0.#");
            }
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void SizeCompact_Click(object sender, RoutedEventArgs e) => ApplySizePreset(0.88, 32, 20, 20, 12);
    private void SizeStandard_Click(object sender, RoutedEventArgs e) => ApplySizePreset(1.0, 38, 24, 24, 13.5);
    private void SizeLarge_Click(object sender, RoutedEventArgs e) => ApplySizePreset(1.2, 46, 28, 28, 15);

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        StopKeyRecording(apply: false);
        var current = Repo.GetSettings();
        var candidate = current.Clone();

        var side = SelectedTag(HudSideCombo)?.ToString() ?? "Right";
        var valign = SelectedTag(HudVAlignCombo)?.ToString() ?? "Center";
        candidate.ActivationKey = ActivationKeyBox.Text.Trim();
        candidate.HudVisible = HudVisibleCheck.IsChecked == true;
        candidate.Topmost = TopmostCheck.IsChecked == true;
        candidate.ShowHeader = ShowHeaderCheck.IsChecked == true;
        candidate.ShowStatusBar = ShowStatusBarCheck.IsChecked == true;
        candidate.HudMode = SelectedTag(HudModeCombo)?.ToString() ?? HudModes.AlwaysVisible;
        if (SelectedTag(HudScreenCombo) is int screenIdx) candidate.HudScreen = screenIdx;
        candidate.HudAnchor = side + valign;
        candidate.HudOffsetX = HudOffsetXSlider.Value;
        candidate.HudOffsetY = HudOffsetYSlider.Value;
        candidate.HudScale = HudScaleSlider.Value;
        candidate.HudOpacity = HudOpacitySlider.Value;
        candidate.ArrowSize = ArrowSizeSlider.Value;
        candidate.AppIconSize = AppIconSizeSlider.Value;
        candidate.NameFontSize = NameFontSizeSlider.Value;
        candidate.RowHeight = RowHeightSlider.Value;
        candidate.RowSpacing = RowSpacingSlider.Value;
        candidate.InputTimeoutMs = (int)Math.Round(InputTimeoutSlider.Value);
        candidate.SuccessFeedbackMs = (int)Math.Round(SuccessFeedbackSlider.Value);
        candidate.ErrorFeedbackMs = (int)Math.Round(ErrorFeedbackSlider.Value);
        candidate.ShowInputFeedback = ShowInputFeedbackCheck.IsChecked == true;
        candidate.AutoExitOnSuccess = AutoExitOnSuccessCheck.IsChecked == true;
        candidate.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
        candidate.ThemePreset = SelectedTag(ThemePresetCombo)?.ToString() ?? AppThemePresets.TacticalDark;
        candidate.Language = SelectedTag(LanguageCombo)?.ToString() ?? candidate.Language;

        if (!ActivationKeyHelper.TryParse(candidate.ActivationKey, out _))
        {
            SaveStatusText.Text = Localizer.Instance.Get("ErrActivationKeyReserved");
            SaveStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            MainTabs.SelectedIndex = 1;
            ActivationKeyStatusText.Text = SaveStatusText.Text;
            ActivationKeyStatusText.Foreground = SaveStatusText.Foreground;
            return;
        }

        if (!Repo.SaveSettings(candidate))
        {
            SaveStatusText.Text = Localizer.Instance.Get("SaveFailedMessage");
            SaveStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            return;
        }

        var startupOk = StartupManager.SetEnabled(candidate.StartWithWindows);
        ActivationKeyBox.Text = ActivationKeyHelper.NormalizeName(candidate.ActivationKey);
        UpdateActivationKeyFriendlyLabel();
        UpdateHookStatusText();

        SaveStatusText.Text = startupOk
            ? Localizer.Instance.Get("SavedMessage")
            : Localizer.Instance.Get("SavedMessage") + " (" + Localizer.Instance.Get("LabelStartWithWindows") + ": !)";
        SaveStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        Logger.Info("Settings saved from SettingsWindow");
    }

    private void OpenConfigFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.ConfigDirectory);
    private void OpenLogsFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(Logger.LogDirectory);

    private void OpenNotices_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            var candidate = Path.Combine(dir, "THIRD-PARTY-NOTICES.md");
            if (File.Exists(candidate))
            {
                Process.Start(new ProcessStartInfo { FileName = candidate, UseShellExecute = true });
                return;
            }
            OpenFolder(dir);
        }
        catch (Exception ex)
        {
            Logger.Error("Failed opening third-party notices", ex);
        }
    }

    private static void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to open folder", ex);
        }
    }

    private void Hyperlink_RequestNavigate(object? sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = e.Uri.AbsoluteUri, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to open hyperlink", ex);
        }
        e.Handled = true;
    }

    public void SelectTab(int index)
    {
        if (index >= 0 && index < MainTabs.Items.Count) MainTabs.SelectedIndex = index;
    }
}
