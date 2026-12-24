using Glyph.Win32.Hooks;
using Glyph.Win32.Interop;

namespace ArrowDeck.Input;

/// <summary>
/// Adapts Win32 KeyboardHook events into pure DirectionKeyEvent input for DirectionInputController.
/// Uses ModifierStateTracker so Ctrl/Alt/Win state is derived reliably from non-injected hook events.
/// Double-checks LLKHF_INJECTED flags even though KeyboardHook already filters them at Win32 level.
/// </summary>
public sealed class KeyboardHookAdapter
{
    private readonly DirectionInputController _controller;
    private readonly ModifierStateTracker _modifiers = new();

    public KeyboardHookAdapter(DirectionInputController controller)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
    }

    public DirectionInputController Controller => _controller;

    public InputProcessResult FeedHookEvent(int vkCode, bool isDown, int flags, DateTimeOffset timestamp)
    {
        var injected = (flags & (NativeMethods.LLKHF_INJECTED | NativeMethods.LLKHF_LOWER_IL_INJECTED)) != 0;
        _modifiers.Feed(vkCode, isDown, injected);

        var keyEvent = new DirectionKeyEvent(
            vkCode,
            isDown,
            injected,
            Ctrl: _modifiers.Ctrl,
            Alt: _modifiers.Alt,
            Win: _modifiers.Win,
            Shift: _modifiers.Shift,
            Timestamp: timestamp);

        return _controller.ProcessKey(keyEvent);
    }

    public InputProcessResult FeedTick(DateTimeOffset timestamp) => _controller.Tick(timestamp);

    /// <summary>
    /// Clears tracked physical modifier state (e.g. after unhooking global hooks while modifiers are held).
    /// </summary>
    public void ResetModifierState() => _modifiers.Clear();
}
