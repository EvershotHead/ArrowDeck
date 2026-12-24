using ArrowDeck.Core;
using ArrowDeck.Core.Applications;

namespace ArrowDeck.Input;

/// <summary>
/// Four-direction input state machine (Idle / Listening).
/// Pure in-memory logic: no disk IO, no UI calls, no Process.Start. Safe to call under low-level hook timing budget.
///
/// Rules implemented (guide 1.3, 5.4, 5.5, 5.6):
/// - Idle: all keys pass through except the configured single activation key (default F12, no Ctrl/Alt/Win held).
/// - Listening: intercepts W/A/S/D (without Ctrl/Alt/Win) as directions, Esc (cancel), Backspace (undo), activation key (close).
/// - Other keys in Listening are NOT swallowed and NEVER enter the direction alphabet.
/// - Auto-repeat never appends a direction twice; suppressed keydowns also suppress their matching keyup to avoid stuck keys.
/// - Injected events (LLKHF_INJECTED) are completely ignored (never suppressed, never processed).
/// - Timeout clears current sequence and stays Listening. Invalid sequence flashes error, clears sequence and stays Listening.
/// - Exact match fires once, then exits to Idle (unless AutoExitOnSuccess is disabled).
/// </summary>
public sealed class DirectionInputController
{
    private readonly object _sync = new();

    private int _activationVk = ActivationKeyHelper.DefaultActivationVk;
    private TimeSpan _inputTimeout = TimeSpan.FromMilliseconds(1200);
    private bool _exitOnSuccess = true;

    private InputSessionState _state = InputSessionState.Idle;
    private readonly List<Direction> _buffer = new();
    private DateTimeOffset _lastInputAt = DateTimeOffset.MinValue;

    private readonly HashSet<int> _downKeys = new();
    private readonly HashSet<int> _suppressedDownKeys = new();
    private SequenceMatcher _matcher = new(Array.Empty<ApplicationEntry>());

    public InputSessionState State { get { lock (_sync) return _state; } }
    public bool IsSessionActive => State == InputSessionState.Listening;
    public int ActivationVk => _activationVk;

    public IReadOnlyList<Direction> CurrentBuffer
    {
        get { lock (_sync) return _buffer.ToArray(); }
    }

    public void Configure(ArrowDeckSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (_sync)
        {
            _activationVk = ActivationKeyHelper.ResolveActivationVkOrDefault(settings.ActivationKey);
            _inputTimeout = TimeSpan.FromMilliseconds(Math.Clamp(settings.InputTimeoutMs, 100, 60000));
            _exitOnSuccess = settings.AutoExitOnSuccess;
        }
    }

    public void SetApplications(IEnumerable<ApplicationEntry> applications)
    {
        ArgumentNullException.ThrowIfNull(applications);
        lock (_sync)
        {
            _matcher.Rebuild(applications);
        }
    }

    public InputProcessResult EnterListening(DateTimeOffset now)
    {
        lock (_sync)
        {
            if (_state == InputSessionState.Listening)
            {
                return MakeResult(false, Array.Empty<InputEffect>());
            }

            _state = InputSessionState.Listening;
            _buffer.Clear();
            _lastInputAt = now;
            LoggerShim.SessionStarted();
            return MakeResult(false, new InputEffect[] { new SessionStartedEffect() });
        }
    }

    public InputProcessResult EndSession(SessionEndReason reason)
    {
        lock (_sync)
        {
            if (_state != InputSessionState.Listening)
            {
                return MakeResult(false, Array.Empty<InputEffect>());
            }
            return EndSessionLocked(reason, suppress: false, inputVkToTrack: null);
        }
    }

    /// <summary>
    /// Ends any active session and clears all tracked pressed / suppressed key state.
    /// Used when global hooks are temporarily unhooked (e.g. tray Pause) so key releases that
    /// happen while unhooked cannot leave stale down-key state behind on resume.
    /// Never suppresses an OS event itself (returns Suppress = false).
    /// </summary>
    public InputProcessResult ResetTracking(SessionEndReason reason = SessionEndReason.ExternalStop)
    {
        lock (_sync)
        {
            var effects = new List<InputEffect>();
            if (_state == InputSessionState.Listening)
            {
                effects.Add(new SessionEndedEffect(reason));
                LoggerShim.SessionEnded(reason.ToString());
            }
            _state = InputSessionState.Idle;
            _buffer.Clear();
            _downKeys.Clear();
            _suppressedDownKeys.Clear();
            return MakeResult(false, effects);
        }
    }

    public InputProcessResult ProcessKey(DirectionKeyEvent e)
    {
        lock (_sync)
        {
            // Injected software input is never processed and never swallowed.
            if (e.IsInjected)
            {
                return MakeResult(false, Array.Empty<InputEffect>());
            }

            if (!e.IsKeyDown)
            {
                _downKeys.Remove(e.VkCode);
                // Only swallow a keyup if WE swallowed the corresponding keydown.
                var suppressUp = _suppressedDownKeys.Remove(e.VkCode);
                return MakeResult(suppressUp, Array.Empty<InputEffect>());
            }

            bool isRepeat = !_downKeys.Add(e.VkCode);

            if (isRepeat)
            {
                // Long-press: suppress auto-repeat of any key currently intercepted in Listening
                // (even if its initial keydown occurred before Listening started) so repeated characters
                // never leak into the foreground app. Still emit ZERO effects so directions append once.
                // Keyup pairing uses _suppressedDownKeys so keys pressed in Idle still get their keyup released.
                var interceptRepeatInListening = _state == InputSessionState.Listening && IsInterceptedListeningKey(e);
                var suppressRepeat = interceptRepeatInListening || _suppressedDownKeys.Contains(e.VkCode) || e.VkCode == _activationVk;
                return MakeResult(suppressRepeat, Array.Empty<InputEffect>());
            }

            if (_state == InputSessionState.Idle)
            {
                if (e.VkCode == _activationVk && !e.HasChordModifier)
                {
                    _state = InputSessionState.Listening;
                    _buffer.Clear();
                    _lastInputAt = e.Timestamp;
                    _suppressedDownKeys.Add(e.VkCode);
                    LoggerShim.SessionStarted();
                    return MakeResult(true, new InputEffect[] { new SessionStartedEffect() });
                }

                // Non-input mode: pass W/A/S/D and all other keys through untouched.
                return MakeResult(false, Array.Empty<InputEffect>());
            }

            // Listening state below.
            if (e.VkCode == 0x1B) // Esc
            {
                return EndSessionLocked(SessionEndReason.Escape, suppress: true, inputVkToTrack: e.VkCode);
            }

            if (e.VkCode == _activationVk && !e.HasChordModifier)
            {
                return EndSessionLocked(SessionEndReason.ToggleKey, suppress: true, inputVkToTrack: e.VkCode);
            }

            if (e.VkCode == 0x08) // Backspace
            {
                _suppressedDownKeys.Add(e.VkCode);
                if (_buffer.Count > 0)
                {
                    _buffer.RemoveAt(_buffer.Count - 1);
                }
                _lastInputAt = e.Timestamp;
                var match = _matcher.Match(_buffer);
                var effects = new InputEffect[]
                {
                    new BufferChangedEffect(_buffer.ToArray(), match.Kind, _matcher.GetCandidates(_buffer))
                };
                return MakeResult(true, effects);
            }

            // WASD directions only when Ctrl/Alt/Win are not held (Shift / CapsLock do not change W→Up mapping).
            if (!e.HasChordModifier && DirectionKeyMap.TryFromVirtualKey(e.VkCode, out var dir))
            {
                _suppressedDownKeys.Add(e.VkCode);
                _lastInputAt = e.Timestamp;

                var next = new List<Direction>(_buffer) { dir };
                var match = next.Count <= SequenceValidator.MaxLength
                    ? _matcher.Match(next)
                    : SequenceMatchResult.NoMatch;

                switch (match.Kind)
                {
                    case MatchKind.ExactMatch:
                    {
                        var entry = match.Entry!;
                        var seqSnapshot = next.ToArray();
                        var list = new List<InputEffect>
                        {
                            new SequenceMatchedEffect(entry, seqSnapshot, _exitOnSuccess)
                        };
                        _buffer.Clear();
                        if (_exitOnSuccess)
                        {
                            _state = InputSessionState.Idle;
                            list.Add(new SessionEndedEffect(SessionEndReason.Success));
                        }
                        return MakeResult(true, list);
                    }

                    case MatchKind.PartialMatch:
                    {
                        _buffer.Clear();
                        _buffer.AddRange(next);
                        var candidates = _matcher.GetCandidates(_buffer);
                        return MakeResult(true, new InputEffect[]
                        {
                            new BufferChangedEffect(_buffer.ToArray(), MatchKind.PartialMatch, candidates)
                        });
                    }

                    default: // NoMatch
                    {
                        var failedSnapshot = next.ToArray();
                        _buffer.Clear();
                        var candidates = _matcher.GetCandidates(_buffer);
                        return MakeResult(true, new InputEffect[]
                        {
                            new InvalidSequenceEffect(failedSnapshot),
                            new BufferChangedEffect(Array.Empty<Direction>(), _matcher.Match(Array.Empty<Direction>()).Kind, candidates)
                        });
                    }
                }
            }

            // Any other key in Listening (numbers, letters other than WASD, arrows, Ctrl/Alt/Win chords):
            // do NOT append to sequence and do NOT swallow (pass through).
            return MakeResult(false, Array.Empty<InputEffect>());
        }
    }

    public InputProcessResult Tick(DateTimeOffset now)
    {
        lock (_sync)
        {
            if (_state == InputSessionState.Listening && _buffer.Count > 0 &&
                now - _lastInputAt >= _inputTimeout)
            {
                var previous = _buffer.ToArray();
                _buffer.Clear();
                var candidates = _matcher.GetCandidates(_buffer);
                return MakeResult(false, new InputEffect[]
                {
                    new SequenceClearedEffect(SequenceClearReason.Timeout, previous),
                    new BufferChangedEffect(Array.Empty<Direction>(), _matcher.Match(Array.Empty<Direction>()).Kind, candidates)
                });
            }

            return MakeResult(false, Array.Empty<InputEffect>());
        }
    }

    private bool IsInterceptedListeningKey(DirectionKeyEvent e)
    {
        if (e.VkCode == 0x1B || e.VkCode == 0x08) return true; // Esc, Backspace
        if (e.VkCode == _activationVk && !e.HasChordModifier) return true;
        return !e.HasChordModifier && DirectionKeyMap.IsDirectionKey(e.VkCode);
    }

    private InputProcessResult EndSessionLocked(SessionEndReason reason, bool suppress, int? inputVkToTrack)
    {
        var effects = new InputEffect[] { new SessionEndedEffect(reason) };
        _state = InputSessionState.Idle;
        _buffer.Clear();
        if (inputVkToTrack.HasValue)
        {
            _suppressedDownKeys.Add(inputVkToTrack.Value);
        }
        LoggerShim.SessionEnded(reason.ToString());
        return MakeResult(suppress, effects);
    }

    private InputProcessResult MakeResult(bool suppress, IReadOnlyList<InputEffect> effects) =>
        new(suppress, effects, _state, _buffer.ToArray());

    // Thin wrapper so core stays free of heavy logging in hot path; Hook start/stop/session transitions are logged.
    private static class LoggerShim
    {
        public static void SessionStarted() => Glyph.Core.Logging.Logger.Info("ArrowDeck input session started (Listening)");
        public static void SessionEnded(string reason) => Glyph.Core.Logging.Logger.Info($"ArrowDeck input session ended: {reason}");
    }
}
