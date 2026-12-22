using System.Threading;
using System.Runtime.InteropServices;
using ArrowDeck.Core;
using ArrowDeck.Input;
using Glyph.Win32.Hooks;
using Glyph.Win32.Interop;
using Xunit;

namespace ArrowDeck.WinTests;

public class KeyboardHookAdapterTests
{
    [Fact]
    public void Adapter_TranslatesModifierVkState_SoCtrlWChordIsNotDirection()
    {
        var controller = new DirectionInputController();
        controller.Configure(new ArrowDeck.Core.Applications.ArrowDeckSettings { ActivationKey = "F12" });
        controller.SetApplications(new[] { new ArrowDeck.Core.Applications.ApplicationEntry
        {
            Name = "Chrome", TargetPath = @"C:\c.exe", Enabled = true,
            Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left, Direction.Right }
        } });

        var adapter = new KeyboardHookAdapter(controller);
        var t = DateTimeOffset.UtcNow;

        // Press F12 via flags=0 (non-injected).
        Assert.True(adapter.FeedHookEvent(0x7B, true, 0, t).Suppress);
        adapter.FeedHookEvent(0x7B, false, 0, t.AddMilliseconds(20));

        // Press physical Ctrl (VK_LCONTROL = 0xA2).
        adapter.FeedHookEvent(0xA2, true, 0, t.AddMilliseconds(50));

        // Now W with Ctrl held -> adapter computes Ctrl=true -> controller passes through without appending.
        var ctrlW = adapter.FeedHookEvent(DirectionKeyMap.VkW, true, 0, t.AddMilliseconds(100));
        Assert.False(ctrlW.Suppress);
        Assert.Empty(controller.CurrentBuffer);

        adapter.FeedHookEvent(DirectionKeyMap.VkW, false, 0, t.AddMilliseconds(120));
        adapter.FeedHookEvent(0xA2, false, 0, t.AddMilliseconds(140)); // release Ctrl

        // Now plain W -> direction Up, suppressed.
        var w = adapter.FeedHookEvent(DirectionKeyMap.VkW, true, 0, t.AddMilliseconds(200));
        Assert.True(w.Suppress);
        Assert.Equal(new[] { Direction.Up }, controller.CurrentBuffer);
    }

    [Fact]
    public void Adapter_IgnoresInjectedFlags_EvenIfKeyboardHookDidNotFilter()
    {
        var controller = new DirectionInputController();
        controller.Configure(new ArrowDeck.Core.Applications.ArrowDeckSettings { ActivationKey = "F12" });
        var adapter = new KeyboardHookAdapter(controller);

        var flags = NativeMethods.LLKHF_INJECTED;
        Assert.False(adapter.FeedHookEvent(0x7B, true, flags, DateTimeOffset.UtcNow).Suppress);
        Assert.Equal(InputSessionState.Idle, controller.State);
    }
}

public class Win32KeyboardHookLifecycleTests
{
    // Runs WH_KEYBOARD_LL on a dedicated STA thread with a real Win32 message loop.
    // Sends ONLY harmless F24 key via SendInput (injected) and verifies our hook filters LLKHF_INJECTED at OS level.
    [Fact]
    public void RealWin32Hook_RegistersFiltersInjectedEvents_AndUnhooksCleanly()
    {
        Exception? threadException = null;
        var observed = new List<string>();
        string assertContext = "";
        int nonInjectedObservedInPhase1 = -1;

        var thread = new Thread(() =>
        {
            try
            {
                using var hook = new KeyboardHook();
                hook.KeyDown += (_, e) => { lock (observed) observed.Add($"DOWN vk=0x{e.VkCode:X2} flags=0x{e.Flags:X2}"); };
                hook.KeyUp += (_, e) => { lock (observed) observed.Add($"UP vk=0x{e.VkCode:X2} flags=0x{e.Flags:X2}"); };
                hook.Start();
                Assert.True(hook.IsRunning);

                // Drain initial messages before observing.
                PumpMessages(150);
                lock (observed) observed.Clear();

                uint sent1 = SendF24Injected();
                PumpMessages(400);

                lock (observed)
                {
                    // Do not assume the physical user/remote operator isn't typing other keys concurrently:
                    // assert specifically that our injected F24 (0x87) produced zero hook callbacks while
                    // SendInput confirmed both events were injected into the OS input stream.
                    var f24Events = observed.Where(s => s.Contains("vk=0x87")).ToList();
                    assertContext = $"phase1 sent={sent1}, allObserved=[{string.Join("; ", observed)}]";
                    Assert.True(sent1 == 2 && f24Events.Count == 0, assertContext);
                    nonInjectedObservedInPhase1 = observed.Count;
                }

                hook.Stop();
                Assert.False(hook.IsRunning);
                lock (observed) observed.Clear();

                uint sent2 = SendF24Injected();
                PumpMessages(200);
                lock (observed)
                {
                    assertContext = $"phase2 sent={sent2}, observed=[{string.Join("; ", observed)}]";
                    Assert.True(observed.Count == 0, assertContext);
                }
            }
            catch (Exception ex)
            {
                threadException = new Exception($"ctx={assertContext} | {ex.Message}", ex);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.True(thread.Join(10000), "Hook lifecycle test thread timed out");
        Assert.Null(threadException);
    }

    private static void PumpMessages(int durationMs)
    {
        var end = Environment.TickCount64 + durationMs;
        while (Environment.TickCount64 < end)
        {
            while (PeekMessage(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }
            Thread.Sleep(10);
        }
    }

    private static uint SendF24Injected()
    {
        const int VK_F24 = 0x87;
        var inputs = new NativeMethods.INPUT[2];
        inputs[0].type = NativeMethods.INPUT_KEYBOARD;
        inputs[0].U.ki.wVk = (ushort)VK_F24;
        inputs[1].type = NativeMethods.INPUT_KEYBOARD;
        inputs[1].U.ki.wVk = (ushort)VK_F24;
        inputs[1].U.ki.dwFlags = NativeMethods.KEYEVENTF_KEYUP;

        // Allow injected events through the test process's SendInput on this thread only:
        // WH_KEYBOARD_LL flags SendInput as LLKHF_INJECTED regardless of dwExtraInfo.
        return NativeMethods.SendInput(2, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private const uint PM_REMOVE = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("user32.dll")]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);
}
