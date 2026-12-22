namespace ArrowDeck.Input;

/// <summary>
/// Tracks physical modifier key state from non-injected keydown/keyup events.
/// Used by the Win32 hook adapter because KBDLLHOOKSTRUCT does not carry modifier flags.
/// </summary>
public sealed class ModifierStateTracker
{
    private readonly HashSet<int> _down = new();

    public void Feed(int vkCode, bool isDown, bool injected)
    {
        if (injected) return;
        if (isDown) _down.Add(vkCode);
        else _down.Remove(vkCode);
    }

    public bool Ctrl => _down.Contains(0x11) || _down.Contains(0xA2) || _down.Contains(0xA3);
    public bool Shift => _down.Contains(0x10) || _down.Contains(0xA0) || _down.Contains(0xA1);
    public bool Alt => _down.Contains(0x12) || _down.Contains(0xA4) || _down.Contains(0xA5);
    public bool Win => _down.Contains(0x5B) || _down.Contains(0x5C);

    public void Clear() => _down.Clear();
}
