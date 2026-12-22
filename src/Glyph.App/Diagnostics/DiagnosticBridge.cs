using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Localization;
using Glyph.App;
using Glyph.Core.Logging;

namespace ArrowDeck.Diagnostics;

/// <summary>
/// Development/test-only named pipe bridge. Disabled unless ARROWDECK_TEST_BRIDGE=1 is set at process start.
/// Accepts only a fixed whitelist of diagnostic commands; never exposed over network and restricted to current user SID.
/// Used to verify state machine, suppression decisions and real window pixels without CUA consent prompts.
/// </summary>
public sealed class DiagnosticBridge : IDisposable
{
    public const string EnableEnvironmentVariable = "ARROWDECK_TEST_BRIDGE";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly Func<App> _appAccessor;
    private readonly CancellationTokenSource _cts = new();
    private readonly string _pipeName;

    public static bool IsEnabled =>
        string.Equals(Environment.GetEnvironmentVariable(EnableEnvironmentVariable), "1", StringComparison.Ordinal);

    public DiagnosticBridge(Func<App> appAccessor)
    {
        _appAccessor = appAccessor;
        var user = WindowsIdentity.GetCurrent()?.User?.Value ?? "DefaultUser";
        _pipeName = $"ArrowDeck.TestBridge.{user}";
    }

    public string PipeName => _pipeName;

    private readonly List<Task> _workerTasks = new();

    public void Start()
    {
        if (!IsEnabled) return;
        // Independent workers each own a dedicated pipe handle: create -> listen -> serve one request -> close (never Disconnect).
        for (int i = 0; i < 4; i++)
        {
            var idx = i;
            _workerTasks.Add(Task.Run(() => WorkerLoopAsync(idx)));
        }
        Logger.Warning($"Diagnostic bridge started on pipe {_pipeName} (test mode enabled via environment)");
    }

    private readonly object _pipeSync = new();
    private readonly List<NamedPipeServerStream> _activePipes = new();

    private static bool IsShutdownRequest(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;
        try
        {
            using var d = JsonDocument.Parse(line);
            return d.RootElement.TryGetProperty("cmd", out var c) &&
                   string.Equals(c.GetString(), "shutdown", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private async Task WorkerLoopAsync(int workerIndex)
    {
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = CreateSecuredPipe(_pipeName);
                lock (_pipeSync) _activePipes.Add(pipe);

                await pipe.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);

                string? requestLine = null;
                bool shutdownAfterReply = false;

                using (var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true))
                using (var writer = new StreamWriter(pipe, new UTF8Encoding(false), bufferSize: 4096, leaveOpen: true) { AutoFlush = false })
                {
                    requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
                    shutdownAfterReply = IsShutdownRequest(requestLine);
                    string responseJson;
                    try
                    {
                        responseJson = string.IsNullOrWhiteSpace(requestLine)
                            ? ErrorJson("Empty request")
                            : await HandleRequestAsync(requestLine!).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        responseJson = ErrorJson(ex.Message);
                    }

                    await writer.WriteLineAsync(responseJson).ConfigureAwait(false);
                    writer.Flush(); // FlushFileBuffers: waits until client has read the bytes
                }

                // Close handle directly WITHOUT calling Disconnect(): a closed handle never re-enters LISTENING,
                // eliminating the race where a rapid next client connects to a dying handle.
                lock (_pipeSync) _activePipes.Remove(pipe);
                pipe.Dispose();
                pipe = null;

                if (shutdownAfterReply)
                {
                    var app = _appAccessor();
                    await app.Dispatcher.InvokeAsync(() => app.Shutdown()).Task.ConfigureAwait(false);
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                CloseWorkerPipe(ref pipe);
                break;
            }
            catch (Exception ex)
            {
                CloseWorkerPipe(ref pipe);
                Logger.Warning($"Diagnostic bridge worker {workerIndex} error: {ex.Message}");
                try { await Task.Delay(50).ConfigureAwait(false); } catch { }
            }
        }
    }

    private void CloseWorkerPipe(ref NamedPipeServerStream? pipe)
    {
        if (pipe is null) return;
        try { lock (_pipeSync) _activePipes.Remove(pipe); } catch { }
        try { pipe.Dispose(); } catch { }
        pipe = null;
    }

    private static NamedPipeServerStream CreateSecuredPipe(string pipeName)
    {
        // Default named-pipe security descriptor grants full control to the creator user and LocalSystem only.
        return new NamedPipeServerStream(
            pipeName,
            PipeDirection.InOut,
            maxNumberOfServerInstances: 4,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: 8192,
            outBufferSize: 8192);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private static string ErrorJson(string message) =>
        JsonSerializer.Serialize(new { ok = false, error = message }, JsonOptions);

    private static string OkJson(object payload) =>
        JsonSerializer.Serialize(new { ok = true, data = payload }, JsonOptions);

    private async Task<string> HandleRequestAsync(string line)
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;
        var cmd = root.TryGetProperty("cmd", out var c) ? c.GetString() : string.Empty;

        return await HandleRequestInnerAsync(cmd, root).WaitAsync(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
    }

    private async Task<string> HandleRequestInnerAsync(string? cmd, JsonElement root)
    {
        switch (cmd)
        {
            case "ping":
            {
                var app = _appAccessor();
                var snapshot = await app.Dispatcher.InvokeAsync(() => new
                {
                    version = typeof(App).Assembly.GetName().Version?.ToString(),
                    informationalVersion = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                    pid = Environment.ProcessId,
                    language = Localizer.Instance.CurrentLanguage,
                    hookRunning = app.Host?.IsHookRunning ?? false,
                    hookError = app.Host?.HookErrorMessage,
                    listening = app.Host?.IsListening ?? false,
                    inputState = app.Host?.CurrentStateName ?? "Idle",
                    buffer = (app.Host?.CurrentBuffer ?? Array.Empty<ArrowDeck.Core.Direction>()).Select(DirectionKeyMap.ToStorageName).ToArray(),
                    lastSuppress = app.Host?.LastDecisionSuppress ?? false,
                    lastEffects = app.Host?.LastEffectNames ?? Array.Empty<string>(),
                    configPath = app.Repository.ConfigPath,
                    configDirectory = app.Repository.ConfigDirectory,
                    settings = app.Repository.GetSettings(),
                    applications = app.Repository.GetApplications(),
                    hudWindowInitialized = app.HudWindowForDiagnostics is not null,
                    hudWindowVisible = app.HudWindowForDiagnostics?.IsVisible ?? false,
                    hudLeft = app.HudWindowForDiagnostics?.Left ?? 0,
                    hudTop = app.HudWindowForDiagnostics?.Top ?? 0,
                    hudWidth = app.HudWindowForDiagnostics?.ActualWidth ?? 0,
                    hudHeight = app.HudWindowForDiagnostics?.ActualHeight ?? 0,
                    hudStatusText = app.HudWindowForDiagnostics is ArrowDeck.UI.Hud.StratagemHudWindow sw ? sw.StatusTextForDiagnostics : null,
                    hudStatusKind = app.HudWindowForDiagnostics is ArrowDeck.UI.Hud.StratagemHudWindow sw2 ? sw2.StatusKindForDiagnostics.ToString() : null,
                    hudUsingLocalArrows = app.HudWindowForDiagnostics is ArrowDeck.UI.Hud.StratagemHudWindow sw3 && sw3.IsUsingLocalArrows,
                    hudExStyle = app.HudWindowForDiagnostics is ArrowDeck.UI.Hud.StratagemHudWindow sw4 ? sw4.ExStyleForDiagnostics : 0L,
                    hudRowCount = app.HudWindowForDiagnostics is ArrowDeck.UI.Hud.StratagemHudWindow sw5 ? sw5.RowCountForDiagnostics : 0,
                    foregroundWindowHandle = GetForegroundWindow().ToInt64(),
                    arrowDeckProcessId = Environment.ProcessId
                }).Task.ConfigureAwait(false);
                return OkJson(snapshot);
            }

            case "key":
            {
                var vk = root.GetProperty("vk").GetInt32();
                var isDown = root.GetProperty("isDown").GetBoolean();
                var injected = root.TryGetProperty("injected", out var inj) && inj.GetBoolean();
                var app = _appAccessor();
                var result = await app.Dispatcher.InvokeAsync(() =>
                {
                    var d = app.Host?.ProcessExternalKeyForTest(vk, isDown, injected);
                    return new
                    {
                        suppress = d?.Suppress ?? false,
                        state = app.Host?.CurrentStateName ?? "Idle",
                        buffer = (app.Host?.CurrentBuffer ?? Array.Empty<ArrowDeck.Core.Direction>()).Select(DirectionKeyMap.ToStorageName).ToArray(),
                        effects = app.Host?.LastEffectNames ?? Array.Empty<string>()
                    };
                }).Task.ConfigureAwait(false);
                return OkJson(result);
            }

            case "tick":
            {
                var app = _appAccessor();
                await app.Dispatcher.InvokeAsync(() =>
                {
                    app.Host?.TickForTest(DateTimeOffset.UtcNow);
                    return 0;
                }).Task.ConfigureAwait(false);
                return OkJson(new
                {
                    state = app.Host?.CurrentStateName ?? "Idle",
                    buffer = (app.Host?.CurrentBuffer ?? Array.Empty<ArrowDeck.Core.Direction>()).Select(DirectionKeyMap.ToStorageName).ToArray(),
                    effects = app.Host?.LastEffectNames ?? Array.Empty<string>()
                });
            }

            case "saveSettings":
            {
                var app = _appAccessor();
                var settingsEl = root.GetProperty("settings");
                var settings = JsonSerializer.Deserialize<ArrowDeckSettings>(settingsEl.GetRawText(), ApplicationRepository.SerializerOptions);
                if (settings is null) return ErrorJson("Invalid settings payload");
                var ok = await app.Dispatcher.InvokeAsync(() => app.Repository.SaveSettings(settings)).Task.ConfigureAwait(false);
                return ok ? OkJson(new { saved = true }) : ErrorJson("Repository rejected settings");
            }

            case "openSettings":
            {
                var tab = root.TryGetProperty("tab", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt32() : 0;
                var app = _appAccessor();
                await app.Dispatcher.InvokeAsync(() => app.OpenSettings(tab)).Task.ConfigureAwait(false);
                return OkJson(new { opened = true });
            }

            case "captureWindow":
            {
                var which = root.TryGetProperty("window", out var w) ? w.GetString() : "settings";
                var path = root.GetProperty("path").GetString() ?? string.Empty;
                var stateMode = root.TryGetProperty("mode", out var m) ? m.GetString() : null;
                var app = _appAccessor();
                var sizeInfo = await app.Dispatcher.InvokeAsync(() => CaptureWindowOnUiThread(app, which ?? "settings", path, stateMode)).Task.ConfigureAwait(false);
                return OkJson(sizeInfo);
            }

            case "shutdown":
                // Executed AFTER the response is written and pipe disconnected in ServerLoopAsync.
                return OkJson(new { shuttingDown = true });

            default:
                return ErrorJson($"Unknown diagnostic command: {cmd}");
        }
    }

    private static object CaptureWindowOnUiThread(App app, string which, string path, string? mode)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Capture path must be a .png file path");
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        Window? target = null;
        if (string.Equals(which, "hud", StringComparison.OrdinalIgnoreCase))
        {
            target = app.HudWindowForDiagnostics;
            if (target is null) throw new InvalidOperationException("HUD window not initialized yet");
            if (target is ArrowDeck.UI.Hud.StratagemHudWindow huds)
            {
                huds.RefreshVisibility();
            }
        }
        else
        {
            target = app.Windows.OfType<Glyph.App.UI.SettingsWindow>().FirstOrDefault();
            if (target is null)
            {
                target = new Glyph.App.UI.SettingsWindow();
            }
        }

        if (target is Glyph.App.UI.SettingsWindow sw && mode is not null)
        {
            if (int.TryParse(mode, out var tabIdx)) sw.SelectTab(tabIdx);
        }

        if (!target.IsVisible) target.Show();
        if (target is ArrowDeck.UI.Hud.StratagemHudWindow hudw) hudw.PositionHud();
        target.UpdateLayout();

        var dpiScaleX = VisualTreeHelper.GetDpi(target).DpiScaleX;
        var dpiScaleY = VisualTreeHelper.GetDpi(target).DpiScaleY;
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(target.ActualWidth * dpiScaleX));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(target.ActualHeight * dpiScaleY));

        var rawBmp = new RenderTargetBitmap(pixelWidth, pixelHeight, 96 * dpiScaleX, 96 * dpiScaleY, PixelFormats.Pbgra32);
        rawBmp.Render(target);

        // Composite over an opaque dark backing color for documentation PNG previews (the HUD itself
        // renders with translucent panel over the user's real desktop).
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1D, 0x24, 0x2D)), null, new Rect(0, 0, target.ActualWidth, target.ActualHeight));
            dc.DrawImage(rawBmp, new Rect(0, 0, target.ActualWidth, target.ActualHeight));
        }
        var finalBmp = new RenderTargetBitmap(pixelWidth, pixelHeight, 96 * dpiScaleX, 96 * dpiScaleY, PixelFormats.Pbgra32);
        finalBmp.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(finalBmp));
        using (var fs = File.Open(path, FileMode.Create, FileAccess.Write))
        {
            encoder.Save(fs);
        }

        return new { width = pixelWidth, height = pixelHeight, path };
    }

    public void Dispose()
    {
        try { _cts.Cancel(); } catch { }
        try
        {
            lock (_pipeSync)
            {
                foreach (var p in _activePipes.ToArray())
                {
                    try { p.Dispose(); } catch { }
                }
                _activePipes.Clear();
            }
        }
        catch { }
        // Never block UI thread waiting on worker tasks during app shutdown.
    }
}
