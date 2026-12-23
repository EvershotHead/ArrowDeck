namespace ArrowDeck.Core;

/// <summary>
/// Central location for ArrowDeck per-user files. Never reads or writes Glyph's own
/// %APPDATA%\Glyph directory. Supports ARROWDECK_CONFIG_DIR override for tests and dev runs.
/// </summary>
public static class AppPaths
{
    public const string OverrideDirectoryEnvironmentVariable = "ARROWDECK_CONFIG_DIR";
    public const string ProductFolderName = "ArrowDeck";

    public static string ConfigDirectory
    {
        get
        {
            var overrideDir = Environment.GetEnvironmentVariable(OverrideDirectoryEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(overrideDir))
            {
                return Path.GetFullPath(overrideDir.Trim());
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                ProductFolderName);
        }
    }

    public static string ConfigPath => Path.Combine(ConfigDirectory, "config.json");
    public static string LogDirectory => Path.Combine(ConfigDirectory, "logs");
    public static string IconsDirectory => Path.Combine(ConfigDirectory, "icons");
    public static string CustomArrowsDirectory => Path.Combine(ConfigDirectory, "arrows");
}
