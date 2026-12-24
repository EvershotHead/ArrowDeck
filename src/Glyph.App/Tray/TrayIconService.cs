using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows;

using ArrowDeck.Localization;
using Glyph.Core.Logging;

namespace Glyph.App.Tray;

public sealed class TrayIconService : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private TrayMenuWindow? _menuWindow;

    private bool _hudVisible = true;
    private bool _isListening;
    private bool _startupEnabled;
    private bool _isPaused;

    public Action? OpenGuiAction { get; set; }
    public Action? ToggleHudAction { get; set; }
    public Action? ToggleListeningAction { get; set; }
    public Action? TogglePauseAction { get; set; }
    public Action<bool>? ToggleStartupAction { get; set; }
    public Action? AboutAction { get; set; }

    public TrayIconService()
    {
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "ArrowDeck",
            Visible = false,
            Icon = LoadAppIcon() ?? SystemIcons.Application,
            ContextMenuStrip = null
        };

        _notifyIcon.DoubleClick += (_, _) => OpenGuiAction?.Invoke();
        _notifyIcon.MouseUp += (_, e) =>
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Right)
            {
                ShowTrayMenu();
            }
        };
    }

    public void Start()
    {
        _notifyIcon.Visible = true;
        Logger.Info("ArrowDeck tray icon started");
    }

    public void UpdateState(bool hudVisible, bool isListening, bool startupEnabled, bool isPaused = false)
    {
        _hudVisible = hudVisible;
        _isListening = isListening;
        _startupEnabled = startupEnabled;
        _isPaused = isPaused;
        RefreshTooltipText();
        if (_menuWindow is not null)
        {
            _menuWindow.Dispatcher.Invoke(() => _menuWindow.UpdateState(hudVisible, isListening, startupEnabled, isPaused));
        }
    }

    private void RefreshTooltipText()
    {
        _notifyIcon.Text = _isPaused ? Localizer.Instance.Get("TrayPausedToolTip") : Localizer.Instance.Get("AppName");
    }

    public void ShowBalloonTip(string title, string message, System.Windows.Forms.ToolTipIcon icon = System.Windows.Forms.ToolTipIcon.Info)
    {
        try
        {
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = message;
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(4000);
        }
        catch
        {
            // Balloon notifications are best-effort.
        }
    }

    public void Dispose()
    {
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menuWindow?.ForceClose();
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    public void ShowMenuForDiagnostics() => ShowTrayMenu();
    public TrayMenuWindow? MenuWindowForDiagnostics => _menuWindow;
    public string NotifyIconTextForDiagnostics => _notifyIcon.Text;

    private void ShowTrayMenu()
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            if (_menuWindow == null)
            {
                _menuWindow = new TrayMenuWindow
                {
                    OpenGuiAction = () => OpenGuiAction?.Invoke(),
                    ToggleHudAction = () => ToggleHudAction?.Invoke(),
                    ToggleListeningAction = () => ToggleListeningAction?.Invoke(),
                    TogglePauseAction = () => TogglePauseAction?.Invoke(),
                    ToggleStartupAction = enabled => ToggleStartupAction?.Invoke(enabled),
                    OpenConfigAction = () => OpenFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArrowDeck")),
                    OpenLogsAction = () => OpenFolder(Logger.LogDirectory),
                    AboutAction = () => AboutAction?.Invoke(),
                    ExitAction = () => System.Windows.Application.Current.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown())
                };
            }

            // Ensure config dir exists and refresh localized/open actions with current AppPaths overrides.
            try
            {
                var cfgDir = ArrowDeck.Core.AppPaths.ConfigDirectory;
                Directory.CreateDirectory(cfgDir);
            }
            catch { }

            _menuWindow.OpenConfigAction = () => OpenFolder(ArrowDeck.Core.AppPaths.ConfigDirectory);
            RefreshTooltipText();
            _menuWindow.UpdateState(_hudVisible, _isListening, _startupEnabled, _isPaused);

            var cursor = System.Windows.Forms.Cursor.Position;
            _menuWindow.ShowAt(new System.Windows.Point(cursor.X, cursor.Y));
        });
    }

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to open folder in Explorer", ex);
        }
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            var exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            var iconPath = Path.Combine(exeDir, "ArrowDeck.ico");
            if (File.Exists(iconPath))
            {
                return new Icon(iconPath);
            }

            var processPath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
            {
                var extracted = Icon.ExtractAssociatedIcon(processPath);
                if (extracted is not null) return extracted;
            }
        }
        catch
        {
            // Ignore and fall back to system icon.
        }
        return null;
    }
}
