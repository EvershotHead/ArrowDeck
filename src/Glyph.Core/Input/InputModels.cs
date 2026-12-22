using ArrowDeck.Core;
using ArrowDeck.Core.Applications;

namespace ArrowDeck.Input;

public readonly record struct DirectionKeyEvent(
    int VkCode,
    bool IsKeyDown,
    bool IsInjected,
    bool Ctrl,
    bool Alt,
    bool Win,
    bool Shift,
    DateTimeOffset Timestamp)
{
    public static DirectionKeyEvent Down(
        int vkCode, DateTimeOffset at,
        bool ctrl = false, bool alt = false, bool win = false, bool shift = false, bool injected = false) =>
        new(vkCode, true, injected, ctrl, alt, win, shift, at);

    public static DirectionKeyEvent Up(
        int vkCode, DateTimeOffset at,
        bool ctrl = false, bool alt = false, bool win = false, bool shift = false, bool injected = false) =>
        new(vkCode, false, injected, ctrl, alt, win, shift, at);

    public bool HasChordModifier => Ctrl || Alt || Win;
}

public enum InputSessionState
{
    Idle = 0,
    Listening = 1
}

public enum SessionEndReason
{
    ToggleKey = 0,
    Escape = 1,
    Success = 2,
    ExternalStop = 3
}

public enum SequenceClearReason
{
    Timeout = 0,
    InvalidSequence = 1,
    ManualClear = 2
}

public abstract record InputEffect;

public sealed record SessionStartedEffect : InputEffect;

public sealed record SessionEndedEffect(SessionEndReason Reason) : InputEffect;

public sealed record BufferChangedEffect(
    IReadOnlyList<Direction> Buffer,
    MatchKind Match,
    IReadOnlyList<ApplicationEntry> Candidates) : InputEffect;

public sealed record SequenceClearedEffect(SequenceClearReason Reason, IReadOnlyList<Direction> PreviousBuffer) : InputEffect;

public sealed record InvalidSequenceEffect(IReadOnlyList<Direction> InvalidBuffer) : InputEffect;

public sealed record SequenceMatchedEffect(
    ApplicationEntry Entry,
    IReadOnlyList<Direction> Sequence,
    bool ExitSession) : InputEffect;

public sealed record InputProcessResult(
    bool Suppress,
    IReadOnlyList<InputEffect> Effects,
    InputSessionState State,
    IReadOnlyList<Direction> Buffer);
