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

    private static List<ArrowDeck.Core.Direction> ParseDirectionList(JsonElement root)
    {
        var list = new List<ArrowDeck.Core.Direction>();
        if (!root.TryGetProperty("sequence", out var seq) || seq.ValueKind != JsonValueKind.Array) return list;
        foreach (var item in seq.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && ArrowDeck.Core.DirectionKeyMap.TryFromStorageName(item.GetString(), out var d))
                list.Add(d);
            else if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var iv) && Enum.IsDefined(typeof(ArrowDeck.Core.Direction), iv))
                list.Add((ArrowDeck.Core.Direction)iv);
        }
        return list;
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
                    mouseHookRunning = app.Host?.IsMouseHookRunning ?? false,
                    mouseHookError = app.Host?.MouseHookErrorMessage,
                    paused = app.Host?.IsPaused ?? false,
                    trayTooltip = app.TrayTooltipForDiagnostics,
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

            case "startRecording":
            {
                var app = _appAccessor();
                var info = await app.Dispatcher.InvokeAsync(() =>
                {
                    app.OpenSettings(1);
                    var win = app.Windows.OfType<Glyph.App.UI.SettingsWindow>().First();
                    win.StartActivationKeyRecordingForTest();
                    return new { recording = win.IsRecordingActivationKey, keyText = win.ActivationKeyTextForTesting };
                }).Task.ConfigureAwait(false);
                return OkJson(info);
            }

            case "setPaused":
            {
                var paused = root.GetProperty("paused").GetBoolean();
                var app = _appAccessor();
                await app.Dispatcher.InvokeAsync(() => app.SetPaused(paused)).Task.ConfigureAwait(false);
                await Task.Delay(150).ConfigureAwait(false);
                var info = await app.Dispatcher.InvokeAsync(() => BuildPauseSnapshot(app)).Task.ConfigureAwait(false);
                return OkJson(info);
            }

            case "togglePauseFromTrayMenu":
            {
                var app = _appAccessor();
                await app.Dispatcher.InvokeAsync(() =>
                {
                    app.ShowTrayMenuForDiagnostics();
                    app.TrayMenuWindowForDiagnostics?.PerformPauseToggle();
                    return 0;
                }).Task.ConfigureAwait(false);
                await Task.Delay(200).ConfigureAwait(false);
                var info = await app.Dispatcher.InvokeAsync(() => BuildPauseSnapshot(app)).Task.ConfigureAwait(false);
                return OkJson(info);
            }

            case "recordMouseButton":
            {
                var app = _appAccessor();
                var btnName = root.GetProperty("button").GetString() ?? string.Empty;
                if (!Enum.TryParse<System.Windows.Input.MouseButton>(btnName, ignoreCase: true, out var mb))
                    return ErrorJson($"Unknown mouse button '{btnName}'");
                var info = await app.Dispatcher.InvokeAsync(() =>
                {
                    var win = app.Windows.OfType<Glyph.App.UI.SettingsWindow>().FirstOrDefault();
                    if (win is null) return new { accepted = false, recording = false, keyText = "", friendly = "", error = "Settings window not open" };
                    var accepted = win.TryRecordMouseButton(mb);
                    return new { accepted, recording = win.IsRecordingActivationKey, keyText = win.ActivationKeyTextForTesting, friendly = win.ActivationKeyFriendlyText, error = "" };
                }).Task.ConfigureAwait(false);
                return OkJson(info);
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

            case "addFromFile":
            {
                var app = _appAccessor();
                var path = root.GetProperty("path").GetString() ?? string.Empty;
                var autoAssign = !root.TryGetProperty("autoAssignSequence", out var aaF) || aaF.GetBoolean();
                var res = await app.Dispatcher.InvokeAsync<object>(() =>
                {
                    var repo = app.Repository;
                    if (!ArrowDeck.Applications.ApplicationDiscovery.InspectTarget(path, out var draft, out var err, repo.IconsDirectory))
                    {
                        return new { Success = false, errorCode = "InspectFailed", details = new[] { err ?? path }, id = Guid.Empty };
                    }
                    var entry = new ApplicationEntry
                    {
                        Name = draft.Name, TargetPath = draft.TargetPath, Arguments = draft.Arguments,
                        WorkingDirectory = draft.WorkingDirectory, IconPath = draft.IconPath, Enabled = true
                    };
                    var r = repo.AddApplication(entry, out var id, autoAssignSequence: autoAssign);
                    return new { r.Success, errorCode = r.ErrorCode.ToString(), details = r.Details, id };
                }).Task.ConfigureAwait(false);
                await Task.Delay(300).ConfigureAwait(false);
                return OkJson(res);
            }

            case "addApplication":
            {
                var app = _appAccessor();
                var seq = ParseDirectionList(root);
                var entry = new ApplicationEntry
                {
                    Name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                    TargetPath = root.TryGetProperty("targetPath", out var t) ? t.GetString() ?? "" : "",
                    Arguments = root.TryGetProperty("arguments", out var a) ? a.GetString() : null,
                    WorkingDirectory = root.TryGetProperty("workingDirectory", out var wd) ? wd.GetString() : null,
                    Enabled = !root.TryGetProperty("enabled", out var en) || en.GetBoolean(),
                    Sequence = seq
                };
                var autoAssign = !root.TryGetProperty("autoAssignSequence", out var aa) || aa.GetBoolean();
                var res = await app.Dispatcher.InvokeAsync(() =>
                {
                    var r = app.Repository.AddApplication(entry, out var id, autoAssignSequence: autoAssign);
                    return new { r.Success, errorCode = r.ErrorCode.ToString(), details = r.Details, id = entry.Id };
                }).Task.ConfigureAwait(false);
                await Task.Delay(250).ConfigureAwait(false); // allow async icon load & HUD refresh dispatch
                return OkJson(res);
            }

            case "updateApplication":
            {
                var app = _appAccessor();
                var id = Guid.Parse(root.GetProperty("id").GetString()!);
                var entry = app.Repository.GetApplication(id);
                if (entry is null) return ErrorJson("Entry not found");
                if (root.TryGetProperty("name", out var nm)) entry.Name = nm.GetString() ?? entry.Name;
                if (root.TryGetProperty("targetPath", out var tp)) entry.TargetPath = tp.GetString() ?? entry.TargetPath;
                if (root.TryGetProperty("arguments", out var ar)) entry.Arguments = ar.GetString();
                if (root.TryGetProperty("workingDirectory", out var wdd)) entry.WorkingDirectory = wdd.GetString();
                if (root.TryGetProperty("enabled", out var enb)) entry.Enabled = enb.GetBoolean();
                if (root.TryGetProperty("sequence", out _)) entry.Sequence = ParseDirectionList(root);
                var res = await app.Dispatcher.InvokeAsync(() => app.Repository.UpdateApplication(entry)).Task.ConfigureAwait(false);
                return OkJson(new { res.Success, errorCode = res.ErrorCode.ToString(), details = res.Details });
            }

            case "removeApplication":
            {
                var app = _appAccessor();
                var id = Guid.Parse(root.GetProperty("id").GetString()!);
                var res = await app.Dispatcher.InvokeAsync(() => app.Repository.RemoveApplication(id)).Task.ConfigureAwait(false);
                await Task.Delay(200).ConfigureAwait(false);
                return OkJson(new { res.Success });
            }

            case "setEnabled":
            {
                var app = _appAccessor();
                var id = Guid.Parse(root.GetProperty("id").GetString()!);
                var enabled = root.GetProperty("enabled").GetBoolean();
                var res = await app.Dispatcher.InvokeAsync(() => app.Repository.SetEnabled(id, enabled)).Task.ConfigureAwait(false);
                await Task.Delay(200).ConfigureAwait(false);
                return OkJson(new { res.Success, errorCode = res.ErrorCode.ToString(), details = res.Details });
            }

            case "openEditDialog":
            {
                var app = _appAccessor();
                Guid? id = root.TryGetProperty("id", out var idProp) && Guid.TryParse(idProp.GetString(), out var gid) ? gid : null;
                var path = root.TryGetProperty("targetPath", out var tpProp) ? tpProp.GetString() : null;
                await app.Dispatcher.InvokeAsync(() =>
                {
                    app.OpenSettings(0);
                    if (path is not null)
                    {
                        // Open non-modal add-from-path draft via discovery for screenshot purposes
                        var repo = app.Repository;
                        if (ArrowDeck.Applications.ApplicationDiscovery.InspectTarget(path, out var draft, out _, repo.IconsDirectory))
                        {
                            var entryDraft = new ApplicationEntry
                            {
                                Id = Guid.NewGuid(), Name = draft.Name, TargetPath = draft.TargetPath,
                                Arguments = draft.Arguments, WorkingDirectory = draft.WorkingDirectory,
                                IconPath = draft.IconPath, Enabled = true
                            };
                            if (SequenceGenerator.TryGenerate(repo.GetApplications(), null, out var seq) && seq is not null) entryDraft.Sequence = seq;
                            var dlgNew = new ArrowDeck.UI.ApplicationEditDialog(repo, null, entryDraft) { Owner = app.Windows.OfType<Glyph.App.UI.SettingsWindow>().FirstOrDefault() };
                            dlgNew.Tag = "DiagEditDialog";
                            dlgNew.Show();
                        }
                    }
                    else
                    {
                        var entry = id.HasValue ? app.Repository.GetApplication(id.Value) : app.Repository.GetApplications().FirstOrDefault();
                        if (entry is not null)
                        {
                            var dlg = new ArrowDeck.UI.ApplicationEditDialog(app.Repository, entry) { Owner = app.Windows.OfType<Glyph.App.UI.SettingsWindow>().FirstOrDefault() };
                            dlg.Tag = "DiagEditDialog";
                            dlg.Show();
                        }
                    }
                    return 0;
                }).Task.ConfigureAwait(false);
                await Task.Delay(300).ConfigureAwait(false);
                return OkJson(new { opened = true });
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

    private static object BuildPauseSnapshot(App app) => new
    {
        paused = app.Host?.IsPaused ?? false,
        hookRunning = app.Host?.IsHookRunning ?? false,
        mouseHookRunning = app.Host?.IsMouseHookRunning ?? false,
        listening = app.Host?.IsListening ?? false,
        inputState = app.Host?.CurrentStateName ?? "Idle",
        hudWindowVisible = app.HudWindowForDiagnostics?.IsVisible ?? false,
        trayTooltip = app.TrayTooltipForDiagnostics
    };

    private static object CaptureWindowOnUiThread(App app, string which, string path, string? mode)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Capture path must be a .png file path");
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        Window? target = null;
        if (string.Equals(which, "trayMenu", StringComparison.OrdinalIgnoreCase))
        {
            app.ShowTrayMenuForDiagnostics();
            target = app.TrayMenuWindowForDiagnostics;
            if (target is null) throw new InvalidOperationException("Tray menu not available");
        }
        else if (string.Equals(which, "editDialog", StringComparison.OrdinalIgnoreCase))
        {
            target = app.Windows.OfType<Window>().FirstOrDefault(w => Equals(w.Tag, "DiagEditDialog")) as Window;
            if (target is null) throw new InvalidOperationException("Edit dialog not open");
        }
        else if (string.Equals(which, "hud", StringComparison.OrdinalIgnoreCase))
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

        if (string.Equals(which, "trayMenu", StringComparison.OrdinalIgnoreCase))
        {
            target.Hide(); // don't leave tray popup open on user's screen after capturing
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
