using System.Runtime.InteropServices;
using Glyph.Win32.Hooks;
using Xunit;

namespace ArrowDeck.WinTests;

public class MouseHookTests
{
    [Fact]
    public void TryDecodeMouseEvent_MapsXButtonsAndRejectsInjectedAndOtherButtons()
    {
        // XButton1 down/up
        Assert.True(MouseHook.TryDecodeMouseEvent(MouseHook.WM_XBUTTONDOWN, 1u << 16, 0, out var vk1, out var down1));
        Assert.Equal(MouseHook.VK_XBUTTON1, vk1);
        Assert.True(down1);

        Assert.True(MouseHook.TryDecodeMouseEvent(MouseHook.WM_XBUTTONUP, 1u << 16, 0, out vk1, out down1));
        Assert.Equal(MouseHook.VK_XBUTTON1, vk1);
        Assert.False(down1);

        // XButton2 down
        Assert.True(MouseHook.TryDecodeMouseEvent(MouseHook.WM_XBUTTONDOWN, 2u << 16, 0, out var vk2, out var down2));
        Assert.Equal(MouseHook.VK_XBUTTON2, vk2);
        Assert.True(down2);

        // Injected flags must be rejected so simulated clicks never trigger launcher or get swallowed by us
        Assert.False(MouseHook.TryDecodeMouseEvent(MouseHook.WM_XBUTTONDOWN, 1u << 16, MouseHook.LLMHF_INJECTED, out _, out _));
        Assert.False(MouseHook.TryDecodeMouseEvent(MouseHook.WM_XBUTTONDOWN, 1u << 16, MouseHook.LLMHF_LOWER_IL_INJECTED, out _, out _));

        // Left/right/middle clicks are NEVER raised by MouseHook
        Assert.False(MouseHook.TryDecodeMouseEvent(MouseHook.WM_LBUTTONDOWN, 0u, 0, out _, out _));
        Assert.False(MouseHook.TryDecodeMouseEvent(MouseHook.WM_RBUTTONDOWN, 0u, 0, out _, out _));
        Assert.False(MouseHook.TryDecodeMouseEvent(0x0207 /* WM_MBUTTONDOWN */, 0u, 0, out _, out _));

        // Invalid xButton index rejected
        Assert.False(MouseHook.TryDecodeMouseEvent(MouseHook.WM_XBUTTONDOWN, 3u << 16, 0, out _, out _));
    }

    [Fact]
    public void RealMouseHook_RegistersAndUnhooksCleanly_WithoutSendingOSMouseEvents()
    {
        // Only test hook registration/teardown; deliberately do NOT SendInput XButton clicks so
        // the user's browser/Explorer never receives a real Back/Forward command during tests.
        Exception? err = null;
        var t = new Thread(() =>
        {
            try
            {
                using var hook = new MouseHook();
                Assert.False(hook.IsRunning);
                hook.Start();
                Assert.True(hook.IsRunning);

                // Pump messages briefly so hook thread is healthy.
                PumpMessages(150);
                Assert.True(hook.IsRunning);

                hook.Stop();
                Assert.False(hook.IsRunning);

                // Restart works idempotently.
                hook.Start();
                Assert.True(hook.IsRunning);
            }
            catch (Exception ex) { err = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
        Assert.True(t.Join(TimeSpan.FromSeconds(15)));
        Assert.Null(err);
    }

    private static void PumpMessages(int ms)
    {
        var end = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < end)
        {
            while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1)) { TranslateMessage(ref m); DispatchMessage(ref m); }
            Thread.Sleep(10);
        }
    }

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

    [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG lpMsg);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref MSG lpMsg);
}
