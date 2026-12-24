using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

using ArrowDeck.Applications;
using ArrowDeck.Core;
using Color = System.Windows.Media.Color;
using Size = System.Windows.Size;
using Point = System.Windows.Point;
using ArrowDeck.Core.Applications;
using ArrowDeck.Input;
using ArrowDeck.Localization;
using ArrowDeck.UI.Common;
using Glyph.Core.Logging;
using Glyph.Win32.Windowing;

namespace ArrowDeck.UI.Hud;

/// <summary>
/// Right-side vertical stratagem-style HUD window.
/// Never steals keyboard focus (WS_EX_NOACTIVATE, ShowActivated=False, WM_MOUSEACTIVATE ignored).
/// </summary>
public partial class StratagemHudWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_NOACTIVATE = 0x08000000L;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;
    private const long WS_EX_APPWINDOW = 0x00040000L;

    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);

    private readonly HudViewModel _vm;
    private ShellIconProvider _iconProvider;
    private IntPtr _hwnd;
    private ArrowDeckSettings _settings = new();

    private InputSessionState _lastControllerState = InputSessionState.Idle;
    private IReadOnlyList<Direction> _controllerBuffer = Array.Empty<Direction>();
    private Guid? _successEntryId;
    private int _bannerGeneration;
    private int _refreshToken;
    private string _lastAppListSignature = string.Empty;
    private readonly HashSet<string> _loadedIconKeys = new(StringComparer.OrdinalIgnoreCase);
    private bool _isPaused;

    public StratagemHudWindow()
    {
        InitializeComponent();
        _vm = new HudViewModel();
        DataContext = _vm;
        _iconProvider = new ShellIconProvider(AppPaths.IconsDirectory);

        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) =>
        {
            UpdateMaxBodyHeight();
            PositionHud();
            RefreshVisibility();
        };
        SizeChanged += (_, _) =>
        {
            if (IsVisible && _hwnd != IntPtr.Zero) PositionHud();
        };
        Localizer.Instance.PropertyChanged += (_, _) => Dispatcher.Invoke(() =>
        {
            _vm.SetStatus(_vm.StatusKind);
        });

        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) =>
        {
            Dispatcher.Invoke(() =>
            {
                UpdateMaxBodyHeight();
                PositionHud();
            });
        };
    }

    public bool IsUsingLocalArrows => ArrowDeckArrowSource.IsUsingCustomSvg;
    public string StatusTextForDiagnostics => _vm.StatusText;
    public HudStatusKind StatusKindForDiagnostics => _vm.StatusKind;
    public long ExStyleForDiagnostics => _hwnd != IntPtr.Zero ? GetWindowLongPtrW(_hwnd, GWL_EXSTYLE).ToInt64() : 0L;
    public int RowCountForDiagnostics => _vm.Rows.Count;

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            if (_hwnd != IntPtr.Zero)
            {
                ApplyNoActivateWindowStyles();
                var src = HwndSource.FromHwnd(_hwnd);
                if (src is not null)
                {
                    src.CompositionTarget!.BackgroundColor = Colors.Transparent;
                    src.AddHook(WndProc);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warning($"HUD SourceInitialized style setup warning: {ex.Message}");
        }
    }

    private void ApplyNoActivateWindowStyles()
    {
        if (_hwnd == IntPtr.Zero) return;
        var exStyle = GetWindowLongPtrW(_hwnd, GWL_EXSTYLE).ToInt64();
        exStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
        exStyle &= ~WS_EX_APPWINDOW;
        SetWindowLongPtrW(_hwnd, GWL_EXSTYLE, new IntPtr(exStyle));
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }

        // WM_DISPLAYCHANGE or WM_DPICHANGED -> reposition without activation
        if (msg == 0x007E /* WM_DISPLAYCHANGE */ || msg == 0x02E0 /* WM_DPICHANGED */)
        {
            Dispatcher.BeginInvoke(() =>
            {
                UpdateMaxBodyHeight();
                PositionHud();
            });
        }

        return IntPtr.Zero;
    }

    public void RebindIconProviderDirectory(string iconsDirectory)
    {
        _iconProvider = new ShellIconProvider(iconsDirectory);
    }

    public void ApplySettings(ArrowDeckSettings settings)
    {
        _settings = settings.Clone();
        _settings.Normalize();

        if (_iconProvider is null) _iconProvider = new ShellIconProvider(AppPaths.IconsDirectory);
        _vm.ApplyAppearance(_settings);
        _vm.SetOpacitySetting(_settings.HudOpacity);
        ApplyRowHighlightsForCurrentState();
        ApplyTopmostSetting();

        UpdateMaxBodyHeight();
        if (IsVisible) PositionHud();
        RefreshVisibility();
    }

    private void ApplyTopmostSetting()
    {
        Topmost = _settings.Topmost;
        if (_hwnd != IntPtr.Zero)
        {
            SetWindowPos(_hwnd, _settings.Topmost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    public void RefreshApplications(IEnumerable<ApplicationEntry> entries)
    {
        var enabled = entries.Where(e => e.Enabled).OrderBy(e => e.SortOrder).ToList();
        var signature = string.Join(";", enabled.Select(e =>
            $"{e.Id}|{e.Name}|{e.IconPath}|{e.TargetPath}|{string.Join(",", e.Sequence)}"));

        if (string.Equals(signature, _lastAppListSignature, StringComparison.Ordinal))
        {
            // App list unchanged: don't reload icons or rebuild rows on pure HUD appearance/position updates.
            ApplyRowHighlightsForCurrentState();
            if (IsVisible) PositionHud();
            RefreshVisibility();
            return;
        }

        _lastAppListSignature = signature;
        _vm.SyncRows(enabled);
        _refreshToken++;
        var token = _refreshToken;

        // Collect rows needing icon resolution and load them SEQUENTIALLY on one background thread.
        // Shell IShellItemImageFactory is not reliable when hammered from many parallel MTA threads.
        var pendingIcons = new List<(HudRowViewModel Row, ApplicationEntry Entry)>();
        foreach (var row in _vm.Rows.ToList())
        {
            var entry = enabled.First(e => e.Id == row.Id);
            var iconKey = $"{entry.Id}|{entry.IconPath}|{entry.TargetPath}|{entry.Name}";
            if (_loadedIconKeys.Contains(iconKey)) continue;
            _loadedIconKeys.Add(iconKey);
            pendingIcons.Add((row, entry));
        }

        if (pendingIcons.Count > 0)
        {
            var provider = _iconProvider;
            _ = Task.Run(() =>
            {
                foreach (var (rowRef, entry) in pendingIcons)
                {
                    ImageSource icon;
                    try { icon = provider.GetIcon(entry.IconPath, entry.TargetPath); }
                    catch (Exception ex)
                    {
                        Logger.Warning($"Icon loading failed for '{entry.Name}': {ex.Message}");
                        icon = ShellIconProvider.GetPlaceholderIcon();
                    }

                    Dispatcher.BeginInvoke(() =>
                    {
                        if (token == _refreshToken && ReferenceEquals(_vm.Rows.FirstOrDefault(r => r.Id == rowRef.Id), rowRef))
                        {
                            rowRef.IconSource = icon;
                        }
                    });
                }
            });
        }

        // Prune icon cache keys for removed entries.
        var validIds = new HashSet<string>(enabled.Select(e => $"{e.Id}|{e.IconPath}|{e.TargetPath}|{e.Name}"), StringComparer.OrdinalIgnoreCase);
        foreach (var key in _loadedIconKeys.Where(k => !validIds.Contains(k)).ToList()) _loadedIconKeys.Remove(key);

        ApplyRowHighlightsForCurrentState();
        if (IsVisible) PositionHud();
        RefreshVisibility();
    }

    public void HandleInputEffects(
        IReadOnlyList<InputEffect> effects,
        IReadOnlyList<Direction> currentBuffer,
        InputSessionState state,
        IReadOnlyList<ApplicationEntry> candidates)
    {
        _lastControllerState = state;
        _controllerBuffer = currentBuffer.ToList();

        var matched = effects.OfType<SequenceMatchedEffect>().LastOrDefault();
        var invalid = effects.OfType<InvalidSequenceEffect>().LastOrDefault();
        var timeout = effects.OfType<SequenceClearedEffect>().LastOrDefault();
        var ended = effects.OfType<SessionEndedEffect>().FirstOrDefault(e => e.Reason != SessionEndReason.Success);

        if (matched is not null)
        {
            _successEntryId = matched.Entry.Id;
            _vm.SetStatus(HudStatusKind.Success);
            SetStripArrows(matched.Sequence, DirectionGlyphVisualState.Success);
            UpdateRowHighlights();
            _vm.StripArrows.ToList(); // keep collection observable
            ScheduleFeedbackReset(_settings.SuccessFeedbackMs, returnTo: _settings.AutoExitOnSuccess ? InputSessionState.Idle : InputSessionState.Listening);
            RefreshVisibility();
            PositionHud();
            return;
        }

        _successEntryId = null;

        if (ended is not null)
        {
            CancelFeedbackTimers();
            _vm.SetStatus(HudStatusKind.Ready);
            SetStripArrows(Array.Empty<Direction>(), DirectionGlyphVisualState.Default);
            ApplyRowHighlightsForCurrentState();
            RefreshVisibility();
            PositionHud();
            return;
        }

        if (invalid is not null && _settings.ShowInputFeedback)
        {
            _vm.SetStatus(HudStatusKind.Error);
            SetStripArrows(invalid.InvalidBuffer, DirectionGlyphVisualState.Error);
            UpdateRowHighlights();
            ScheduleFeedbackReset(_settings.ErrorFeedbackMs, returnTo: InputSessionState.Listening);
            RefreshVisibility();
            PositionHud();
            return;
        }

        if (timeout is not null && _settings.ShowInputFeedback)
        {
            _vm.SetStatus(HudStatusKind.Timeout);
            SetStripArrows(timeout.PreviousBuffer, DirectionGlyphVisualState.Dimmed);
            UpdateRowHighlights();
            ScheduleFeedbackReset(_settings.ErrorFeedbackMs, returnTo: InputSessionState.Listening);
            RefreshVisibility();
            PositionHud();
            return;
        }

        // Normal partial input / session start
        if (state == InputSessionState.Listening || effects.OfType<SessionStartedEffect>().Any())
        {
            CancelFeedbackTimers();
            _vm.SetStatus(HudStatusKind.Listening);
            SetStripArrows(currentBuffer, DirectionGlyphVisualState.Entered);
        }

        UpdateRowHighlights();
        RefreshVisibility();
        PositionHud();
    }

    private void ScheduleFeedbackReset(int durationMs, InputSessionState returnTo)
    {
        var gen = ++_bannerGeneration;
        Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                await Task.Delay(Math.Max(50, durationMs));
                if (gen != _bannerGeneration || _vm.StatusKind == HudStatusKind.Ready) return;
                ApplyBaseBannerState(returnTo);
            }
            catch { }
        });
    }

    private void CancelFeedbackTimers() => _bannerGeneration++;

    public void ShowLaunchFailure(string appName, string errorDetail)
    {
        CancelFeedbackTimers();
        var gen = _bannerGeneration;
        var shortDetail = string.IsNullOrWhiteSpace(errorDetail) ? appName : errorDetail.Trim();
        if (shortDetail.Length > 48) shortDetail = shortDetail.Substring(0, 48) + "…";
        _vm.SetStatus(HudStatusKind.LaunchError, Localizer.Instance.Format("HudLaunchError", shortDetail));
        RefreshVisibility();
        PositionHud();

        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(Math.Max(1500, _settings.ErrorFeedbackMs * 2));
            if (gen != _bannerGeneration) return;
            ApplyBaseBannerState(_lastControllerState);
        });
    }

    private void ApplyBaseBannerState(InputSessionState state)
    {
        _successEntryId = null;
        if (state == InputSessionState.Listening)
        {
            _vm.SetStatus(HudStatusKind.Listening);
            SetStripArrows(_controllerBuffer, DirectionGlyphVisualState.Entered);
        }
        else
        {
            _vm.SetStatus(HudStatusKind.Ready);
            SetStripArrows(Array.Empty<Direction>(), DirectionGlyphVisualState.Default);
        }
        ApplyRowHighlightsForCurrentState();
        RefreshVisibility();
        PositionHud();
    }

    private void SetStripArrows(IReadOnlyList<Direction> buffer, DirectionGlyphVisualState state)
    {
        _vm.StripArrows.Clear();
        foreach (var d in buffer)
        {
            _vm.StripArrows.Add(new HudArrowCell(d, state));
        }
    }

    private void UpdateRowHighlights()
    {
        ApplyRowHighlightsForCurrentState();
    }

    private void ApplyRowHighlightsForCurrentState()
    {
        if (_successEntryId.HasValue)
        {
            _vm.ResetAllRowHighlights();
            var successId = _successEntryId;
            var ids = new HashSet<Guid>(_vm.Rows.Where(r => r.Id == successId.Value).Select(r => r.Id));
            _vm.DimNonCandidates(_vm.Rows.ToList(), ids, successId);
            // Also set success arrow keycaps on the matched row only.
            foreach (var row in _vm.Rows)
            {
                foreach (var cell in row.Arrows) cell.State = row.Id == successId.Value ? DirectionGlyphVisualState.Success : DirectionGlyphVisualState.Default;
            }
            return;
        }

        if (_lastControllerState == InputSessionState.Listening && _controllerBuffer.Count > 0)
        {
            var buffer = _controllerBuffer.ToArray();
            var candidateIds = new HashSet<Guid>();
            foreach (var row in _vm.Rows)
            {
                bool matches = SequenceValidator.IsPrefixOf(buffer, row.SequenceSnapshot);
                if (matches) candidateIds.Add(row.Id);

                for (int i = 0; i < row.Arrows.Count; i++)
                {
                    // Only highlight entered positions on rows that are still viable candidates.
                    row.Arrows[i].State = (matches && i < buffer.Length)
                        ? DirectionGlyphVisualState.Entered
                        : DirectionGlyphVisualState.Default;
                }
            }
            _vm.DimNonCandidates(_vm.Rows.ToList(), candidateIds, null);
        }
        else
        {
            foreach (var row in _vm.Rows)
            {
                foreach (var cell in row.Arrows) cell.State = DirectionGlyphVisualState.Default;
            }
            _vm.ResetAllRowHighlights();
        }
    }

    public void RefreshVisibility()
    {
        if (_isPaused || !_settings.HudVisible)
        {
            HideHud();
            return;
        }

        bool listeningOrTransient = _vm.StatusKind is HudStatusKind.Listening or HudStatusKind.Success or HudStatusKind.Error or HudStatusKind.Timeout or HudStatusKind.LaunchError;
        bool shouldShow = _settings.HudMode == HudModes.AlwaysVisible || listeningOrTransient;

        if (shouldShow) ShowHudWithoutActivation();
        else HideHud();
    }

    private void ShowHudWithoutActivation()
    {
        if (!IsVisible)
        {
            // Ensure HWND and styles exist before first Show.
            Show();
            ApplyNoActivateWindowStyles();
        }
        PositionHud();
        if (_hwnd != IntPtr.Zero)
        {
            SetWindowPos(_hwnd, _settings.Topmost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    private void HideHud()
    {
        if (IsVisible) Hide();
    }

    /// <summary>
    /// Suppresses HUD display while ArrowDeck is paused from the tray (without changing saved settings).
    /// Restores the configured HUD visibility rules when resumed.
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (_isPaused == paused)
        {
            if (paused) RefreshVisibility();
            return;
        }

        _isPaused = paused;
        if (_isPaused)
        {
            CancelFeedbackTimers();
            _successEntryId = null;
            _lastControllerState = InputSessionState.Idle;
            _controllerBuffer = Array.Empty<Direction>();
            _vm.SetStatus(HudStatusKind.Ready);
            SetStripArrows(Array.Empty<Direction>(), DirectionGlyphVisualState.Default);
            ApplyRowHighlightsForCurrentState();
        }
        RefreshVisibility();
    }

    private void UpdateMaxBodyHeight()
    {
        try
        {
            var workRect = GetTargetMonitorWorkAreaDips();
            // Reserve space for header/footer/offsets and allow scrolling beyond ~72% of work area.
            var maxBody = workRect.Height * 0.72 - 90;
            _vm.BodyMaxHeight = Math.Max(120, maxBody);
        }
        catch { }
    }

    public void PositionHud()
    {
        if (_hwnd == IntPtr.Zero)
        {
            // Handle might not be created yet; measure still works for size and we position after Show.
            try { RootBorder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); } catch { }
        }

        var workAreaDips = GetTargetMonitorWorkAreaDips();
        double width = ActualWidth > 1 ? ActualWidth : RootBorder.DesiredSize.Width;
        double height = ActualHeight > 1 ? ActualHeight : RootBorder.DesiredSize.Height;
        if (width <= 0 || height <= 0)
        {
            try
            {
                RootBorder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                width = Math.Max(width, RootBorder.DesiredSize.Width);
                height = Math.Max(height, RootBorder.DesiredSize.Height);
            }
            catch { }
        }
        if (width <= 0 || height <= 0) return;

        var anchor = ArrowDeckSettings.NormalizeAnchor(_settings.HudAnchor);
        bool isLeft = anchor.StartsWith("Left", StringComparison.Ordinal);
        double left = isLeft
            ? workAreaDips.Left + _settings.HudOffsetX
            : workAreaDips.Right - width - _settings.HudOffsetX;

        double top;
        if (anchor.EndsWith("Top", StringComparison.Ordinal))
        {
            top = workAreaDips.Top + 36 + _settings.HudOffsetY;
        }
        else if (anchor.EndsWith("Bottom", StringComparison.Ordinal))
        {
            top = workAreaDips.Bottom - height - 36 + _settings.HudOffsetY;
        }
        else // Center
        {
            top = workAreaDips.Top + (workAreaDips.Height - height) / 2.0 + _settings.HudOffsetY;
        }

        // Clamp within monitor working area with at least 6 DIP margin so never off-screen.
        var pad = 6.0;
        left = Math.Clamp(left, workAreaDips.Left + pad, Math.Max(workAreaDips.Left + pad, workAreaDips.Right - width - pad));
        top = Math.Clamp(top, workAreaDips.Top + pad, Math.Max(workAreaDips.Top + pad, workAreaDips.Bottom - height - pad));

        Left = left;
        Top = top;
    }

    private Rect GetTargetMonitorWorkAreaDips()
    {
        var monitors = MonitorHelper.GetAllMonitors();
        MonitorHelper.MonitorDescriptor? target = null;
        if (_settings.HudScreen >= 0 && _settings.HudScreen < monitors.Count)
            target = monitors[_settings.HudScreen];
        target ??= monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];

        var rc = target.WorkArea;
        Matrix fromDevice = Matrix.Identity;
        try
        {
            PresentationSource? src = _hwnd != IntPtr.Zero ? HwndSource.FromHwnd(_hwnd) : PresentationSource.FromVisual(this);
            if (src?.CompositionTarget is not null) fromDevice = src.CompositionTarget.TransformFromDevice;
        }
        catch { }

        var p1 = fromDevice.Transform(new Point(rc.Left, rc.Top));
        var p2 = fromDevice.Transform(new Point(rc.Right, rc.Bottom));
        return new Rect(p1.X, p1.Y, Math.Max(1, p2.X - p1.X), Math.Max(1, p2.Y - p1.Y));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
