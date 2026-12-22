using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;

using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Localization;
using ArrowDeck.UI.Common;

namespace ArrowDeck.UI.Hud;

public enum HudStatusKind
{
    Ready,
    Listening,
    Success,
    Error,
    Timeout,
    LaunchError
}

public enum HudRowHighlight
{
    Normal,
    Candidate,
    Dimmed,
    Success
}

public sealed class HudArrowCell : INotifyPropertyChanged
{
    private DirectionGlyphVisualState _state;

    public HudArrowCell(Direction direction, DirectionGlyphVisualState state = DirectionGlyphVisualState.Default)
    {
        Direction = direction;
        _state = state;
    }

    public Direction Direction { get; }

    public DirectionGlyphVisualState State
    {
        get => _state;
        set { if (_state != value) { _state = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class HudRowViewModel : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private ImageSource? _iconSource;
    private HudRowHighlight _highlight = HudRowHighlight.Normal;
    private Brush _rowBackgroundBrush = Brushes.Transparent;
    private Brush _accentBrush = Brushes.Transparent;
    private double _rowOpacity = 1.0;

    public HudRowViewModel(Guid id)
    {
        Id = id;
        IconSource = Applications.ShellIconProvider.GetPlaceholderIcon();
        Arrows = new ObservableCollection<HudArrowCell>();
    }

    public Guid Id { get; }

    public string Name
    {
        get => _name;
        private set { if (_name != value) { _name = value; OnPropertyChanged(); } }
    }

    public ImageSource? IconSource
    {
        get => _iconSource;
        set { if (!ReferenceEquals(_iconSource, value)) { _iconSource = value; OnPropertyChanged(); } }
    }

    public ObservableCollection<HudArrowCell> Arrows { get; }

    public IReadOnlyList<Direction> SequenceSnapshot { get; private set; } = Array.Empty<Direction>();

    public double RowOpacity
    {
        get => _rowOpacity;
        private set { if (Math.Abs(_rowOpacity - value) > 0.001) { _rowOpacity = value; OnPropertyChanged(); } }
    }

    public Brush RowBackgroundBrush
    {
        get => _rowBackgroundBrush;
        private set { _rowBackgroundBrush = value; OnPropertyChanged(); } }

    public Brush AccentBrush
    {
        get => _accentBrush;
        private set { _accentBrush = value; OnPropertyChanged(); }
    }

    public void UpdateFrom(ApplicationEntry entry)
    {
        Name = entry.Name;
        var seq = entry.Sequence.ToList();
        bool seqChanged = seq.Count != SequenceSnapshot.Count || !seq.SequenceEqual(SequenceSnapshot);
        SequenceSnapshot = seq;

        if (seqChanged)
        {
            Arrows.Clear();
            foreach (var d in seq) Arrows.Add(new HudArrowCell(d));
        }
    }

    public void ApplyHighlight(HudRowHighlight highlight, Brush normalBg, Brush candidateBg, Brush successBg, Brush candidateAccent, Brush successAccent)
    {
        _highlight = highlight;
        switch (highlight)
        {
            case HudRowHighlight.Candidate:
                RowBackgroundBrush = candidateBg;
                AccentBrush = candidateAccent;
                RowOpacity = 1.0;
                break;
            case HudRowHighlight.Success:
                RowBackgroundBrush = successBg;
                AccentBrush = successAccent;
                RowOpacity = 1.0;
                break;
            case HudRowHighlight.Dimmed:
                RowBackgroundBrush = normalBg;
                AccentBrush = Brushes.Transparent;
                RowOpacity = 0.46;
                break;
            default:
                RowBackgroundBrush = normalBg;
                AccentBrush = Brushes.Transparent;
                RowOpacity = 1.0;
                break;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class HudViewModel : INotifyPropertyChanged
{
    private string _subtitleText = Localizer.Instance.Get("HudHeaderSubtitle");
    private string _statusText = Localizer.Instance.Get("HudReady");
    private string _appCountText = "00";
    private Brush _statusBrush = new SolidColorBrush(Color.FromRgb(0xB8, 0xC6, 0xD4));
    private Brush _panelBorderBrush = new SolidColorBrush(Color.FromRgb(0x4A, 0x58, 0x68));
    private Brush _panelBackgroundBrush = new SolidColorBrush(Color.FromArgb(235, 22, 28, 35));
    private Brush _normalRowBrush = new SolidColorBrush(Color.FromArgb(235, 32, 40, 50));
    private Brush _candidateRowBrush = new SolidColorBrush(Color.FromArgb(255, 56, 68, 86));
    private Brush _successRowBrush = new SolidColorBrush(Color.FromArgb(255, 32, 68, 48));
    private Brush _candidateAccentBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
    private Brush _successAccentBrush = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
    private Color _panelBaseColor = Color.FromRgb(22, 28, 35);
    private Color _listeningBorderColor = Color.FromRgb(0xE8, 0xB8, 0x40);
    private Color _idleBorderColor = Color.FromRgb(74, 88, 104);

    private double _scale = 1.0;
    private double _rowHeight = 38;
    private double _rowSpacing = 2;
    private double _appIconSize = 24;
    private double _nameFontSize = 13.5;
    private double _arrowSize = 24;
    private double _bodyMaxHeight = 600;
    private Visibility _headerVisibility = Visibility.Visible;
    private Visibility _statusBarVisibility = Visibility.Visible;
    private Visibility _emptyHintVisibility = Visibility.Visible;
    private Visibility _inputStripVisibility = Visibility.Collapsed;
    private Thickness _rowItemMargin = new(0, 1, 0, 1);

    public HudStatusKind StatusKind { get; private set; } = HudStatusKind.Ready;

    public HudViewModel()
    {
        Rows = new ObservableCollection<HudRowViewModel>();
        StripArrows = new ObservableCollection<HudArrowCell>();
        StripArrows.CollectionChanged += (_, _) => InputStripVisibility = StripArrows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public ObservableCollection<HudRowViewModel> Rows { get; }
    public ObservableCollection<HudArrowCell> StripArrows { get; }

    public string SubtitleText { get => _subtitleText; private set => SetField(ref _subtitleText, value); }
    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }
    public string AppCountText { get => _appCountText; private set => SetField(ref _appCountText, value); }

    public Brush StatusBrush { get => _statusBrush; private set => SetField(ref _statusBrush, value); }
    public Brush PanelBorderBrush { get => _panelBorderBrush; private set => SetField(ref _panelBorderBrush, value); }
    public Brush PanelBackgroundBrush { get => _panelBackgroundBrush; private set => SetField(ref _panelBackgroundBrush, value); }

    public double Scale { get => _scale; set => SetField(ref _scale, value); }
    public double RowHeight { get => _rowHeight; set => SetField(ref _rowHeight, value); }
    public double RowSpacing
    {
        get => _rowSpacing;
        set
        {
            if (SetField(ref _rowSpacing, value)) RowItemMargin = new Thickness(0, value / 2.0, 0, value / 2.0);
        }
    }
    public Thickness RowItemMargin { get => _rowItemMargin; private set => SetField(ref _rowItemMargin, value); }
    public double AppIconSize { get => _appIconSize; set => SetField(ref _appIconSize, value); }
    public double NameFontSize { get => _nameFontSize; set => SetField(ref _nameFontSize, value); }
    public double ArrowSize { get => _arrowSize; set => SetField(ref _arrowSize, value); }
    public double BodyMaxHeight { get => _bodyMaxHeight; set => SetField(ref _bodyMaxHeight, value); }

    public Visibility HeaderVisibility { get => _headerVisibility; private set => SetField(ref _headerVisibility, value); }
    public Visibility StatusBarVisibility { get => _statusBarVisibility; private set => SetField(ref _statusBarVisibility, value); }
    public Visibility EmptyHintVisibility { get => _emptyHintVisibility; private set => SetField(ref _emptyHintVisibility, value); }
    public Visibility InputStripVisibility { get => _inputStripVisibility; private set => SetField(ref _inputStripVisibility, value); }

    public void SyncRows(IReadOnlyList<ApplicationEntry> enabledSorted)
    {
        var existing = Rows.ToDictionary(r => r.Id, r => r);
        var next = new List<HudRowViewModel>(enabledSorted.Count);
        foreach (var entry in enabledSorted)
        {
            if (existing.TryGetValue(entry.Id, out var vm))
            {
                vm.UpdateFrom(entry);
            }
            else
            {
                vm = new HudRowViewModel(entry.Id);
                vm.UpdateFrom(entry);
            }
            next.Add(vm);
        }

        // Reorder in place to avoid recreating containers when the set is unchanged.
        bool sameOrder = next.Count == Rows.Count && next.Zip(Rows, (a, b) => ReferenceEquals(a, b)).All(x => x);
        if (!sameOrder)
        {
            Rows.Clear();
            foreach (var vm in next) Rows.Add(vm);
        }

        EmptyHintVisibility = Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AppCountText = Rows.Count.ToString("00");
    }

    public void ApplyAppearance(ArrowDeckSettings s)
    {
        Scale = s.HudScale;
        RowHeight = s.RowHeight;
        RowSpacing = s.RowSpacing;
        AppIconSize = s.AppIconSize;
        NameFontSize = s.NameFontSize;
        ArrowSize = s.ArrowSize;
        HeaderVisibility = s.ShowHeader ? Visibility.Visible : Visibility.Collapsed;
        StatusBarVisibility = s.ShowStatusBar ? Visibility.Visible : Visibility.Collapsed;

        switch (s.ThemePreset)
        {
            case AppThemePresets.MidnightBlue:
                _panelBaseColor = Color.FromRgb(12, 24, 42);
                _normalRowBrush = new SolidColorBrush(Color.FromArgb(235, 20, 34, 56));
                _candidateRowBrush = new SolidColorBrush(Color.FromArgb(255, 34, 58, 94));
                _successRowBrush = new SolidColorBrush(Color.FromArgb(255, 26, 66, 54));
                _idleBorderColor = Color.FromRgb(62, 92, 136);
                _listeningBorderColor = Color.FromRgb(92, 200, 255);
                _candidateAccentBrush = new SolidColorBrush(Color.FromRgb(92, 200, 255));
                break;
            case AppThemePresets.HighContrast:
                _panelBaseColor = Color.FromRgb(5, 7, 10);
                _normalRowBrush = new SolidColorBrush(Color.FromArgb(255, 16, 20, 26));
                _candidateRowBrush = new SolidColorBrush(Color.FromArgb(255, 54, 72, 96));
                _successRowBrush = new SolidColorBrush(Color.FromArgb(255, 30, 78, 40));
                _idleBorderColor = Color.FromRgb(170, 186, 204);
                _listeningBorderColor = Color.FromRgb(255, 208, 0);
                _candidateAccentBrush = new SolidColorBrush(Color.FromRgb(255, 208, 0));
                break;
            default: // TacticalDark
                _panelBaseColor = Color.FromRgb(22, 28, 35);
                _normalRowBrush = new SolidColorBrush(Color.FromArgb(235, 32, 40, 50));
                _candidateRowBrush = new SolidColorBrush(Color.FromArgb(255, 56, 68, 86));
                _successRowBrush = new SolidColorBrush(Color.FromArgb(255, 32, 68, 48));
                _idleBorderColor = Color.FromRgb(74, 88, 104);
                _listeningBorderColor = Color.FromRgb(0xE8, 0xB8, 0x40);
                _candidateAccentBrush = new SolidColorBrush(Color.FromRgb(232, 184, 64));
                break;
        }

        _successAccentBrush = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        PanelBackgroundBrush = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(s.HudOpacity * 255, 0, 255), _panelBaseColor.R, _panelBaseColor.G, _panelBaseColor.B));
        SubtitleText = Localizer.Instance.Get("HudHeaderSubtitle");
        RefreshStatusVisuals(null);
        ResetAllRowHighlights();
    }

    public void SetOpacitySetting(double opacity)
    {
        PanelBackgroundBrush = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(opacity * 255, 0, 255), _panelBaseColor.R, _panelBaseColor.G, _panelBaseColor.B));
    }

    public void SetStatus(HudStatusKind kind, string? customText = null)
    {
        StatusKind = kind;
        RefreshStatusVisuals(customText);
    }

    private void RefreshStatusVisuals(string? customText)
    {
        switch (StatusKind)
        {
            case HudStatusKind.Listening:
                StatusText = customText ?? Localizer.Instance.Get("HudListening");
                StatusBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0xC5, 0x42));
                PanelBorderBrush = new SolidColorBrush(_listeningBorderColor);
                break;
            case HudStatusKind.Success:
                StatusText = customText ?? Localizer.Instance.Get("HudSuccess");
                StatusBrush = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
                PanelBorderBrush = new SolidColorBrush(Color.FromRgb(0x6C, 0xC4, 0x6A));
                break;
            case HudStatusKind.Error:
            case HudStatusKind.LaunchError:
                StatusText = customText ?? Localizer.Instance.Get("HudInvalid");
                StatusBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B));
                PanelBorderBrush = new SolidColorBrush(Color.FromRgb(0xD8, 0x4A, 0x4A));
                break;
            case HudStatusKind.Timeout:
                StatusText = customText ?? Localizer.Instance.Get("HudTimeout");
                StatusBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
                PanelBorderBrush = new SolidColorBrush(Color.FromRgb(0xB8, 0x90, 0x36));
                break;
            default: // Ready
                StatusText = customText ?? Localizer.Instance.Get("HudReady");
                StatusBrush = new SolidColorBrush(Color.FromRgb(0xB8, 0xC6, 0xD4));
                PanelBorderBrush = new SolidColorBrush(_idleBorderColor);
                break;
        }
    }

    public void DimNonCandidates(IReadOnlyList<HudRowViewModel> allRows, ISet<Guid> candidateIds, Guid? successId)
    {
        foreach (var row in allRows)
        {
            HudRowHighlight h;
            if (successId.HasValue) h = row.Id == successId.Value ? HudRowHighlight.Success : HudRowHighlight.Normal;
            else h = candidateIds.Contains(row.Id) ? HudRowHighlight.Candidate : HudRowHighlight.Dimmed;
            row.ApplyHighlight(h, _normalRowBrush, _candidateRowBrush, _successRowBrush, _candidateAccentBrush, _successAccentBrush);
        }
    }

    public void ResetAllRowHighlights()
    {
        foreach (var row in Rows)
        {
            row.ApplyHighlight(HudRowHighlight.Normal, _normalRowBrush, _candidateRowBrush, _successRowBrush, _candidateAccentBrush, _successAccentBrush);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
