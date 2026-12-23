using System.Diagnostics;
using System.IO;

using ArrowDeck.Core.Applications;
using Glyph.Core.Logging;

namespace ArrowDeck.Applications;

public sealed class ApplicationDraft
{
    public string Name { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? IconPath { get; set; } // pre-copied custom/shortcut icon PNG if applicable
}

public sealed record StartMenuShortcutItem(string Name, string ShortcutPath, string ResolvedTargetPath);

/// <summary>
/// Inspects EXE / LNK files and scans Start Menu shortcuts for the application manager UI.
/// </summary>
public static class ApplicationDiscovery
{
    public static bool InspectTarget(string path, out ApplicationDraft draft, out string? error, string? iconCacheDirForShortcutIcon = null)
    {
        draft = new ApplicationDraft();
        error = null;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            error = path ?? string.Empty;
            return false;
        }

        path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
        var ext = Path.GetExtension(path).ToLowerInvariant();

        if (ext == ".lnk")
        {
            if (!ShellLinkReader.TryRead(path, out var sc, out var lnkError))
            {
                // Still allow adding the shortcut itself even if metadata partially unreadable.
                Logger.Warning($"Shortcut metadata partial for {path}: {lnkError}");
                draft.Name = CleanShortcutDisplayName(Path.GetFileNameWithoutExtension(path));
                draft.TargetPath = path;
                draft.WorkingDirectory = Path.GetDirectoryName(path);
                return true;
            }

            draft.Name = CleanShortcutDisplayName(Path.GetFileNameWithoutExtension(path));
            draft.Arguments = string.IsNullOrEmpty(sc.Arguments) ? null : sc.Arguments;
            draft.WorkingDirectory = string.IsNullOrWhiteSpace(sc.WorkingDirectory)
                ? Path.GetDirectoryName(sc.TargetPath)
                : sc.WorkingDirectory;

            // Prefer actual target path when available (so entry survives the .lnk file being moved/deleted),
            // but fall back to .lnk path for shell-namespace/UWP links that have no filesystem target.
            if (!string.IsNullOrWhiteSpace(sc.TargetPath) && File.Exists(sc.TargetPath))
            {
                draft.TargetPath = Path.GetFullPath(sc.TargetPath);
            }
            else
            {
                draft.TargetPath = path;
            }

            // If shortcut specifies its own custom IconLocation, extract the shortcut icon into user store PNG.
            if (!string.IsNullOrWhiteSpace(sc.IconLocation) && !string.IsNullOrWhiteSpace(iconCacheDirForShortcutIcon))
            {
                try
                {
                    Directory.CreateDirectory(iconCacheDirForShortcutIcon);
                    var destPng = Path.Combine(iconCacheDirForShortcutIcon, $"lnk-icon-{Guid.NewGuid():N}.png");
                    if (ShellIconProvider.TryExtractIconToFile(path, destPng, 96))
                    {
                        draft.IconPath = destPng;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning($"Shortcut icon pre-extraction failed: {ex.Message}");
                }
            }

            return true;
        }

        // EXE or other executable file.
        draft.Name = GetFileDisplayName(path);
        draft.TargetPath = path;
        draft.WorkingDirectory = Path.GetDirectoryName(path);
        draft.Arguments = null;
        draft.IconPath = null;
        return true;
    }

    public static string GetFileDisplayName(string exePath)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            var desc = info.FileDescription?.Trim();
            if (!string.IsNullOrWhiteSpace(desc) && desc.Length <= 64)
            {
                return desc;
            }
        }
        catch { }

        return Path.GetFileNameWithoutExtension(exePath);
    }

    public static string CleanShortcutDisplayName(string name)
    {
        // Remove common localized shortcut suffixes like " - 快捷方式" if present.
        var suffixes = new[] { " - 快捷方式", " - Shortcut" };
        foreach (var s in suffixes)
        {
            if (name.EndsWith(s, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(0, name.Length - s.Length).Trim();
            }
        }
        return name.Trim();
    }

    /// <summary>
    /// Scans user and all-users Start Menu directories for .lnk shortcuts (no admin rights, no WinRT needed).
    /// </summary>
    public static List<StartMenuShortcutItem> EnumerateStartMenuShortcuts()
    {
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), string.Empty), // user's Start Menu\Programs
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), string.Empty)
        };

        var results = new List<StartMenuShortcutItem>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)))
        {
            string[] files;
            try { files = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories); }
            catch { continue; }

            foreach (var file in files)
            {
                try
                {
                    var name = CleanShortcutDisplayName(Path.GetFileNameWithoutExtension(file));
                    if (LooksLikeNonLaunchableShortcut(name, file)) continue;

                    var resolvedTarget = string.Empty;
                    if (ShellLinkReader.TryRead(file, out var sc, out _))
                    {
                        resolvedTarget = sc.TargetPath;
                    }

                    // De-duplicate by resolved target path when both user and system menus list the same app.
                    var dedupeKey = string.IsNullOrWhiteSpace(resolvedTarget) ? file : resolvedTarget + "|" + name;
                    if (!seenTargets.Add(dedupeKey)) continue;

                    results.Add(new StartMenuShortcutItem(name, file, resolvedTarget));
                }
                catch { }
            }
        }

        return results.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static bool LooksLikeNonLaunchableShortcut(string name, string path)
    {
        var lowerName = name.ToLowerInvariant();
        string[] blockedWords = { "uninstall", "卸载", "readme", "read me", "说明", "manual", "帮助", "help", "website", "官网", "homepage" };
        foreach (var w in blockedWords)
        {
            if (lowerName.Contains(w, StringComparison.Ordinal)) return true;
        }

        // Skip documentation / text files disguised as shortcuts.
        try
        {
            if (ShellLinkReader.TryRead(path, out var sc, out _) && !string.IsNullOrWhiteSpace(sc.TargetPath))
            {
                var ext = Path.GetExtension(sc.TargetPath).ToLowerInvariant();
                if (ext is ".txt" or ".pdf" or ".html" or ".htm" or ".url" or ".chm" or ".md") return true;
            }
        }
        catch { }

        return false;
    }
}
