using System.Windows.Threading;
using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Input;
using ArrowDeck.Localization;
using Glyph.Core.Logging;
using Glyph.Win32.Hooks;

namespace Glyph.App;

public sealed class InputEffectsEventArgs : EventArgs
{
    public required IReadOnlyList<InputEffect> Effects { get; init; }
    public required IReadOnlyList<Direction> CurrentBuffer { get; init; }
    public required InputSessionState State { get; init; }
    public required IReadOnlyList<ApplicationEntry> Candidates { get; init; }
}

/// <summary>
/// ArrowDeck runtime host. Connects KeyboardHook -> KeyboardHookAdapter -> DirectionInputController.
/// Hook callbacks do pure in-memory state transitions and post UI/effect handling to the WPF Dispatcher.
/// </summary>
public sealed class ArrowDeckHost : IDisposable
{
    private readonly KeyboardHook _keyboardHook;
    private MouseHook? _mouseHook;
    private readonly ApplicationRepository _repository;
    private readonly DirectionInputController _controller;
    private readonly KeyboardHookAdapter _adapter;
    private readonly Dispatcher _uiDispatcher;
    private DispatcherTimer? _tickTimer;
    private bool _disposed;
    private bool _lastKnownListening;
    private bool _isPaused;

    public bool IsListening => _controller.State == InputSessionState.Listening;
    public bool IsPaused => _isPaused;
    public bool IsHookRunning => _keyboardHook.IsRunning;
    public string? HookErrorMessage { get; private set; }
    public bool IsMouseHookRunning => _mouseHook?.IsRunning ?? false;
    public string? MouseHookErrorMessage { get; private set; }

    public string CurrentStateName => _controller.State.ToString();
    public IReadOnlyList<Direction> CurrentBuffer => _controller.CurrentBuffer;
    public bool LastDecisionSuppress { get; private set; }
    public IReadOnlyList<string> LastEffectNames { get; private set; } = Array.Empty<string>();

    /// <summary>Raised on the UI thread after input effects are processed (HUD subscribes to this).</summary>
    public event EventHandler<InputEffectsEventArgs>? EffectsReceived;

    /// <summary>Raised on the UI thread when a sequence matched an application to launch (launcher subscribes).</summary>
    public event EventHandler<ApplicationEntry>? ApplicationLaunchRequested;

    public event EventHandler<bool>? ListeningStateChanged;
    public event EventHandler? StateChanged;

    public ArrowDeckHost(ApplicationRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _controller = new DirectionInputController();
        _controller.Configure(_repository.GetSettings());
        _controller.SetApplications(_repository.GetApplications());
        _adapter = new KeyboardHookAdapter(_controller);
        _uiDispatcher = Dispatcher.CurrentDispatcher;

        _keyboardHook = new KeyboardHook();
        _keyboardHook.KeyDown += OnHookKeyDown;
        _keyboardHook.KeyUp += OnHookKeyUp;

        _repository.Changed += (_, _) =>
        {
            _controller.SetApplications(_repository.GetApplications());
        };

        _lastKnownListening = IsListening;
    }

    public DirectionInputController Controller => _controller;

    public void Start()
    {
        if (_disposed || _isPaused)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        StartHooksCore();
        StartTimerOnUiThread();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void StartHooksCore()
    {
        try
        {
            _keyboardHook.Start();
            HookErrorMessage = null;
            Logger.Info($"ArrowDeck keyboard hook started (activation={DescribeActivation()})");
        }
        catch (Exception ex)
        {
            HookErrorMessage = ex.Message;
            Logger.Error("ArrowDeck keyboard hook failed to start", ex);
        }

        SyncMouseHook();
    }

    private string DescribeActivation()
    {
        var settings = _repository.GetSettings();
        return $"{settings.ActivationKey} (vk=0x{ActivationKeyHelper.ResolveActivationVkOrDefault(settings.ActivationKey):X2})";
    }

    private void StartTimerOnUiThread()
    {
        void CreateTimer()
        {
            if (_disposed || _tickTimer is not null) return;
            _tickTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Input, (_, _) =>
            {
                if (_isPaused || _controller.State != InputSessionState.Listening) return;
                var tick = _adapter.FeedTick(DateTimeOffset.UtcNow);
                ApplyEffectsOnUi(tick.Effects);
            }, _uiDispatcher);
            SyncTickTimer();
        }

        if (_uiDispatcher.CheckAccess()) CreateTimer();
        else _uiDispatcher.BeginInvoke((Action)CreateTimer);
    }

    /// <summary>
    /// Timeout timer only runs during Listening with a non-empty buffer. In Idle it is completely stopped,
    /// so idle state has zero periodic timer wake-ups (near-zero idle CPU usage).
    /// </summary>
    private void SyncTickTimer()
    {
        void Apply()
        {
            if (_disposed || _tickTimer is null) return;
            var shouldRun = !_isPaused && _controller.State == InputSessionState.Listening && _controller.CurrentBuffer.Count > 0;
            if (shouldRun && !_tickTimer.IsEnabled) _tickTimer.Start();
            else if (!shouldRun && _tickTimer.IsEnabled) _tickTimer.Stop();
        }

        if (_uiDispatcher.CheckAccess()) Apply();
        else _uiDispatcher.BeginInvoke((Action)Apply);
    }

    public void SetListening(bool listening)
    {
        if (_disposed || (_isPaused && listening))
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        InputProcessResult res;
        if (listening) res = _controller.EnterListening(DateTimeOffset.UtcNow);
        else res = _controller.EndSession(SessionEndReason.ExternalStop);

        ApplyEffectsOnUi(res.Effects);
        NotifyListeningTransitionIfNeeded();
        SyncTickTimer();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApplySettings(ArrowDeckSettings settings)
    {
        _controller.Configure(settings);
        if (_isPaused)
        {
            DisposeMouseHook();
        }
        else
        {
            SyncMouseHook();
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Suspends or resumes ArrowDeck global input listening without exiting the process.
    /// When paused, BOTH the keyboard and mouse hooks are fully unhooked so foreground games
    /// (e.g. Helldivers 2 using mouse XButton1/XButton2) receive every key/button untouched,
    /// and any active session is cancelled cleanly. Session-only state; not persisted to config.
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (_disposed) return;
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(() => SetPaused(paused));
            return;
        }
        if (_isPaused == paused) return;

        _isPaused = paused;
        Logger.Info(paused
            ? "ArrowDeck paused by user: releasing global keyboard/mouse hooks and resetting input tracking"
            : "ArrowDeck resumed by user: reinstalling global keyboard/mouse hooks");

        // Reset on BOTH transitions: releases that occur while unhooked never deliver KeyUp to us.
        ResetInputTrackingForPause();

        if (_isPaused)
        {
            _tickTimer?.Stop();
            StopHook();
            DisposeMouseHook();
        }
        else
        {
            StartHooksCore();
            StartTimerOnUiThread();
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ResetInputTrackingForPause()
    {
        var reset = _controller.ResetTracking(SessionEndReason.ExternalStop);
        _adapter.ResetModifierState();
        LastDecisionSuppress = false;
        if (reset.Effects.Count > 0)
        {
            ApplyEffectsOnUi(reset.Effects);
        }
    }

    public void StopHook()
    {
        try { _keyboardHook.Stop(); }
        catch (Exception ex) { Logger.Warning($"Error stopping keyboard hook: {ex.Message}"); }
        try { _mouseHook?.Stop(); }
        catch (Exception ex) { Logger.Warning($"Error stopping mouse hook: {ex.Message}"); }
    }

    /// <summary>
    /// Installs WH_MOUSE_LL only when the activation key is a mouse side button (XButton1/XButton2);
    /// otherwise disposes/uninstalls it so side buttons never incur a hook when not needed.
    /// Must run on the UI thread (same thread with the message loop as KeyboardHook).
    /// </summary>
    public void SyncMouseHook()
    {
        if (_disposed) return;
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.BeginInvoke((Action)SyncMouseHook);
            return;
        }

        if (_isPaused)
        {
            DisposeMouseHook();
            return;
        }

        bool needsMouseHook = ActivationKeyHelper.IsMouseSideButtonVk(_controller.ActivationVk);

        if (needsMouseHook)
        {
            if (_mouseHook is not null && _mouseHook.IsRunning) return;
            try
            {
                if (_mouseHook is null)
                {
                    _mouseHook = new MouseHook();
                    _mouseHook.XButtonDown += OnMouseXButtonDown;
                    _mouseHook.XButtonUp += OnMouseXButtonUp;
                }
                _mouseHook.Start();
                MouseHookErrorMessage = null;
                Logger.Info($"ArrowDeck mouse side-button hook started (activation VK=0x{_controller.ActivationVk:X2})");
            }
            catch (Exception ex)
            {
                MouseHookErrorMessage = ex.Message;
                Logger.Error("ArrowDeck mouse side-button hook failed to start", ex);
            }
        }
        else
        {
            DisposeMouseHook();
        }
    }

    private void DisposeMouseHook()
    {
        if (_mouseHook is null) return;
        try
        {
            _mouseHook.XButtonDown -= OnMouseXButtonDown;
            _mouseHook.XButtonUp -= OnMouseXButtonUp;
            _mouseHook.Dispose();
        }
        catch (Exception ex)
        {
            Logger.Warning($"Error disposing mouse hook: {ex.Message}");
        }
        finally
        {
            _mouseHook = null;
            MouseHookErrorMessage = null;
        }
    }

    private void OnMouseXButtonDown(object? sender, MouseHookEventArgs e)
    {
        if (_isPaused || _disposed) { e.Suppress = false; return; }
        // MouseHook already filtered LLMHF_INJECTED; pass flags=0 to avoid keyboard-specific LLKHF bit meanings.
        var result = _adapter.FeedHookEvent(e.VkCode, isDown: true, flags: 0, timestamp: DateTimeOffset.UtcNow);
        e.Suppress = result.Suppress;
        LastDecisionSuppress = result.Suppress;
        PostEffectsToDispatcher(result.Effects);
    }

    private void OnMouseXButtonUp(object? sender, MouseHookEventArgs e)
    {
        if (_isPaused || _disposed) { e.Suppress = false; return; }
        var result = _adapter.FeedHookEvent(e.VkCode, isDown: false, flags: 0, timestamp: DateTimeOffset.UtcNow);
        e.Suppress = result.Suppress;
        LastDecisionSuppress = result.Suppress;
        PostEffectsToDispatcher(result.Effects);
    }

    private void OnHookKeyDown(object? sender, KeyboardHookEventArgs e)
    {
        if (_isPaused || _disposed) { e.Suppress = false; return; }
        var result = _adapter.FeedHookEvent(e.VkCode, isDown: true, e.Flags, DateTimeOffset.UtcNow);
        e.Suppress = result.Suppress;
        LastDecisionSuppress = result.Suppress;
        PostEffectsToDispatcher(result.Effects);
    }

    private void OnHookKeyUp(object? sender, KeyboardHookEventArgs e)
    {
        if (_isPaused || _disposed) { e.Suppress = false; return; }
        var result = _adapter.FeedHookEvent(e.VkCode, isDown: false, e.Flags, DateTimeOffset.UtcNow);
        e.Suppress = result.Suppress;
        LastDecisionSuppress = result.Suppress;
        PostEffectsToDispatcher(result.Effects);
    }

    private void PostEffectsToDispatcher(IReadOnlyList<InputEffect> effects)
    {
        // Queue asynchronously so the low-level hook callback stays tiny.
        _uiDispatcher.BeginInvoke(() => ApplyEffectsOnUi(effects), DispatcherPriority.Input);
    }

    private void ApplyEffectsOnUi(IReadOnlyList<InputEffect> effects)
    {
        if (_disposed || effects.Count == 0) return;

        LastEffectNames = effects.Select(e => e.GetType().Name).ToArray();

        foreach (var effect in effects)
        {
            switch (effect)
            {
                case SequenceMatchedEffect matched:
                    Logger.Info($"Sequence matched application '{matched.Entry.Name}' ({matched.Entry.Id})");
                    ApplicationLaunchRequested?.Invoke(this, matched.Entry);
                    break;
                case InvalidSequenceEffect invalid:
                    Logger.Info($"Invalid direction sequence of length {invalid.InvalidBuffer.Count}; cleared and staying Listening");
                    break;
            }
        }

        var candidates = ComputeCandidatesForCurrentBuffer();
        EffectsReceived?.Invoke(this, new InputEffectsEventArgs
        {
            Effects = effects,
            CurrentBuffer = CurrentBuffer,
            State = _controller.State,
            Candidates = candidates
        });

        NotifyListeningTransitionIfNeeded();
        SyncTickTimer();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private IReadOnlyList<ApplicationEntry> ComputeCandidatesForCurrentBuffer()
    {
        var buffer = CurrentBuffer;
        var matcher = new SequenceMatcher(_repository.GetApplications());
        return matcher.GetCandidates(buffer);
    }

    private void NotifyListeningTransitionIfNeeded()
    {
        var now = IsListening;
        if (now != _lastKnownListening)
        {
            _lastKnownListening = now;
            ListeningStateChanged?.Invoke(this, now);
        }
    }

    public void Tick(DateTimeOffset now)
    {
        if (_isPaused || _disposed) return;
        var tick = _controller.Tick(now);
        ApplyEffectsOnUi(tick.Effects);
    }

    public KeyDecision ProcessExternalKeyForTest(int vkCode, bool isDown, bool injected)
    {
        if (_isPaused || _disposed)
        {
            LastDecisionSuppress = false;
            return new KeyDecision(false, CurrentStateName, CurrentBuffer.ToArray());
        }

        var flags = injected ? (Glyph.Win32.Interop.NativeMethods.LLKHF_INJECTED | Glyph.Win32.Interop.NativeMethods.LLKHF_LOWER_IL_INJECTED) : 0;
        var result = _adapter.FeedHookEvent(vkCode, isDown, flags, DateTimeOffset.UtcNow);
        LastDecisionSuppress = result.Suppress;
        ApplyEffectsOnUi(result.Effects);
        SyncTickTimer();
        return new KeyDecision(result.Suppress, CurrentStateName, CurrentBuffer.ToArray());
    }

    public void TickForTest(DateTimeOffset now) => Tick(now);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { _tickTimer?.Stop(); _tickTimer = null; } catch { }
        StopHook();

        try
        {
            _keyboardHook.KeyDown -= OnHookKeyDown;
            _keyboardHook.KeyUp -= OnHookKeyUp;
            _keyboardHook.Dispose();
        }
        catch (Exception ex)
        {
            Logger.Warning($"Error disposing keyboard hook: {ex.Message}");
        }

        DisposeMouseHook();

        if (_controller.State == InputSessionState.Listening)
        {
            _controller.EndSession(SessionEndReason.ExternalStop);
        }

        Logger.Info("ArrowDeckHost disposed");
    }
}

public readonly record struct KeyDecision(bool Suppress, string State = "Idle", IReadOnlyList<Direction>? Buffer = null);
