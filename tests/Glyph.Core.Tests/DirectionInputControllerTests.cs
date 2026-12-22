using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Input;
using Xunit;

namespace Glyph.Core.Tests;

public class DirectionInputControllerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static ApplicationEntry App(string name, params Direction[] seq) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        TargetPath = @"C:\a.exe",
        Enabled = true,
        Sequence = seq.ToList()
    };

    private static DirectionInputController CreateController(out ApplicationEntry chrome, bool exitOnSuccess = true, int timeoutMs = 1200)
    {
        chrome = App("Chrome", Direction.Up, Direction.Down, Direction.Left, Direction.Right);
        var settings = new ArrowDeckSettings
        {
            ActivationKey = "F12",
            InputTimeoutMs = timeoutMs,
            AutoExitOnSuccess = exitOnSuccess
        };
        var c = new DirectionInputController();
        c.Configure(settings);
        c.SetApplications(new[]
        {
            chrome,
            App("Notepad", Direction.Up, Direction.Up, Direction.Left)
        });
        return c;
    }

    private static InputProcessResult Press(DirectionInputController c, int vk, DateTimeOffset at, bool ctrl = false, bool alt = false, bool win = false, bool shift = false, bool injected = false) =>
        c.ProcessKey(DirectionKeyEvent.Down(vk, at, ctrl, alt, win, shift, injected));

    private static InputProcessResult Release(DirectionInputController c, int vk, DateTimeOffset at, bool injected = false) =>
        c.ProcessKey(DirectionKeyEvent.Up(vk, at, injected: injected));

    [Fact]
    public void InitiallyIdle_AllKeysPassThrough_IncludingWASD()
    {
        var c = CreateController(out _);
        foreach (var vk in new[] { DirectionKeyMap.VkW, DirectionKeyMap.VkA, DirectionKeyMap.VkS, DirectionKeyMap.VkD })
        {
            var down = Press(c, vk, T0);
            Assert.False(down.Suppress);
            Assert.Empty(down.Effects);
            Assert.Equal(InputSessionState.Idle, down.State);

            var up = Release(c, vk, T0.AddMilliseconds(50));
            Assert.False(up.Suppress);
            Assert.Equal(InputSessionState.Idle, up.State);
        }
    }

    [Fact]
    public void ActivationKey_EntersListening_AndSuppressesDownAndUp()
    {
        var c = CreateController(out _);
        var down = Press(c, 0x7B, T0);
        Assert.True(down.Suppress);
        Assert.Equal(InputSessionState.Listening, down.State);
        Assert.Single(down.Effects.OfType<SessionStartedEffect>());

        var up = Release(c, 0x7B, T0.AddMilliseconds(80));
        Assert.True(up.Suppress);
        Assert.Equal(InputSessionState.Listening, up.State);
    }

    [Fact]
    public void ActivationKey_WithCtrlAltWin_DoesNotTriggerAndPassesThrough()
    {
        var c = CreateController(out _);
        Assert.False(Press(c, 0x7B, T0, ctrl: true).Suppress);
        Assert.Equal(InputSessionState.Idle, c.State);
        Release(c, 0x7B, T0.AddMilliseconds(10));

        Assert.False(Press(c, 0x7B, T0.AddSeconds(1), alt: true).Suppress);
        Assert.Equal(InputSessionState.Idle, c.State);
    }

    [Fact]
    public void CustomActivationKey_Works_AndOldF12IsTreatedNormally()
    {
        var s = new ArrowDeckSettings { ActivationKey = "F9" }; // VK_F9 = 0x78
        var c = new DirectionInputController();
        c.Configure(s);
        c.SetApplications(new[] { App("A", Direction.Up, Direction.Up, Direction.Left) });

        Assert.False(Press(c, 0x7B, T0).Suppress); // F12 no longer activation
        Assert.Equal(InputSessionState.Idle, c.State);

        Assert.True(Press(c, 0x78, T0.AddMilliseconds(10)).Suppress);
        Assert.Equal(InputSessionState.Listening, c.State);
    }

    [Fact]
    public void Listening_WASDBecomesDirectionsAndIsSuppressed_NotSentToApp()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(30));

        var seqVks = new[] { DirectionKeyMap.VkW, DirectionKeyMap.VkS, DirectionKeyMap.VkA };
        var expectedDirs = new[] { Direction.Up, Direction.Down, Direction.Left };
        for (int i = 0; i < seqVks.Length; i++)
        {
            var r = Press(c, seqVks[i], T0.AddSeconds(1).AddMilliseconds(i * 100));
            Assert.True(r.Suppress);
            Assert.Equal(expectedDirs.Take(i + 1), r.Buffer);
            Assert.Equal(InputSessionState.Listening, r.State);
            Release(c, seqVks[i], T0.AddSeconds(1).AddMilliseconds(i * 100 + 40));
        }
    }

    [Fact]
    public void Listening_ShiftDoesNotChangeDirectionMapping_ButCtrlAltWinChordsPassThroughWithoutAppending()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        // Shift+W -> still Up
        var rShiftW = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100), shift: true);
        Assert.True(rShiftW.Suppress);
        Assert.Equal(new[] { Direction.Up }, rShiftW.Buffer);
        Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(150));

        // Ctrl+W in Listening -> chord passes through, does NOT append direction
        var rCtrlW = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(200), ctrl: true);
        Assert.False(rCtrlW.Suppress);
        Assert.Equal(new[] { Direction.Up }, rCtrlW.Buffer);
        Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(250));

        // Alt+S -> pass-through, no append
        var rAltS = Press(c, DirectionKeyMap.VkS, T0.AddMilliseconds(300), alt: true);
        Assert.False(rAltS.Suppress);
        Assert.Equal(new[] { Direction.Up }, rAltS.Buffer);
    }

    [Fact]
    public void Listening_NonDirectionKeys_AreNotAddedAndNotIntercepted()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        var nonDirKeys = new[] { 0x51, 0x45, 0x31, 0x20, 0x25, 0x26, 0x27, 0x28, 0x0D }; // Q, E, 1, Space, arrow keys, Enter
        foreach (var vk in nonDirKeys)
        {
            var r = Press(c, vk, T0.AddMilliseconds(100 + vk));
            Assert.False(r.Suppress, $"vk=0x{vk:X} should pass through");
            Assert.Empty(r.Buffer);
            Release(c, vk, T0.AddMilliseconds(200 + vk));
        }
        Assert.Equal(InputSessionState.Listening, c.State);
    }

    [Fact]
    public void LongPressKeyRepeat_AppendsOnlyOnce_AndKeepsSuppressingUntilRelease()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        var r1 = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100));
        Assert.True(r1.Suppress);
        Assert.Equal(new[] { Direction.Up }, r1.Buffer);

        // Simulate 10 OS auto-repeat keydowns at ~30ms intervals (no keyup)
        for (int i = 1; i <= 10; i++)
        {
            var rep = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100 + i * 30));
            Assert.True(rep.Suppress);
            Assert.Empty(rep.Effects);
            Assert.Equal(new[] { Direction.Up }, rep.Buffer);
        }

        var up = Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(600));
        Assert.True(up.Suppress);

        // Second distinct press adds second Up -> buffer [Up, Up] still partial? [Up,Up] only matches Notepad (Up,Up,Left) -> partial.
        var r2 = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(700));
        Assert.True(r2.Suppress);
        Assert.Equal(new[] { Direction.Up, Direction.Up }, r2.Buffer);
    }

    [Fact]
    public void OrphanKeyUpProtection_WhenWPressedBeforeSession_ReleasesCleanlyToApp()
    {
        var c = CreateController(out _);
        // User physically holds W in Notepad (keydown passed through), THEN presses F12.
        Assert.False(Press(c, DirectionKeyMap.VkW, T0).Suppress);
        Assert.True(Press(c, 0x7B, T0.AddMilliseconds(100)).Suppress);
        Release(c, 0x7B, T0.AddMilliseconds(150));

        // W auto-repeat during Listening is suppressed (so Notepad stops receiving w).
        Assert.True(Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(200)).Suppress);

        // W physical release: keyup MUST pass through to Notepad because Notepad got its keydown.
        Assert.False(Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(300)).Suppress);
    }

    [Fact]
    public void OrphanKeyUpProtection_WhenWPressedDuringSession_AndEscExits_KeyUpStillSuppressed()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        Assert.True(Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100)).Suppress);
        // Press Esc while W still physically down -> exits Listening to Idle.
        Assert.True(Press(c, 0x1B, T0.AddMilliseconds(150)).Suppress);
        Assert.Equal(InputSessionState.Idle, c.State);

        // Now release W: keyup must be suppressed so Notepad never sees an unmatched event.
        Assert.True(Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(200)).Suppress);

        // Next fresh W press in Idle works normally again.
        Assert.False(Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(300)).Suppress);
        Assert.False(Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(350)).Suppress);
    }

    [Fact]
    public void Esc_CancelsListening_ClearsBuffer_AndEscInIdlePassesThrough()
    {
        var c = CreateController(out _);
        Assert.False(Press(c, 0x1B, T0).Suppress); // Esc in Idle passes to foreground app
        Release(c, 0x1B, T0.AddMilliseconds(30));

        Press(c, 0x7B, T0.AddSeconds(1)); Release(c, 0x7B, T0.AddSeconds(1.05));
        Press(c, DirectionKeyMap.VkW, T0.AddSeconds(2)); Release(c, DirectionKeyMap.VkW, T0.AddSeconds(2.05));

        var esc = Press(c, 0x1B, T0.AddSeconds(3));
        Assert.True(esc.Suppress);
        Assert.Equal(InputSessionState.Idle, esc.State);
        Assert.Empty(esc.Buffer);
        Assert.Equal(SessionEndReason.Escape, esc.Effects.OfType<SessionEndedEffect>().Single().Reason);
    }

    [Fact]
    public void ToggleActivationKeyAgain_ExitsListening()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        var r = Press(c, 0x7B, T0.AddMilliseconds(500));
        Assert.True(r.Suppress);
        Assert.Equal(InputSessionState.Idle, r.State);
        Assert.Equal(SessionEndReason.ToggleKey, r.Effects.OfType<SessionEndedEffect>().Single().Reason);
    }

    [Fact]
    public void Backspace_RemovesLastDirection_AndDoesNotExitAtEmptyBuffer()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));
        Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100)); Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(150));
        Press(c, DirectionKeyMap.VkS, T0.AddMilliseconds(200)); Release(c, DirectionKeyMap.VkS, T0.AddMilliseconds(250));

        var b1 = Press(c, 0x08, T0.AddMilliseconds(300));
        Assert.True(b1.Suppress);
        Assert.Equal(new[] { Direction.Up }, b1.Buffer);
        Assert.Equal(InputSessionState.Listening, b1.State);
        Release(c, 0x08, T0.AddMilliseconds(330));

        var b2 = Press(c, 0x08, T0.AddMilliseconds(400));
        Assert.True(b2.Suppress);
        Assert.Empty(b2.Buffer);
        Assert.Equal(InputSessionState.Listening, b2.State);
        Release(c, 0x08, T0.AddMilliseconds(430));

        var b3 = Press(c, 0x08, T0.AddMilliseconds(500)); // extra backspace at root
        Assert.True(b3.Suppress);
        Assert.Empty(b3.Buffer);
        Assert.Equal(InputSessionState.Listening, b3.State);
    }

    [Fact]
    public void Timeout_ClearsSequence_RemainsListening_AndFiresOnce()
    {
        var c = CreateController(out _, timeoutMs: 1200);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));
        Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100)); Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(150));

        // Just before timeout: still [Up]
        var t1 = c.Tick(T0.AddMilliseconds(1299));
        Assert.Empty(t1.Effects);
        Assert.Equal(new[] { Direction.Up }, c.CurrentBuffer);

        // At timeout: clears sequence, emits SequenceClearedEffect(Timeout), stays Listening
        var t2 = c.Tick(T0.AddMilliseconds(1300));
        Assert.False(t2.Suppress);
        Assert.Equal(SequenceClearReason.Timeout, t2.Effects.OfType<SequenceClearedEffect>().Single().Reason);
        Assert.Empty(t2.Buffer);
        Assert.Equal(InputSessionState.Listening, t2.State);

        // Further ticks do NOT fire repeatedly.
        var t3 = c.Tick(T0.AddMilliseconds(3000));
        Assert.Empty(t3.Effects);

        // User can immediately type a fresh sequence after timeout.
        var w = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(3100));
        Assert.Equal(new[] { Direction.Up }, w.Buffer);
    }

    [Fact]
    public void InvalidSequence_ShowsError_ClearsBuffer_StaysListening_AllowsImmediateRetry()
    {
        var c = CreateController(out _);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(100)); Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(140));
        Press(c, DirectionKeyMap.VkS, T0.AddMilliseconds(200)); Release(c, DirectionKeyMap.VkS, T0.AddMilliseconds(240));

        // Up,Down,Up is not a prefix of any configured sequence (Chrome=UDLR, Notepad=UUL).
        var bad = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(300));
        Assert.True(bad.Suppress);
        Assert.Single(bad.Effects.OfType<InvalidSequenceEffect>());
        Assert.Empty(bad.Buffer);
        Assert.Equal(InputSessionState.Listening, bad.State);
        Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(350));

        // Immediately retype a valid sequence WITHOUT pressing activation key again -> succeeds.
        Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(1500)); Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(1530));
        Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(1600)); Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(1630));
        var final = Press(c, DirectionKeyMap.VkA, T0.AddMilliseconds(1700));
        Assert.Contains(final.Effects, e => e is SequenceMatchedEffect m && m.Entry.Name == "Notepad");
    }

    [Fact]
    public void ExactMatch_TriggersOnceAndExitsToIdle_SoSubsequentWASDGoToLaunchedApp()
    {
        var c = CreateController(out var chrome, exitOnSuccess: true);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        var seq = new[] { DirectionKeyMap.VkW, DirectionKeyMap.VkS, DirectionKeyMap.VkA, DirectionKeyMap.VkD };
        InputProcessResult? last = null;
        for (int i = 0; i < seq.Length; i++)
        {
            last = Press(c, seq[i], T0.AddSeconds(1).AddMilliseconds(i * 100));
            Assert.True(last.Suppress);
            if (i < seq.Length - 1)
            {
                Assert.Equal(InputSessionState.Listening, last.State);
                Assert.Contains(last.Effects, e => e is BufferChangedEffect);
            }
            Release(c, seq[i], T0.AddSeconds(1).AddMilliseconds(i * 100 + 30));
        }

        Assert.NotNull(last);
        var matched = last!.Effects.OfType<SequenceMatchedEffect>().Single();
        Assert.Equal(chrome.Id, matched.Entry.Id);
        Assert.True(matched.ExitSession);
        Assert.Equal(SessionEndReason.Success, last.Effects.OfType<SessionEndedEffect>().Single().Reason);
        Assert.Equal(InputSessionState.Idle, c.State);
        Assert.Empty(c.CurrentBuffer);

        // Now user types WASD into newly launched app -> completely passed through, zero match effects!
        foreach (var vk in seq)
        {
            var r = Press(c, vk, T0.AddSeconds(3).AddMilliseconds(vk));
            Assert.False(r.Suppress);
            Assert.Empty(r.Effects);
            Assert.False(Release(c, vk, T0.AddSeconds(3).AddMilliseconds(vk + 10)).Suppress);
        }
    }

    [Fact]
    public void AutoExitOnSuccessFalse_StaysListeningAfterMatch_WithClearedBuffer()
    {
        var c = CreateController(out var chrome, exitOnSuccess: false);
        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));

        var seq = new[] { DirectionKeyMap.VkW, DirectionKeyMap.VkS, DirectionKeyMap.VkA, DirectionKeyMap.VkD };
        for (int i = 0; i < seq.Length; i++)
        {
            Press(c, seq[i], T0.AddSeconds(1).AddMilliseconds(i * 100));
            Release(c, seq[i], T0.AddSeconds(1).AddMilliseconds(i * 100 + 30));
        }

        Assert.Equal(InputSessionState.Listening, c.State);
        Assert.Empty(c.CurrentBuffer);

        // Press second sequence again -> matches again (no stuck state).
        c.EndSession(SessionEndReason.ExternalStop);
        c.EnterListening(T0.AddSeconds(2.1));
        for (int i = 0; i < seq.Length; i++)
        {
            var r = Press(c, seq[i], T0.AddSeconds(3).AddMilliseconds(i * 100));
            if (i == seq.Length - 1)
            {
                Assert.Contains(r.Effects, e => e is SequenceMatchedEffect m && m.Entry.Name == "Chrome");
                Assert.Equal(InputSessionState.Listening, r.State);
                Assert.Empty(r.Buffer);
            }
        }
    }

    [Fact]
    public void ThreeDirectionSequence_MatchesImmediatelyWithoutDisambiguationDelay()
    {
        var shortApp = App("ShortApp", Direction.Up, Direction.Down, Direction.Left);
        var c = new DirectionInputController();
        c.Configure(new ArrowDeckSettings { ActivationKey = "F12" });
        c.SetApplications(new[] { shortApp }); // strict validation prevents UDL and UDLR coexisting

        Press(c, 0x7B, T0);
        Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(50));
        Press(c, DirectionKeyMap.VkS, T0.AddMilliseconds(100));
        var third = Press(c, DirectionKeyMap.VkA, T0.AddMilliseconds(150));
        Assert.Contains(third.Effects, e => e is SequenceMatchedEffect m && m.Entry.Name == "ShortApp");
        Assert.Equal(InputSessionState.Idle, third.State);
    }

    [Fact]
    public void DisabledApplication_SequenceCannotBeLaunched()
    {
        var disabled = App("DisabledApp", Direction.Up, Direction.Down, Direction.Left, Direction.Right);
        disabled.Enabled = false;
        var enabledOther = App("OtherEnabled", Direction.Up, Direction.Up, Direction.Up, Direction.Up);
        var c = new DirectionInputController();
        c.Configure(new ArrowDeckSettings());
        c.SetApplications(new[] { disabled, enabledOther });

        Press(c, 0x7B, T0); Release(c, 0x7B, T0.AddMilliseconds(20));
        // First W (Up) matches EnabledOther prefix [Up].
        var first = Press(c, DirectionKeyMap.VkW, T0.AddMilliseconds(50));
        Release(c, DirectionKeyMap.VkW, T0.AddMilliseconds(80));
        Assert.Contains(first.Effects, e => e is BufferChangedEffect);
        Assert.Equal(InputSessionState.Listening, c.State);

        // Second S (Down) diverges from EnabledOther (needs Up) and belongs to DisabledApp only -> NoMatch, never launches DisabledApp.
        var second = Press(c, DirectionKeyMap.VkS, T0.AddMilliseconds(150));
        Assert.Contains(second.Effects, e => e is InvalidSequenceEffect);
        Assert.DoesNotContain(second.Effects, e => e is SequenceMatchedEffect);
        Assert.Equal(InputSessionState.Listening, second.State);
    }

    [Fact]
    public void InjectedKeyboardEvents_AreNeverProcessedOrSuppressed_EvenInListening()
    {
        var c = CreateController(out _);
        // Injected F12 in Idle -> ignored completely.
        var injF12 = Press(c, 0x7B, T0, injected: true);
        Assert.False(injF12.Suppress);
        Assert.Empty(injF12.Effects);
        Assert.Equal(InputSessionState.Idle, c.State);

        // Enter Listening physically.
        Press(c, 0x7B, T0.AddSeconds(1));
        // Injected WASD in Listening -> ignored (not appended, not suppressed, matching not triggered).
        foreach (var vk in new[] { DirectionKeyMap.VkW, DirectionKeyMap.VkS, DirectionKeyMap.VkA, DirectionKeyMap.VkD })
        {
            var r = Press(c, vk, T0.AddSeconds(2), injected: true);
            Assert.False(r.Suppress);
            Assert.Empty(r.Buffer);
            Assert.Empty(r.Effects);
            Release(c, vk, T0.AddSeconds(2.1), injected: true);
        }

        // Injected Esc also ignored.
        var injEsc = Press(c, 0x1B, T0.AddSeconds(3), injected: true);
        Assert.False(injEsc.Suppress);
        Assert.Equal(InputSessionState.Listening, c.State);
    }

    [Fact]
    public void ModifierStateTracker_UpdatesCtrlAltShiftWinCorrectlyAndIgnoresInjected()
    {
        var m = new ModifierStateTracker();
        m.Feed(0xA2, true, false); // LCtrl down
        Assert.True(m.Ctrl);
        m.Feed(0xA2, true, true);  // injected LCtrl up should be ignored
        m.Feed(0xA2, false, true); // injected release ignored
        Assert.True(m.Ctrl);
        m.Feed(0xA2, false, false);
        Assert.False(m.Ctrl);

        m.Feed(0x5B, true, false);
        Assert.True(m.Win);
        m.Feed(0x12, true, false);
        Assert.True(m.Alt);
        m.Feed(0xA0, true, false);
        Assert.True(m.Shift);
    }
}
