using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Input;
using ArrowDeck.Localization;
using Glyph.App;
using Glyph.App.Tray;
using Xunit;

namespace ArrowDeck.WinTests;

public class PauseAndTrayTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 25, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Adapter_ResetModifierState_ClearsHeldCtrlSoActivationWorksAgain()
    {
        var controller = new DirectionInputController();
        controller.Configure(new ArrowDeckSettings { ActivationKey = "F12" });
        var adapter = new KeyboardHookAdapter(controller);

        // Hold physical Left Ctrl (0xA2) without releasing it, then simulate hook teardown.
        adapter.FeedHookEvent(0xA2, true, 0, T0);
        adapter.ResetModifierState();

        // F12 with Ctrl still "held" in stale tracker would NOT enter Listening; after reset it must.
        var f12 = adapter.FeedHookEvent(0x7B, true, 0, T0.AddMilliseconds(500));
        Assert.True(f12.Suppress);
        Assert.Equal(InputSessionState.Listening, controller.State);
        controller.ResetTracking();
    }

    [Fact]
    public void HostPause_UnhooksKeyboardAndMouse_StopsSuppressionAcrossSettingsChange_AndResumesCleanly()
    {
        StaRunner.Run(() =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "arrowdeck-host-pause-tests", Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                var repo = new ApplicationRepository(dir);
                var s = repo.GetSettings();
                s.ActivationKey = "MouseX2";
                s.HudMode = HudModes.AlwaysVisible;
                s.HudVisible = true;
                Assert.True(repo.SaveSettings(s));
                Assert.True(repo.AddApplication(new ApplicationEntry
                {
                    Name = "TestApp",
                    TargetPath = @"C:\Windows\notepad.exe",
                    Enabled = true,
                    Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left, Direction.Right }
                }, out _).Success);

                using var host = new ArrowDeckHost(repo);
                try
                {
                    host.Start();
                    Assert.False(host.IsPaused);
                    Assert.True(host.IsHookRunning);
                    Assert.True(host.IsMouseHookRunning);

                    // Enter Listening via XButton2 (VK 0x06) and hold W down without keyup.
                    Assert.True(host.ProcessExternalKeyForTest(0x06, true, false).Suppress);
                    host.ProcessExternalKeyForTest(0x06, false, false);
                    Assert.True(host.IsListening);
                    Assert.True(host.ProcessExternalKeyForTest(DirectionKeyMap.VkW, true, false).Suppress);
                    Assert.Single(host.CurrentBuffer);

                    host.SetPaused(true);

                    Assert.True(host.IsPaused);
                    Assert.False(host.IsHookRunning);
                    Assert.False(host.IsMouseHookRunning);
                    Assert.False(host.IsListening);
                    Assert.Equal(InputSessionState.Idle, host.Controller.State);
                    Assert.Empty(host.CurrentBuffer);

                    // Even if a callback/test bridge feeds events during pause, nothing is suppressed or processed.
                    Assert.False(host.ProcessExternalKeyForTest(0x06, true, false).Suppress);
                    Assert.False(host.ProcessExternalKeyForTest(0x7B, true, false).Suppress);
                    Assert.False(host.ProcessExternalKeyForTest(DirectionKeyMap.VkW, true, false).Suppress);
                    Assert.False(host.ProcessExternalKeyForTest(DirectionKeyMap.VkW, false, false).Suppress);
                    Assert.Equal(InputSessionState.Idle, host.Controller.State);
                    Assert.Empty(host.CurrentBuffer);

                    host.SetListening(true);
                    Assert.False(host.IsListening);

                    // Changing settings (even switching activation key to another side button) while paused must NOT rehook.
                    var changed = repo.GetSettings();
                    changed.ActivationKey = "MouseX1";
                    host.ApplySettings(changed);
                    Assert.True(host.IsPaused);
                    Assert.False(host.IsHookRunning);
                    Assert.False(host.IsMouseHookRunning);
                    Assert.False(host.ProcessExternalKeyForTest(0x05, true, false).Suppress);

                    // Resume -> hooks reinstalled and match the new MouseX1 activation setting.
                    host.SetPaused(false);
                    Assert.False(host.IsPaused);
                    Assert.True(host.IsHookRunning);
                    Assert.True(host.IsMouseHookRunning);
                    Assert.Equal(InputSessionState.Idle, host.Controller.State);

                    // First X1 press after resume works normally (no stale suppressed keys).
                    Assert.True(host.ProcessExternalKeyForTest(0x05, true, false).Suppress);
                    host.ProcessExternalKeyForTest(0x05, false, false);
                    Assert.True(host.IsListening);

                    // W pressed now must append a direction (not be swallowed as stale auto-repeat from before pause).
                    var w = host.ProcessExternalKeyForTest(DirectionKeyMap.VkW, true, false);
                    Assert.True(w.Suppress);
                    Assert.Equal(new[] { Direction.Up }, w.Buffer);

                    host.SetPaused(true);
                    Assert.False(host.IsHookRunning);
                    Assert.False(host.IsMouseHookRunning);
                    Assert.False(host.IsListening);
                }
                finally
                {
                    host.Dispose();
                }

                Assert.False(host.IsHookRunning);
                Assert.False(host.IsMouseHookRunning);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        });
    }

    [Fact]
    public void TrayMenu_PauseItem_TogglesLabelDisablesInputTogglesAndInvokesCallback()
    {
        StaRunner.Run(() =>
        {
            var window = new TrayMenuWindow();
            try
            {
                var loc = Localizer.Instance;
                var pauseCount = 0;
                window.TogglePauseAction = () => pauseCount++;

                window.UpdateState(hudVisible: true, isListening: false, startupEnabled: false, isPaused: false);
                Assert.False(window.IsPausedForTesting);
                Assert.Equal(loc.Get("TrayPause"), window.PauseLabelTextForTesting);
                Assert.True(window.ListeningItemEnabledForTesting);
                Assert.True(window.HudItemEnabledForTesting);

                window.PerformPauseToggle();
                Assert.Equal(1, pauseCount);

                window.UpdateState(hudVisible: true, isListening: false, startupEnabled: false, isPaused: true);
                Assert.True(window.IsPausedForTesting);
                Assert.Equal(loc.Get("TrayResume"), window.PauseLabelTextForTesting);
                Assert.False(window.ListeningItemEnabledForTesting);
                Assert.False(window.HudItemEnabledForTesting);

                window.PerformPauseToggle();
                Assert.Equal(2, pauseCount);
            }
            finally
            {
                window.ForceClose();
            }
        });
    }

    [Fact]
    public void Localization_RemovesAboutAssetSection_KeepsExactKeyParity_AndDefinesPauseStrings()
    {
        var asm = typeof(Localizer).Assembly;
        var zh = LoadEmbeddedJson(asm, "Localization.Strings.zh-CN.json");
        var en = LoadEmbeddedJson(asm, "Localization.Strings.en-US.json");

        Assert.True(zh.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(en.Keys),
            "Strings.zhCN.json and Strings.enUS.json must have identical key sets");

        Assert.DoesNotContain("AboutAssetsTitle", zh.Keys);
        Assert.DoesNotContain("AboutAssetsText", zh.Keys);
        Assert.DoesNotContain("BtnOpenAssetsDoc", zh.Keys);
        Assert.DoesNotContain("AboutAssetsTitle", en.Keys);
        Assert.DoesNotContain("AboutAssetsText", en.Keys);
        Assert.DoesNotContain("BtnOpenAssetsDoc", en.Keys);

        Assert.Equal("暂停", zh["TrayPause"]);
        Assert.Equal("恢复", zh["TrayResume"]);
        Assert.Equal("Pause", en["TrayPause"]);
        Assert.Equal("Resume", en["TrayResume"]);
        Assert.Equal("ArrowDeck（已暂停）", zh["TrayPausedToolTip"]);
        Assert.Equal("ArrowDeck (Paused)", en["TrayPausedToolTip"]);

        foreach (var key in new[] { "TrayPausedBalloonTitle", "TrayPausedBalloonText", "HookStatusPaused", "MouseHookStatusPaused" })
        {
            Assert.False(string.IsNullOrWhiteSpace(zh[key]), $"zh missing {key}");
            Assert.False(string.IsNullOrWhiteSpace(en[key]), $"en missing {key}");
        }
    }

    private static Dictionary<string, string> LoadEmbeddedJson(Assembly asm, string logicalName)
    {
        var name = asm.GetManifestResourceNames().First(n => n.EndsWith(logicalName, StringComparison.OrdinalIgnoreCase));
        using var stream = asm.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
