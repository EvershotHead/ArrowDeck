using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Input;
using Xunit;

namespace Glyph.Core.Tests;

public class MouseSideButtonActivationTests
{
    private const int X1 = 0x05;
    private const int X2 = 0x06;
    private static readonly DateTimeOffset T0 = new(2026, 12, 23, 13, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("MouseX1", X1)]
    [InlineData("MouseX2", X2)]
    [InlineData("XButton1", X1)]
    [InlineData("XButton2", X2)]
    [InlineData("xbutton1", X1)]
    [InlineData("鼠标侧键1", X1)]
    [InlineData("鼠标侧键 2", X2)]
    public void SideButtonNames_ParseToVirtualKeyCodes(string text, int expectedVk)
    {
        Assert.True(ActivationKeyHelper.TryParse(text, out var vk));
        Assert.Equal(expectedVk, vk);
        Assert.True(ActivationKeyHelper.IsAllowedActivationVk(vk));
        Assert.True(ActivationKeyHelper.IsMouseSideButtonVk(vk));
    }

    [Fact]
    public void SideButtonNames_RoundTripCanonicalNames()
    {
        Assert.Equal("MouseX1", ActivationKeyHelper.ToDisplayName(X1));
        Assert.Equal("MouseX2", ActivationKeyHelper.ToDisplayName(X2));
        Assert.Equal("MouseX1", ActivationKeyHelper.NormalizeName("xbutton1"));
        Assert.Equal("MouseX2", ActivationKeyHelper.NormalizeName("MouseX2"));
    }

    [Theory]
    [InlineData(0x01)] // left mouse button
    [InlineData(0x02)] // right mouse button
    [InlineData(0x04)] // middle mouse button
    public void StandardMouseButtons_AreNotAllowedAsActivationKey(int vk)
    {
        Assert.False(ActivationKeyHelper.IsAllowedActivationVk(vk));
        Assert.False(ActivationKeyHelper.IsMouseSideButtonVk(vk));
    }

    [Fact]
    public void SideButtonActivation_EntersListening_SwallowsUpAndDown_PreventsBrowserBack()
    {
        var c = new DirectionInputController();
        c.Configure(new ArrowDeckSettings { ActivationKey = "MouseX1" });
        c.SetApplications(new[] { App("TestApp", Direction.Up, Direction.Down, Direction.Left) });

        // Press X1 (Back button) in Idle -> enters Listening, suppressed (browser must not navigate Back).
        var down = c.ProcessKey(DirectionKeyEvent.Down(X1, T0));
        Assert.True(down.Suppress);
        Assert.Equal(InputSessionState.Listening, down.State);
        Assert.Single(down.Effects.OfType<SessionStartedEffect>());

        // Release X1 -> keyup also suppressed.
        var up = c.ProcessKey(DirectionKeyEvent.Up(X1, T0.AddMilliseconds(30)));
        Assert.True(up.Suppress);

        // X2 (Forward) while Listening: not activation key, not WASD -> passes through and does NOT append.
        var x2Down = c.ProcessKey(DirectionKeyEvent.Down(X2, T0.AddMilliseconds(100)));
        Assert.False(x2Down.Suppress);
        Assert.Empty(x2Down.Buffer);
        c.ProcessKey(DirectionKeyEvent.Up(X2, T0.AddMilliseconds(130)));

        // Sequence U D L on X1 activation still matches and launches.
        c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkW, T0.AddMilliseconds(200)));
        c.ProcessKey(DirectionKeyEvent.Up(DirectionKeyMap.VkW, T0.AddMilliseconds(230)));
        c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkS, T0.AddMilliseconds(300)));
        c.ProcessKey(DirectionKeyEvent.Up(DirectionKeyMap.VkS, T0.AddMilliseconds(330)));
        var last = c.ProcessKey(DirectionKeyEvent.Down(DirectionKeyMap.VkA, T0.AddMilliseconds(400)));
        Assert.True(last.Suppress);
        Assert.Contains(last.Effects, e => e is SequenceMatchedEffect m && m.Entry.Name == "TestApp");
        Assert.Equal(InputSessionState.Idle, c.State);

        // Re-press X1 to toggle Listening off: a held repeat does NOT toggle off, a fresh press after release does.
        var toggleOn = c.ProcessKey(DirectionKeyEvent.Down(X1, T0.AddMilliseconds(500)));
        Assert.True(toggleOn.Suppress);
        Assert.Equal(InputSessionState.Listening, toggleOn.State);

        // Duplicate down without up (held button) must not toggle off unexpectedly.
        var heldRepeat = c.ProcessKey(DirectionKeyEvent.Down(X1, T0.AddMilliseconds(550)));
        Assert.True(heldRepeat.Suppress);
        Assert.Equal(InputSessionState.Listening, heldRepeat.State);

        // Physical release then a fresh press toggles off.
        Assert.True(c.ProcessKey(DirectionKeyEvent.Up(X1, T0.AddMilliseconds(570))).Suppress);
        var toggleOff = c.ProcessKey(DirectionKeyEvent.Down(X1, T0.AddMilliseconds(600)));
        Assert.True(toggleOff.Suppress);
        Assert.Equal(InputSessionState.Idle, toggleOff.State);
        Assert.Equal(SessionEndReason.ToggleKey, toggleOff.Effects.OfType<SessionEndedEffect>().Single().Reason);
        Assert.True(c.ProcessKey(DirectionKeyEvent.Up(X1, T0.AddMilliseconds(630))).Suppress);
    }

    [Fact]
    public void InjectedSideButtonEvents_AreIgnoredInBothIdleAndListening()
    {
        var c = new DirectionInputController();
        c.Configure(new ArrowDeckSettings { ActivationKey = "MouseX2" });

        var inj = c.ProcessKey(DirectionKeyEvent.Down(X2, T0, injected: true));
        Assert.False(inj.Suppress);
        Assert.Equal(InputSessionState.Idle, c.State);

        c.EnterListening(T0.AddMilliseconds(100));
        var injEscLike = c.ProcessKey(DirectionKeyEvent.Down(X2, T0.AddMilliseconds(200), injected: true));
        Assert.False(injEscLike.Suppress);
        Assert.Equal(InputSessionState.Listening, c.State);
    }

    [Fact]
    public void MouseX1ActivationKey_PersistsInConfigAndNormalizes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "arrowdeck-mx-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repo = new ApplicationRepository(dir);
            var s = repo.GetSettings();
            s.ActivationKey = "xbutton2";
            Assert.True(repo.SaveSettings(s));

            var reloaded = new ApplicationRepository(dir).GetSettings();
            Assert.Equal("MouseX2", reloaded.ActivationKey);
            Assert.Equal(ActivationKeyHelper.VkXButton2, ActivationKeyHelper.ResolveActivationVkOrDefault(reloaded.ActivationKey));

            // Writing invalid mouse key (middle button text) rejected.
            var bad = reloaded.Clone();
            bad.ActivationKey = "W";
            Assert.False(repo.SaveSettings(bad));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static ApplicationEntry App(string name, params Direction[] seq) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        TargetPath = @"C:\a.exe",
        Enabled = true,
        Sequence = seq.ToList()
    };
}
