using System.Runtime.InteropServices;

using Glyph.Win32.Interop;

namespace Glyph.Win32.Hooks;

/// <summary>
/// Low-level keyboard hook (WH_KEYBOARD_LL), hardened from upstream Glyph:
/// - Fails open on any subscriber/parse exception so keyboard input is never blocked by a crash.
/// - Filters LLKHF_INJECTED and LLKHF_LOWER_IL_INJECTED so software-simulated input never triggers or blocks keys.
/// - Idempotent Start/Stop/Dispose with IsRunning status.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private IntPtr _hookHandle;
    private bool _disposed;

    public event EventHandler<KeyboardHookEventArgs>? KeyDown;
    public event EventHandler<KeyboardHookEventArgs>? KeyUp;

    public KeyboardHook()
    {
        _proc = HookCallback;
    }

    public bool IsRunning => _hookHandle != IntPtr.Zero;

    public void Start()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(KeyboardHook));
        if (_hookHandle != IntPtr.Zero) return;

        var module = NativeMethods.GetModuleHandle(null);
        var handle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, module, 0);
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
        _hookHandle = IntPtr.Zero; // clear first so callbacks during teardown call next hook with handle
        try
        {
            NativeMethods.UnhookWindowsHookEx(handle);
        }
        catch
        {
            // Best-effort unhook; OS also unhooks when thread/process exits.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        KeyDown = null;
        KeyUp = null;
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _hookHandle != IntPtr.Zero)
        {
            try
            {
                var message = wParam.ToInt32();
                if (message == NativeMethods.WM_KEYDOWN || message == NativeMethods.WM_SYSKEYDOWN ||
                    message == NativeMethods.WM_KEYUP || message == NativeMethods.WM_SYSKEYUP)
                {
                    var data = Marshal.PtrToStructure<NativeMethods.KbdLlHookStruct>(lParam);

                    // Ignore software-injected keyboard events completely (pass them to next hook).
                    if ((data.flags & (NativeMethods.LLKHF_INJECTED | NativeMethods.LLKHF_LOWER_IL_INJECTED)) != 0)
                    {
                        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    var isDown = message == NativeMethods.WM_KEYDOWN || message == NativeMethods.WM_SYSKEYDOWN;
                    var args = new KeyboardHookEventArgs(data.vkCode, data.scanCode, data.flags);
                    var handler = isDown ? KeyDown : KeyUp;
                    handler?.Invoke(this, args);

                    if (args.Suppress)
                    {
                        return (IntPtr)1;
                    }
                }
            }
            catch
            {
                // Fail-open: never let an exception inside a hook subscriber swallow user keys.
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }
}

public sealed class KeyboardHookEventArgs : EventArgs
{
    public KeyboardHookEventArgs(int vkCode, int scanCode, int flags)
    {
        VkCode = vkCode;
        ScanCode = scanCode;
        Flags = flags;
    }

    public int VkCode { get; }
    public int ScanCode { get; }
    public int Flags { get; }
    public bool Suppress { get; set; }
}
