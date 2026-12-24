using System.IO;
using System.Threading;
using System.Windows;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;

using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Localization;
using ArrowDeck.Diagnostics;
using Glyph.App.Startup;
using Glyph.App.Tray;
using Glyph.Core.Logging;

namespace Glyph.App;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\ArrowDeck.SingleInstance.8E3B2F1A-4C6D-4F2E";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showSettingsEvent;
    private CancellationTokenSource? _singleInstanceCts;
    private ArrowDeckHost? _host;
    private ArrowDeck.UI.Hud.StratagemHudWindow? _hudWindow;
    private TrayIconService? _tray;
    private DiagnosticBridge? _diagnostics;
    private bool _exiting;

    public ApplicationRepository Repository { get; private set; } = null!;
    public ArrowDeckHost? Host => _host;
    public Window? HudWindowForDiagnostics { get; internal set; }

    public static App CurrentApp => (App)System.Windows.Application.Current;

    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            Logger.Error("Unhandled UI dispatcher exception", e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            try
            {
                if (e.ExceptionObject is Exception ex)
                {
                    Logger.Error("Unhandled domain exception (stopping hook for safety)", ex);
                }
                _host?.StopHook();
            }
            catch { }
        };
        System.Windows.Forms.Application.ApplicationExit += (_, _) =>
        {
            // WinForms notify icon cleanup is handled in OnExit; no-op here.
        };
        Microsoft.Win32.SystemEvents.SessionEnding += (_, _) =>
        {
            try { _host?.StopHook(); } catch { }
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        // Single instance lock before touching hooks or config.
        bool createdNew;
        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out createdNew);
        if (!createdNew)
        {
            // Signal the existing instance to show its Settings window, then exit cleanly without touching hooks.
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(ShowSettingsEventName);
                existingEvent.Set();
            }
            catch { }
            Shutdown();
            return;
        }

        Logger.Configure(AppPaths.LogDirectory, "arrowdeck");
        Logger.Info("ArrowDeck starting...");

        try
        {
            _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
            _singleInstanceCts = new CancellationTokenSource();
            var token = _singleInstanceCts.Token;
            var handle = _showSettingsEvent;
            Task.Run(() =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        var signaled = WaitHandle.WaitAny(new[] { handle }) == 0;
                        if (signaled && !token.IsCancellationRequested)
                        {
                            Dispatcher.BeginInvoke(() => OpenSettings());
                        }
                    }
                }
                catch { }
            }, token);
        }
        catch (Exception ex)
        {
            Logger.Warning($"Failed to create ShowSettings signal handle: {ex.Message}");
        }

        TrySetWorkingDirectoryToExecutableDirectory();

        try { Wpf.Ui.Appearance.ApplicationThemeManager.Apply(Wpf.Ui.Appearance.ApplicationTheme.Dark); } catch { }

        // ArrowDeck uses only its own %APPDATA%\ArrowDeck repository (never %APPDATA%\Glyph).
        Repository = new ApplicationRepository();
        var settings = Repository.GetSettings();
        Localizer.Instance.SetLanguage(settings.Language);

        _tray = new TrayIconService
        {
            OpenGuiAction = () => OpenSettings(),
            AboutAction = () => OpenSettings(4),
            ToggleHudAction = ToggleHudVisibility,
            ToggleListeningAction = ToggleListeningFromTray,
            TogglePauseAction = TogglePauseFromTray,
            ToggleStartupAction = SetStartupFromTray
        };
        _tray.Start();

        ArrowDeck.UI.Common.ArrowDeckArrowSource.Initialize(AppPaths.CustomArrowsDirectory);

        _hudWindow = new ArrowDeck.UI.Hud.StratagemHudWindow();
        _hudWindow.ApplySettings(settings);
        _hudWindow.RefreshApplications(Repository.GetApplications());
        HudWindowForDiagnostics = _hudWindow;

        _host = new ArrowDeckHost(Repository);
        _host.ListeningStateChanged += (_, _) => UpdateTrayState();
        _host.StateChanged += (_, _) => UpdateTrayState();
        _host.EffectsReceived += (_, e) =>
        {
            _hudWindow?.HandleInputEffects(e.Effects, e.CurrentBuffer, e.State, e.Candidates);
        };
        _host.ApplicationLaunchRequested += (_, entry) => LaunchApplicationEntry(entry);
        _host.Start();

        Repository.Changed += (_, _) =>
        {
            void ApplyChangeOnUi()
            {
                if (_exiting) return;
                var s = Repository.GetSettings();
                _hudWindow?.RefreshApplications(Repository.GetApplications());
                ApplyRuntimeSettings(s);
            }

            if (Dispatcher.CheckAccess()) ApplyChangeOnUi();
            else Dispatcher.BeginInvoke(ApplyChangeOnUi);
        };

        UpdateTrayState();
        ApplyRuntimeSettings(settings);

        var hookErrorForBalloon = _host.HookErrorMessage ?? _host.MouseHookErrorMessage;
        if (!string.IsNullOrEmpty(hookErrorForBalloon))
        {
            var msg = hookErrorForBalloon;
            Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(800);
                _tray?.ShowBalloonTip(Localizer.Instance.Get("TrayHookFailedTitle"), msg, System.Windows.Forms.ToolTipIcon.Error);
            });
        }

        if (DiagnosticBridge.IsEnabled)
        {
            _diagnostics = new DiagnosticBridge(() => this);
            _diagnostics.Start();
        }

        var showInitial = !settings.HasShownInitialGui || e.Args.Contains("--open-settings", StringComparer.OrdinalIgnoreCase);
        if (showInitial)
        {
            try
            {
                settings.HasShownInitialGui = true;
                Repository.SaveSettings(settings);
            }
            catch (Exception ex)
            {
                Logger.Warning($"Could not persist HasShownInitialGui: {ex.Message}");
            }
            OpenSettings();
        }
    }

    private const string ShowSettingsEventName = @"Local\ArrowDeck.ShowSettings.8E3B2F1A-4C6D-4F2E";

    public void ApplyRuntimeSettings(ArrowDeckSettings settings)
    {
        Localizer.Instance.SetLanguage(settings.Language);
        ArrowDeck.UI.Common.ArrowDeckArrowSource.Initialize(AppPaths.CustomArrowsDirectory);
        _host?.ApplySettings(settings);
        _hudWindow?.ApplySettings(settings);
        _hudWindow?.RefreshApplications(Repository.GetApplications());
        _hudWindow?.SetPaused(_host?.IsPaused ?? false);
        UpdateTrayState();
    }

    private void UpdateTrayState()
    {
        if (_tray is null || Repository is null) return;
        var s = Repository.GetSettings();
        _tray.UpdateState(s.HudVisible, _host?.IsListening ?? false, s.StartWithWindows || StartupManager.IsEnabled(), _host?.IsPaused ?? false);
    }

    private void ToggleHudVisibility()
    {
        if (IsPaused) return;
        var s = Repository.GetSettings();
        s.HudVisible = !s.HudVisible;
        Repository.SaveSettings(s);
    }

    private void ToggleListeningFromTray()
    {
        if (_host is null || _host.IsPaused) return;
        _host.SetListening(!_host.IsListening);
    }

    public bool IsPaused => _host?.IsPaused ?? false;
    public string? TrayTooltipForDiagnostics => _tray?.NotifyIconTextForDiagnostics;

    private void TogglePauseFromTray() => SetPaused(!IsPaused);

    /// <summary>
    /// Pauses/resumes ArrowDeck for the current session (e.g. before launching a game whose keybind
    /// conflicts with the activation mouse side button). Does not exit the process and does not
    /// modify config.json: a fresh launch of ArrowDeck always starts unpaused.
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => SetPaused(paused));
            return;
        }
        if (_host is null || _exiting) return;

        if (paused)
        {
            // Suppress HUD visibility first so session-end effects cannot briefly re-show an AlwaysVisible HUD.
            _hudWindow?.SetPaused(true);
            _host.SetPaused(true);
        }
        else
        {
            _host.SetPaused(false);
            _hudWindow?.SetPaused(false);
        }

        UpdateTrayState();

        if (paused)
        {
            _tray?.ShowBalloonTip(
                Localizer.Instance.Get("TrayPausedBalloonTitle"),
                Localizer.Instance.Get("TrayPausedBalloonText"),
                System.Windows.Forms.ToolTipIcon.Info);
        }
        else
        {
            var hookError = _host.HookErrorMessage ?? _host.MouseHookErrorMessage;
            if (!string.IsNullOrEmpty(hookError))
            {
                _tray?.ShowBalloonTip(Localizer.Instance.Get("TrayHookFailedTitle"), hookError, System.Windows.Forms.ToolTipIcon.Error);
            }
        }
    }

    private void SetStartupFromTray(bool enabled)
    {
        StartupManager.SetEnabled(enabled);
        var s = Repository.GetSettings();
        s.StartWithWindows = enabled;
        Repository.SaveSettings(s);
        UpdateTrayState();
    }

    public void ShowTrayMenuForDiagnostics()
    {
        _tray?.ShowMenuForDiagnostics();
    }

    public TrayMenuWindow? TrayMenuWindowForDiagnostics => _tray?.MenuWindowForDiagnostics;

    private void LaunchApplicationEntry(ApplicationEntry entry)
    {
        // Always launch on a background thread; never run Process.Start on Hook or UI callback path.
        _ = Task.Run(() =>
        {
            var result = ArrowDeck.Applications.ApplicationLauncher.Launch(entry);
            if (!result.Success)
            {
                Logger.Error($"Failed to launch '{entry.Name}' (error={result.ErrorCode}, detail={result.Detail})");
                Dispatcher.BeginInvoke(() =>
                {
                    var detail = result.ErrorCode switch
                    {
                        ArrowDeck.Applications.LaunchErrorCode.PathEmpty => Localizer.Instance.Get("ErrTargetPathRequired"),
                        ArrowDeck.Applications.LaunchErrorCode.TargetNotFound => Localizer.Instance.Format("ErrTargetPathNotFound", result.Detail ?? string.Empty),
                        _ => result.Detail ?? entry.Name
                    };
                    _hudWindow?.ShowLaunchFailure(entry.Name, detail);
                });
            }
        });
    }

    public void OpenSettings(int tabIndex = 0)
    {
        Dispatcher.Invoke(() =>
        {
            var window = System.Windows.Application.Current.Windows.OfType<UI.SettingsWindow>().FirstOrDefault() ?? new UI.SettingsWindow();
            if (!window.IsVisible) window.Show();
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            if (tabIndex >= 0) window.SelectTab(tabIndex);
            window.Activate();
            window.Topmost = true;
            window.Topmost = false;
            window.Focus();
        });
    }

    private static void TrySetWorkingDirectoryToExecutableDirectory()
    {
        try
        {
            var processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath) || !File.Exists(processPath)) return;
            var dir = Path.GetDirectoryName(processPath);
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir)) Directory.SetCurrentDirectory(dir);
        }
        catch
        {
            // Best-effort only.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        Logger.Info("ArrowDeck exiting; releasing keyboard hook and tray icon");
        try { _diagnostics?.Dispose(); } catch { }
        try
        {
            _singleInstanceCts?.Cancel();
            _showSettingsEvent?.Set();
            _showSettingsEvent?.Dispose();
            _showSettingsEvent = null;
        }
        catch { }

        try { _hudWindow?.Close(); } catch { }

        try
        {
            _tray?.Dispose();
            _host?.Dispose();
        }
        catch { }

        try
        {
            if (_singleInstanceMutex is not null)
            {
                _singleInstanceMutex.ReleaseMutex();
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
        }
        catch { }

        Logger.Shutdown();
        base.OnExit(e);
    }
}
