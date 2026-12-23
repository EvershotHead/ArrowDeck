using System.Runtime.InteropServices;

using Glyph.Win32.Interop;

namespace Glyph.Win32.Hooks;

/// <summary>
/// Low-level mouse hook (WH_MOUSE_LL) dedicated to mouse side buttons XButton1 / XButton2.
/// - Filters injected mouse events (LLMHF_INJECTED / LLMHF_LOWER_IL_INJECTED).
/// - Only raises XButtonDown/XButtonUp for side buttons; normal left/right/middle clicks are never raised and never swallowed.
/// - Fails open on exceptions so mouse clicks always keep working for the user.
/// - Emits virtual key codes VK_XBUTTON1 (0x05) and VK_XBUTTON2 (0x06) so the existing
///   DirectionInputController can treat side buttons just like any single activation key.
/// </summary>
public sealed class MouseHook : IDisposable
{
    public const int WH_MOUSE_LL = 14;

    public const int WM_XBUTTONDOWN = 0x020B;
    public const int WM_XBUTTONUP = 0x020C;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_RBUTTONUP = 0x0205;

    public const uint LLMHF_INJECTED = 0x00000001;
    public const uint LLMHF_LOWER_IL_INJECTED = 0x00000002;

    public const int VK_XBUTTON1 = 0x05;
    public const int VK_XBUTTON2 = 0x06;

    private readonly LowLevelMouseProc _proc;
    private IntPtr _hookHandle;
    private bool _disposed;

    public event EventHandler<MouseHookEventArgs>? XButtonDown;
    public event EventHandler<MouseHookEventArgs>? XButtonUp;

    public MouseHook()
    {
        _proc = HookCallback;
    }

    public bool IsRunning => _hookHandle != IntPtr.Zero;

    public void Start()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(MouseHook));
        if (_hookHandle != IntPtr.Zero) return;

        var module = NativeMethods.GetModuleHandle(null);
        var handle = SetWindowsHookEx(WH_MOUSE_LL, _proc, module, 0);
        if (handle == IntPtr.Zero)
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        _hookHandle = handle;
    }

    public void Stop()
    {
        if (_hookHandle == IntPtr.Zero) return;
        var handle = _hookHandle;
        _hookHandle = IntPtr.Zero;
        try { UnhookWindowsHookEx(handle); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        XButtonDown = null;
        XButtonUp = null;
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Pure decoder for low-level mouse hook messages. Exposed internally/public for unit testing without OS injection.
    /// Returns true only for non-injected XButton1/XButton2 down/up events and maps them to VK_XBUTTON1 (0x05) / VK_XBUTTON2 (0x06).
    /// </summary>
    public static bool TryDecodeMouseEvent(int message, uint mouseData, uint flags, out int vkCode, out bool isDown)
    {
        vkCode = 0;
        isDown = false;

        if ((flags & (LLMHF_INJECTED | LLMHF_LOWER_IL_INJECTED)) != 0) return false;

        if (message != WM_XBUTTONDOWN && message != WM_XBUTTONUP) return false;

        var xButton = (mouseData >> 16) & 0xFFFF;
        if (xButton == 1) vkCode = VK_XBUTTON1;
        else if (xButton == 2) vkCode = VK_XBUTTON2;
        else return false;

        isDown = message == WM_XBUTTONDOWN;
        return true;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _hookHandle != IntPtr.Zero)
        {
            try
            {
                var message = wParam.ToInt32();
                var data = Marshal.PtrToStructure<MsLlHookStruct>(lParam);
                if (TryDecodeMouseEvent(message, data.mouseData, data.flags, out var vk, out var isDown))
                {
                    var args = new MouseHookEventArgs(vk, (int)((data.mouseData >> 16) & 0xFFFF), data.flags);
                    var handler = isDown ? XButtonDown : XButtonUp;
                    handler?.Invoke(this, args);
                    if (args.Suppress) return new IntPtr(1);
                }
            }
            catch
            {
                // Fail-open: never block mouse input on exceptions.
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsLlHookStruct
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
}

public sealed class MouseHookEventArgs : EventArgs
{
    public MouseHookEventArgs(int vkCode, int xButtonIndex, uint flags)
    {
        VkCode = vkCode;
        XButtonIndex = xButtonIndex;
        Flags = flags;
    }

    public int VkCode { get; }
    public int XButtonIndex { get; }
    public uint Flags { get; }
    public bool Suppress { get; set; }
}
