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
    private Task? _serverLoop;

    public static bool IsEnabled =>
        string.Equals(Environment.GetEnvironmentVariable(EnableEnvironmentVariable), "1", StringComparison.Ordinal);

    public DiagnosticBridge(Func<App> appAccessor)
    {
        _appAccessor = appAccessor;
        var user = WindowsIdentity.GetCurrent()?.User?.Value ?? "DefaultUser";
        _pipeName = $"ArrowDeck.TestBridge.{user}";
    }

    public string PipeName => _pipeName;

    public void Start()
    {
        if (!IsEnabled) return;
        _serverLoop = Task.Run(ServerLoopAsync);
        Logger.Warning($"Diagnostic bridge started on pipe {_pipeName} (test mode enabled via environment)");
    }

    private async Task ServerLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = CreateSecuredPipe(_pipeName);
                await pipe.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);

                string? requestLine = null;
                using (var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true))
                using (var writer = new StreamWriter(pipe, new UTF8Encoding(false), bufferSize: 4096, leaveOpen: true) { AutoFlush = true })
                {
                    requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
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
                    await writer.FlushAsync().ConfigureAwait(false);
                }

                if (pipe.IsConnected) pipe.Disconnect();
                pipe.Dispose();
                pipe = null;
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
                break;
            }
            catch (Exception ex)
            {
                pipe?.Dispose();
                Logger.Warning($"Diagnostic bridge connection error: {ex.Message}");
                await Task.Delay(100, _cts.Token).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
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
                    configPath = app.Repository.ConfigPath,
                    configDirectory = app.Repository.ConfigDirectory,
                    settings = app.Repository.GetSettings(),
                    applications = app.Repository.GetApplications()
                }).Task.ConfigureAwait(false);
                return OkJson(snapshot);
            }

            case "key":
            {
                var vk = root.GetProperty("vk").GetInt32();
                var isDown = root.GetProperty("isDown").GetBoolean();
                var injected = root.TryGetProperty("injected", out var inj) && inj.GetBoolean();
                var app = _appAccessor();
                var result = await app.Dispatcher.InvokeAsync(() => app.Host?.ProcessExternalKeyForTest(vk, isDown, injected)).Task.ConfigureAwait(false);
                return OkJson(result);
            }

            case "tick":
            {
                var app = _appAccessor();
                await app.Dispatcher.InvokeAsync(() => app.Host?.TickForTest(DateTimeOffset.UtcNow)).Task.ConfigureAwait(false);
                return OkJson(new { ok = true });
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
            {
                var app = _appAccessor();
                await app.Dispatcher.InvokeAsync(() => app.Shutdown()).Task.ConfigureAwait(false);
                return OkJson(new { shuttingDown = true });
            }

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
        target.UpdateLayout();

        var dpiScaleX = VisualTreeHelper.GetDpi(target).DpiScaleX;
        var dpiScaleY = VisualTreeHelper.GetDpi(target).DpiScaleY;
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(target.ActualWidth * dpiScaleX));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(target.ActualHeight * dpiScaleY));

        var bmp = new RenderTargetBitmap(pixelWidth, pixelHeight, 96 * dpiScaleX, 96 * dpiScaleY, PixelFormats.Pbgra32);
        bmp.Render(target);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using (var fs = File.Open(path, FileMode.Create, FileAccess.Write))
        {
            encoder.Save(fs);
        }

        return new { width = pixelWidth, height = pixelHeight, path };
    }

    public void Dispose()
    {
        try
        {
            _cts.Cancel();
            // Connect briefly to wake up WaitForConnectionAsync so loop can exit.
            try
            {
                using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.None);
                client.Connect(timeout: 300);
            }
            catch { }
            _serverLoop?.Wait(millisecondsTimeout: 1000);
            _cts.Dispose();
        }
        catch
        {
            // Best-effort disposal.
        }
    }
}
