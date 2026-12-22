using System.Diagnostics;
using System.IO;

using ArrowDeck.Core.Applications;
using Glyph.Core.Logging;

namespace ArrowDeck.Applications;

public enum LaunchErrorCode
{
    None = 0,
    PathEmpty,
    TargetNotFound,
    StartReturnedNull,
    StartException
}

public sealed record LaunchResult(bool Success, LaunchErrorCode ErrorCode, string? Detail, int? ProcessId, string? ResolvedWorkingDirectory)
{
    public static LaunchResult Ok(int? pid, string? cwd) => new(true, LaunchErrorCode.None, null, pid, cwd);
    public static LaunchResult Fail(LaunchErrorCode code, string? detail = null) => new(false, code, detail, null, null);
}

/// <summary>
/// Safe application launcher:
/// - ProcessStartInfo with separate FileName and Arguments (never concatenates a full shell command string).
/// - EXE uses UseShellExecute=false; .lnk and URI targets use UseShellExecute=true.
/// - WorkingDirectory validated and falls back to target folder instead of throwing on stale directories.
/// - Never elevates (no runas verb) and never hides the launched app's window.
/// - Returns structured result for HUD feedback and logs.
/// </summary>
public static class ApplicationLauncher
{
    public static LaunchResult Launch(ApplicationEntry entry)
    {
        if (entry is null) return LaunchResult.Fail(LaunchErrorCode.PathEmpty);

        try
        {
            var rawTarget = (entry.TargetPath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(rawTarget))
            {
                Logger.Warning($"Launch failed: '{entry.Name}' has empty target path");
                return LaunchResult.Fail(LaunchErrorCode.PathEmpty);
            }

            rawTarget = Environment.ExpandEnvironmentVariables(rawTarget.Trim('"'));

            // URI scheme target (e.g. ms-settings:, https://...)
            if (IsUriSchemeTarget(rawTarget))
            {
                var uriPsi = new ProcessStartInfo
                {
                    FileName = rawTarget,
                    Arguments = Environment.ExpandEnvironmentVariables(entry.Arguments ?? string.Empty),
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Normal
                };
                var uriProc = Process.Start(uriPsi);
                if (uriProc is null) return LaunchResult.Fail(LaunchErrorCode.StartReturnedNull, rawTarget);
                var pid = SafePid(uriProc);
                uriProc.Dispose();
                Logger.Info($"Launched URI target '{entry.Name}': {rawTarget}");
                return LaunchResult.Ok(pid, null);
            }

            var fullPath = Path.GetFullPath(rawTarget);
            if (!File.Exists(fullPath))
            {
                Logger.Warning($"Launch failed: target file does not exist for '{entry.Name}': {fullPath}");
                return LaunchResult.Fail(LaunchErrorCode.TargetNotFound, fullPath);
            }

            var ext = Path.GetExtension(fullPath).ToLowerInvariant();
            bool useShellExecute = ext != ".exe"; // EXE direct CreateProcess; .lnk / scripts / other shell targets via ShellExecute

            string? workingDir = ResolveWorkingDirectory(entry.WorkingDirectory, fullPath);
            var arguments = Environment.ExpandEnvironmentVariables(entry.Arguments ?? string.Empty);

            var psi = new ProcessStartInfo
            {
                FileName = fullPath,
                Arguments = arguments,
                UseShellExecute = useShellExecute,
                WorkingDirectory = workingDir ?? string.Empty,
                WindowStyle = ProcessWindowStyle.Normal,
                ErrorDialog = false
            };

            Logger.Info($"Launching '{entry.Name}': target='{fullPath}', args='{arguments}', cwd='{workingDir}', shellExecute={useShellExecute}");

            Process? proc;
            try
            {
                proc = Process.Start(psi);
            }
            catch (Exception ex)
            {
                Logger.Error($"Process.Start threw for '{entry.Name}'", ex);
                return LaunchResult.Fail(LaunchErrorCode.StartException, ex.Message);
            }

            if (proc is null)
            {
                // ShellExecute on some document/lnk targets may return null when already handled by an existing process (DDE).
                if (useShellExecute)
                {
                    Logger.Info($"ShellExecute launched '{entry.Name}' (returned null Process, common for ShellExecute targets)");
                    return LaunchResult.Ok(null, workingDir);
                }
                return LaunchResult.Fail(LaunchErrorCode.StartReturnedNull, fullPath);
            }

            var processId = SafePid(proc);
            proc.Dispose();
            Logger.Info($"Application launched successfully: '{entry.Name}' (PID={processId?.ToString() ?? "?"})");
            return LaunchResult.Ok(processId, workingDir);
        }
        catch (Exception ex)
        {
            Logger.Error($"Unexpected error launching '{entry.Name}'", ex);
            return LaunchResult.Fail(LaunchErrorCode.StartException, ex.Message);
        }
    }

    private static string? ResolveWorkingDirectory(string? configuredWd, string fullTargetPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredWd))
        {
            var expanded = Environment.ExpandEnvironmentVariables(configuredWd.Trim().Trim('"'));
            try
            {
                if (Directory.Exists(expanded)) return Path.GetFullPath(expanded);
            }
            catch { }

            Logger.Info($"Configured working directory '{expanded}' does not exist; falling back to target directory");
        }

        var targetDir = Path.GetDirectoryName(fullTargetPath);
        return !string.IsNullOrWhiteSpace(targetDir) && Directory.Exists(targetDir) ? targetDir : null;
    }

    private static bool IsUriSchemeTarget(string raw)
    {
        if (raw.Length < 3) return false;
        if (raw.Length >= 2 && char.IsLetter(raw[0]) && raw[1] == ':') return false; // drive letter C:\ or C:foo
        int colon = raw.IndexOf(':');
        if (colon <= 1) return false;
        if (!char.IsLetter(raw[0])) return false;
        for (int i = 1; i < colon; i++)
        {
            var c = raw[i];
            if (!(char.IsLetterOrDigit(c) || c is '+' or '-' or '.')) return false;
        }
        return true;
    }

    private static int? SafePid(Process proc)
    {
        try { return proc.Id; } catch { return null; }
    }
}
