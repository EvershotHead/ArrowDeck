using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ArrowDeck.Applications;

public sealed class ShortcutInfo
{
    public string TargetPath { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public string IconLocation { get; set; } = string.Empty;
    public int IconIndex { get; set; }
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// Reads and writes Windows .lnk Shell Link data via the official Windows Script Host
/// Shell object (WScript.Shell / IWshShell3) using standard IDispatch reflection.
/// No hand-marshaled v-tables and no extra NuGet dependencies.
/// </summary>
public static class ShellLinkReader
{
    public static bool TryRead(string lnkPath, out ShortcutInfo info, out string? error)
    {
        info = new ShortcutInfo();
        error = null;

        if (string.IsNullOrWhiteSpace(lnkPath) || !File.Exists(lnkPath))
        {
            error = $"Shortcut file not found: {lnkPath}";
            return false;
        }

        object? shell = null;
        object? shortcut = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
            shell = Activator.CreateInstance(shellType)!;

            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                binder: null,
                target: shell,
                args: new object[] { Path.GetFullPath(lnkPath) },
                culture: CultureInfo.InvariantCulture)!;

            var scType = shortcut.GetType();

            info.TargetPath = Convert.ToString(GetProperty(scType, shortcut, "TargetPath"), CultureInfo.InvariantCulture) ?? string.Empty;
            info.Arguments = Convert.ToString(GetProperty(scType, shortcut, "Arguments"), CultureInfo.InvariantCulture) ?? string.Empty;
            info.WorkingDirectory = Convert.ToString(GetProperty(scType, shortcut, "WorkingDirectory"), CultureInfo.InvariantCulture) ?? string.Empty;
            info.Description = Convert.ToString(GetProperty(scType, shortcut, "Description"), CultureInfo.InvariantCulture) ?? string.Empty;

            var rawIcon = Convert.ToString(GetProperty(scType, shortcut, "IconLocation"), CultureInfo.InvariantCulture) ?? string.Empty;
            ParseIconLocation(rawIcon, out var iconPath, out var iconIndex);
            info.IconLocation = iconPath;
            info.IconIndex = iconIndex;

            info.TargetPath = Environment.ExpandEnvironmentVariables(info.TargetPath.Trim().Trim('"'));
            info.WorkingDirectory = Environment.ExpandEnvironmentVariables(info.WorkingDirectory.Trim());

            if (string.IsNullOrWhiteSpace(info.WorkingDirectory) && !string.IsNullOrWhiteSpace(info.TargetPath))
            {
                info.WorkingDirectory = Path.GetDirectoryName(info.TargetPath) ?? string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(info.TargetPath) && !Path.IsPathRooted(info.TargetPath))
            {
                var lnkDir = Path.GetDirectoryName(lnkPath);
                if (!string.IsNullOrEmpty(lnkDir)) info.TargetPath = Path.GetFullPath(Path.Combine(lnkDir, info.TargetPath));
            }

            return true;
        }
        catch (Exception ex)
        {
            error = UnwrapException(ex).Message;
            return false;
        }
        finally
        {
            ReleaseCom(ref shortcut);
            ReleaseCom(ref shell);
        }
    }

    public static bool TryWrite(string lnkPath, ShortcutInfo info, out string? error)
    {
        error = null;
        object? shell = null;
        object? shortcut = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(lnkPath))!);

            var shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
            shell = Activator.CreateInstance(shellType)!;

            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                binder: null,
                target: shell,
                args: new object[] { Path.GetFullPath(lnkPath) },
                culture: CultureInfo.InvariantCulture)!;

            var scType = shortcut.GetType();
            SetProperty(scType, shortcut, "TargetPath", info.TargetPath ?? string.Empty);
            SetProperty(scType, shortcut, "Arguments", info.Arguments ?? string.Empty);
            SetProperty(scType, shortcut, "WorkingDirectory", info.WorkingDirectory ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(info.IconLocation))
            {
                var iconVal = info.IconIndex != 0 ? $"{info.IconLocation},{info.IconIndex}" : info.IconLocation;
                SetProperty(scType, shortcut, "IconLocation", iconVal);
            }
            if (!string.IsNullOrEmpty(info.Description))
            {
                SetProperty(scType, shortcut, "Description", info.Description);
            }

            scType.InvokeMember("Save", BindingFlags.InvokeMethod, binder: null, target: shortcut, args: Array.Empty<object>(), culture: CultureInfo.InvariantCulture);
            return File.Exists(lnkPath);
        }
        catch (Exception ex)
        {
            error = UnwrapException(ex).Message;
            return false;
        }
        finally
        {
            ReleaseCom(ref shortcut);
            ReleaseCom(ref shell);
        }
    }

    public static void ParseIconLocation(string? raw, out string iconPath, out int iconIndex)
    {
        iconPath = string.Empty;
        iconIndex = 0;
        if (string.IsNullOrWhiteSpace(raw)) return;

        var trimmed = raw.Trim().Trim('"');
        // WScript.Shell returns e.g. "C:\Windows\System32\shell32.dll,3" or with space ", 3"
        var lastComma = trimmed.LastIndexOf(',');
        if (lastComma > 0 && lastComma < trimmed.Length - 1)
        {
            var idxPart = trimmed.Substring(lastComma + 1).Trim();
            if (int.TryParse(idxPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx))
            {
                iconIndex = idx;
                iconPath = trimmed.Substring(0, lastComma).Trim().Trim('"');
                return;
            }
        }

        iconPath = trimmed;
    }

    private static object? GetProperty(Type type, object target, string name) =>
        type.InvokeMember(name, BindingFlags.GetProperty, binder: null, target: target, args: null, culture: CultureInfo.InvariantCulture);

    private static void SetProperty(Type type, object target, string name, object value) =>
        type.InvokeMember(name, BindingFlags.SetProperty, binder: null, target: target, args: new[] { value }, culture: CultureInfo.InvariantCulture);

    private static Exception UnwrapException(Exception ex) =>
        ex is TargetInvocationException tie && tie.InnerException is not null ? tie.InnerException : ex;

    private static void ReleaseCom(ref object? obj)
    {
        if (obj is null) return;
        try { if (Marshal.IsComObject(obj)) Marshal.FinalReleaseComObject(obj); } catch { }
        obj = null;
    }
}
