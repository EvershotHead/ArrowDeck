using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using Glyph.Core.Logging;
using Glyph.Win32.Hooks;
using Glyph.Win32.Interop;

namespace Glyph.App;

/// <summary>
/// ArrowDeck runtime host. Owns the keyboard hook and runtime input session.
/// Both OS KeyboardHook events and the test-only DiagnosticBridge feed into HandleKeyDown/HandleKeyUp,
/// guaranteeing identical behavior and suppression decisions.
/// </summary>
public sealed class ArrowDeckHost : IDisposable
{
    private readonly KeyboardHook _keyboardHook;
    private readonly ApplicationRepository _repository;
    private bool _disposed;
    private bool _isListening;

    public bool IsListening => _isListening;
    public bool IsHookRunning => _keyboardHook.IsRunning;
    public string? HookErrorMessage { get; private set; }

    public string CurrentStateName => _isListening ? "Listening" : "Idle";
    public IReadOnlyList<Direction> CurrentBuffer => Array.Empty<Direction>();
    public bool LastDecisionSuppress { get; private set; }

    public event EventHandler<bool>? ListeningStateChanged;
    public event EventHandler? StateChanged;

    public ArrowDeckHost(ApplicationRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _keyboardHook = new KeyboardHook();
        _keyboardHook.KeyDown += OnHookKeyDown;
        _keyboardHook.KeyUp += OnHookKeyUp;
    }

    public void Start()
    {
        try
        {
            _keyboardHook.Start();
            HookErrorMessage = null;
            Logger.Info("ArrowDeck keyboard hook started");
        }
        catch (Exception ex)
        {
            HookErrorMessage = ex.Message;
            Logger.Error("ArrowDeck keyboard hook failed to start", ex);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetListening(bool listening)
    {
        if (_isListening == listening) return;
        _isListening = listening;
        Logger.Info($"Input mode state changed: Listening={listening}");
        ListeningStateChanged?.Invoke(this, listening);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApplySettings(ArrowDeckSettings settings)
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StopHook()
    {
        try { _keyboardHook.Stop(); }
        catch (Exception ex) { Logger.Warning($"Error stopping keyboard hook: {ex.Message}"); }
    }

    private void OnHookKeyDown(object? sender, KeyboardHookEventArgs e)
    {
        var result = HandleKeyDown(e.VkCode, e.Flags);
        e.Suppress = result.Suppress;
        LastDecisionSuppress = result.Suppress;
    }

    private void OnHookKeyUp(object? sender, KeyboardHookEventArgs e)
    {
        var result = HandleKeyUp(e.VkCode, e.Flags);
        e.Suppress = result.Suppress;
        LastDecisionSuppress = result.Suppress;
    }

    private KeyDecision HandleKeyDown(int vkCode, int flags)
    {
        // M1 lifecycle baseline: pass all keys through (full controller arrives in Milestone 2).
        return new KeyDecision(Suppress: false);
    }

    private KeyDecision HandleKeyUp(int vkCode, int flags)
    {
        return new KeyDecision(Suppress: false);
    }

    public void Tick(DateTimeOffset now)
    {
        // M2: timeout ticking via DirectionInputController.
    }

    public KeyDecision ProcessExternalKeyForTest(int vkCode, bool isDown, bool injected)
    {
        var flags = injected ? (NativeMethods.LLKHF_INJECTED | NativeMethods.LLKHF_LOWER_IL_INJECTED) : 0;
        var decision = isDown ? HandleKeyDown(vkCode, flags) : HandleKeyUp(vkCode, flags);
        LastDecisionSuppress = decision.Suppress;
        return new KeyDecision(decision.Suppress, CurrentStateName, CurrentBuffer.ToArray());
    }

    public void TickForTest(DateTimeOffset now) => Tick(now);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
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

        Logger.Info("ArrowDeckHost disposed");
    }
}

public readonly record struct KeyDecision(bool Suppress, string State = "Idle", IReadOnlyList<Direction>? Buffer = null);
