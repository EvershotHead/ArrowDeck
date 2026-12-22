using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Glyph.Core.Logging;

namespace Glyph.App.Startup;

/// <summary>
/// Per-user Run-at-Windows-sign-in registration for ArrowDeck.
/// Uses its own "ArrowDeck" value name and never touches a "Glyph" value on the machine.
/// </summary>
public static class StartupManager
{
    private const string RunRegKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    public const string ValueName = "ArrowDeck";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegKey, false);
            if (key is null) return false;
            var val = key.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(val);
        }
        catch (Exception ex)
        {
            Logger.Warning($"StartupManager.IsEnabled failed: {ex.Message}");
            return false;
        }
    }

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegKey, true) ?? Registry.CurrentUser.CreateSubKey(RunRegKey);
            if (key is null)
            {
                Logger.Warning("StartupManager: could not open/create HKCU Run key");
                return false;
            }

            if (enabled)
            {
                var exe = GetCurrentExePath();
                if (string.IsNullOrWhiteSpace(exe))
                {
                    Logger.Warning("StartupManager: could not determine current executable path");
                    return false;
                }
                key.SetValue(ValueName, $"\"{exe}\"", RegistryValueKind.String);
                Logger.Info($"StartupManager: enabled auto-start for {exe}");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                Logger.Info("StartupManager: disabled auto-start");
            }
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("StartupManager.SetEnabled failed", ex);
            return false;
        }
    }

    public static string? GetCurrentExePath()
    {
        try
        {
            var env = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            {
                return Path.GetFullPath(env);
            }

            using var proc = Process.GetCurrentProcess();
            var main = proc.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(main) && File.Exists(main))
            {
                return Path.GetFullPath(main);
            }

            return null;
        }
        catch (Exception ex)
        {
            Logger.Warning($"StartupManager.GetCurrentExePath failed: {ex.Message}");
            return null;
        }
    }
}
