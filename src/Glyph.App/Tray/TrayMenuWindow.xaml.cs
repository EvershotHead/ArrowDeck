using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using ArrowDeck.Localization;

namespace Glyph.App.Tray;

public partial class TrayMenuWindow : Window
{
    private bool _allowClose;
    private bool _hudVisible = true;
    private bool _isListening;
    private bool _startupEnabled;

    public Action? OpenGuiAction { get; set; }
    public Action? ToggleHudAction { get; set; }
    public Action? ToggleListeningAction { get; set; }
    public Action<bool>? ToggleStartupAction { get; set; }
    public Action? OpenConfigAction { get; set; }
    public Action? OpenLogsAction { get; set; }
    public Action? AboutAction { get; set; }
    public Action? ExitAction { get; set; }

    public TrayMenuWindow()
    {
        InitializeComponent();
        Deactivated += (_, _) => Hide();
        Loaded += (_, _) => RefreshTexts();
        Localizer.Instance.PropertyChanged += (_, _) => Dispatcher.Invoke(RefreshTexts);
        RefreshTexts();
    }

    public void UpdateState(bool hudVisible, bool isListening, bool startupEnabled)
    {
        _hudVisible = hudVisible;
        _isListening = isListening;
        _startupEnabled = startupEnabled;
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        var loc = Localizer.Instance;
        Title = loc.Get("AppName");
        OpenSettingsLabel.Text = loc.Get("TrayOpenSettings");
        HudLabel.Text = loc.Get("TrayShowHud");
        HudCheck.Text = _hudVisible ? "✓" : string.Empty;
        ListeningLabel.Text = _isListening ? loc.Get("TrayStopListening") : loc.Get("TrayStartListening");
        ListeningCheck.Text = _isListening ? "✓" : string.Empty;
        StartupLabel.Text = loc.Get("TrayStartWithWindows");
        StartupCheck.Text = _startupEnabled ? "✓" : string.Empty;
        OpenConfigLabel.Text = loc.Get("TrayOpenConfigFolder");
        OpenLogsLabel.Text = loc.Get("TrayOpenLogsFolder");
        AboutLabel.Text = loc.Get("TrayAbout");
        ExitLabel.Text = loc.Get("TrayExit");
    }

    public void ShowAt(System.Windows.Point screenPoint)
    {
        if (!IsVisible) Show();

        RefreshTexts();
        UpdateLayout();

        var dpi = VisualTreeHelper.GetDpi(this);
        var x = screenPoint.X / dpi.DpiScaleX;
        var y = screenPoint.Y / dpi.DpiScaleY;

        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)screenPoint.X, (int)screenPoint.Y));
        var work = screen.WorkingArea;
        var workLeft = work.Left / dpi.DpiScaleX;
        var workTop = work.Top / dpi.DpiScaleY;
        var workRight = work.Right / dpi.DpiScaleX;
        var workBottom = work.Bottom / dpi.DpiScaleY;

        // Place menu above-right of tray cursor, clamped to monitor working area.
        var left = x + 6;
        var top = y - ActualHeight - 6;
        if (left + ActualWidth > workRight) left = x - ActualWidth - 6;

        left = Math.Max(workLeft, Math.Min(left, workRight - ActualWidth));
        top = Math.Max(workTop, Math.Min(top, workBottom - ActualHeight));

        Left = left;
        Top = top;

        Activate();
        Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void Item_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is Border b) b.Background = new SolidColorBrush(Color.FromArgb(255, 45, 58, 74));
    }

    private void Item_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is Border b) b.Background = Brushes.Transparent;
    }

    private void OpenSettings_Click(object sender, MouseButtonEventArgs e) { OpenGuiAction?.Invoke(); Hide(); }
    private void ToggleHud_Click(object sender, MouseButtonEventArgs e) { ToggleHudAction?.Invoke(); Hide(); }
    private void ToggleListening_Click(object sender, MouseButtonEventArgs e) { ToggleListeningAction?.Invoke(); Hide(); }
    private void Startup_Click(object sender, MouseButtonEventArgs e)
    {
        _startupEnabled = !_startupEnabled;
        ToggleStartupAction?.Invoke(_startupEnabled);
        UpdateState(_hudVisible, _isListening, _startupEnabled);
    }
    private void OpenConfig_Click(object sender, MouseButtonEventArgs e) { OpenConfigAction?.Invoke(); Hide(); }
    private void OpenLogs_Click(object sender, MouseButtonEventArgs e) { OpenLogsAction?.Invoke(); Hide(); }
    private void About_Click(object sender, MouseButtonEventArgs e) { AboutAction?.Invoke(); Hide(); }
    private void Exit_Click(object sender, MouseButtonEventArgs e)
    {
        Hide();
        ExitAction?.Invoke();
        ForceClose();
    }
}

