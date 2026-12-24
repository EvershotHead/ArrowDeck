using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Input;
using Xunit;

namespace Glyph.Core.Tests;

public class InputResetTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 25, 1, 0, 0, TimeSpan.Zero);

    private static DirectionInputController CreateController(string activationKey = "F12")
    {
        var c = new DirectionInputController();
        c.Configure(new ArrowDeckSettings { ActivationKey = activationKey });
        c.SetApplications(new[]
        {
            new ApplicationEntry
            {
                Name = "TestApp",
                TargetPath = @"C:\Windows\notepad.exe",
                Enabled = true,
                Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left, Direction.Right }
            }
        });
        return c;
    }

    [Fact]
    public void ResetTracking_DuringListening_EndsSessionClearsBufferAndSuppressedKeys()
    {
        var c = CreateController("F12");

        // F12 down enters Listening and marks F12 as suppressed-down; press W and hold it (no keyup).
        Assert.True(c.ProcessKey(DirectionKeyEvent.Down(0x7B, T0)).Suppress);
        Assert.True(c.ProcessKey(DirectionKeyEvent.Up(0x7B, T0.AddMilliseconds(20))).Suppress);
        Assert.True(c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkW, T0.AddMilliseconds(50))).Suppress);
        Assert.Equal(InputSessionState.Listening, c.State);
        Assert.Single(c.CurrentBuffer);

        var reset = c.ResetTracking(SessionEndReason.ExternalStop);
        Assert.False(reset.Suppress);
        Assert.Equal(InputSessionState.Idle, reset.State);
        Assert.Empty(reset.Buffer);
        Assert.Single(reset.Effects.OfType<SessionEndedEffect>());

        // A keyup arriving for a key held across the unhook interval must NOT be swallowed.
        Assert.False(c.ProcessKey(DirectionKeyEvent.Up(DirectionKeyMap.VkW, T0.AddSeconds(1))).Suppress);

        // Re-enter Listening and press W again: it must be treated as a fresh direction (not a stale auto-repeat).
        Assert.True(c.ProcessKey(DirectionKeyEvent.Down(0x7B, T0.AddSeconds(2))).Suppress);
        var w = c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkW, T0.AddSeconds(2.1)));
        Assert.True(w.Suppress);
        Assert.Equal(new[] { Direction.Up }, w.Buffer);
    }

    [Fact]
    public void ResetTracking_WhenAlreadyIdle_ClearsDownKeysWithoutEmittingSessionEffects()
    {
        var c = CreateController("MouseX2");

        // Press W in Idle and hold it without keyup -> sits in _downKeys.
        var wIdle = c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkW, T0));
        Assert.False(wIdle.Suppress);
        Assert.Empty(wIdle.Effects);

        var reset = c.ResetTracking();
        Assert.False(reset.Suppress);
        Assert.Equal(InputSessionState.Idle, reset.State);
        Assert.Empty(reset.Effects);

        // Enter Listening via side button VK_XBUTTON2 (0x06) and verify W is not stuck as a repeat.
        Assert.True(c.ProcessKey(DirectionKeyEvent.Down(0x06, T0.AddSeconds(1))).Suppress);
        var wListening = c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkW, T0.AddSeconds(1.1)));
        Assert.True(wListening.Suppress);
        Assert.Equal(new[] { Direction.Up }, wListening.Buffer);
    }
}
