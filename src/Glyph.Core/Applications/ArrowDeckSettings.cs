using System.Text.Json.Serialization;

namespace ArrowDeck.Core.Applications;

public static class HudModes
{
    public const string AlwaysVisible = "AlwaysVisible";
    public const string OnInvoke = "OnInvoke";
}

public static class AppThemePresets
{
    public const string TacticalDark = "TacticalDark";
    public const string MidnightBlue = "MidnightBlue";
    public const string HighContrast = "HighContrast";
}

public static class SupportedLanguages
{
    public const string ZhCn = "zh-CN";
    public const string EnUs = "en-US";
}

public sealed class ArrowDeckSettings
{
    [JsonPropertyName("activationKey")]
    public string ActivationKey { get; set; } = ActivationKeyHelper.DefaultActivationKeyName;

    [JsonPropertyName("startWithWindows")]
    public bool StartWithWindows { get; set; } = false;

    [JsonPropertyName("hudVisible")]
    public bool HudVisible { get; set; } = true;

    [JsonPropertyName("hudMode")]
    public string HudMode { get; set; } = HudModes.AlwaysVisible;

    [JsonPropertyName("hudScreen")]
    public int HudScreen { get; set; } = 0;

    [JsonPropertyName("hudAnchor")]
    public string HudAnchor { get; set; } = "RightCenter";

    [JsonPropertyName("hudOffsetX")]
    public double HudOffsetX { get; set; } = 24.0;

    [JsonPropertyName("hudOffsetY")]
    public double HudOffsetY { get; set; } = 0.0;

    [JsonPropertyName("hudOpacity")]
    public double HudOpacity { get; set; } = 0.92;

    [JsonPropertyName("inputTimeoutMs")]
    public int InputTimeoutMs { get; set; } = 1200;

    [JsonPropertyName("showInputFeedback")]
    public bool ShowInputFeedback { get; set; } = true;

    [JsonPropertyName("language")]
    public string Language { get; set; } = SupportedLanguages.ZhCn;

    [JsonPropertyName("topmost")]
    public bool Topmost { get; set; } = true;

    [JsonPropertyName("hudScale")]
    public double HudScale { get; set; } = 1.0;

    [JsonPropertyName("rowHeight")]
    public double RowHeight { get; set; } = 38.0;

    [JsonPropertyName("rowSpacing")]
    public double RowSpacing { get; set; } = 2.0;

    [JsonPropertyName("appIconSize")]
    public double AppIconSize { get; set; } = 24.0;

    [JsonPropertyName("nameFontSize")]
    public double NameFontSize { get; set; } = 13.5;

    [JsonPropertyName("arrowSize")]
    public double ArrowSize { get; set; } = 24.0;

    [JsonPropertyName("showHeader")]
    public bool ShowHeader { get; set; } = true;

    [JsonPropertyName("showStatusBar")]
    public bool ShowStatusBar { get; set; } = true;

    [JsonPropertyName("successFeedbackMs")]
    public int SuccessFeedbackMs { get; set; } = 850;

    [JsonPropertyName("errorFeedbackMs")]
    public int ErrorFeedbackMs { get; set; } = 900;

    [JsonPropertyName("autoExitOnSuccess")]
    public bool AutoExitOnSuccess { get; set; } = true;

    [JsonPropertyName("themePreset")]
    public string ThemePreset { get; set; } = AppThemePresets.TacticalDark;

    [JsonPropertyName("hasShownInitialGui")]
    public bool HasShownInitialGui { get; set; } = false;

    public ArrowDeckSettings Clone() => (ArrowDeckSettings)MemberwiseClone();

    /// <summary>
    /// Clamps numeric ranges and normalizes enum-like strings so corrupt/hand-edited values never break UI.
    /// </summary>
    public void Normalize()
    {
        ActivationKey = ActivationKeyHelper.NormalizeName(ActivationKey);

        if (!string.Equals(HudMode, HudModes.AlwaysVisible, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(HudMode, HudModes.OnInvoke, StringComparison.OrdinalIgnoreCase))
        {
            HudMode = HudModes.AlwaysVisible;
        }
        else
        {
            HudMode = string.Equals(HudMode, HudModes.OnInvoke, StringComparison.OrdinalIgnoreCase)
                ? HudModes.OnInvoke : HudModes.AlwaysVisible;
        }

        HudScreen = Math.Max(0, HudScreen);
        HudAnchor = NormalizeAnchor(HudAnchor);
        HudOffsetX = Clamp(HudOffsetX, -2000, 2000, 24);
        HudOffsetY = Clamp(HudOffsetY, -2000, 2000, 0);
        HudOpacity = Clamp(HudOpacity, 0.2, 1.0, 0.92);
        InputTimeoutMs = (int)Clamp(InputTimeoutMs, 200, 15000, 1200);
        SuccessFeedbackMs = (int)Clamp(SuccessFeedbackMs, 100, 5000, 850);
        ErrorFeedbackMs = (int)Clamp(ErrorFeedbackMs, 100, 5000, 900);
        Language = string.Equals(Language, SupportedLanguages.EnUs, StringComparison.OrdinalIgnoreCase)
            ? SupportedLanguages.EnUs : SupportedLanguages.ZhCn;
        HudScale = Clamp(HudScale, 0.6, 2.0, 1.0);
        RowHeight = Clamp(RowHeight, 28, 72, 38);
        RowSpacing = Clamp(RowSpacing, 0, 24, 2);
        AppIconSize = Clamp(AppIconSize, 16, 48, 24);
        NameFontSize = Clamp(NameFontSize, 10, 24, 13.5);
        ArrowSize = Clamp(ArrowSize, 16, 40, 24);

        if (!string.Equals(ThemePreset, AppThemePresets.MidnightBlue, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(ThemePreset, AppThemePresets.HighContrast, StringComparison.OrdinalIgnoreCase))
        {
            ThemePreset = AppThemePresets.TacticalDark;
        }
        else if (string.Equals(ThemePreset, AppThemePresets.MidnightBlue, StringComparison.OrdinalIgnoreCase))
        {
            ThemePreset = AppThemePresets.MidnightBlue;
        }
        else
        {
            ThemePreset = AppThemePresets.HighContrast;
        }
    }

    public static string NormalizeAnchor(string? anchor)
    {
        var a = (anchor ?? string.Empty).Replace("_", string.Empty).Replace(" ", string.Empty);
        return a.ToLowerInvariant() switch
        {
            "lefttop" or "topleft" => "LeftTop",
            "leftcenter" or "centerleft" or "left" => "LeftCenter",
            "leftbottom" or "bottomleft" => "LeftBottom",
            "righttop" or "topright" => "RightTop",
            "rightbottom" or "bottomright" => "RightBottom",
            _ => "RightCenter"
        };
    }

    private static double Clamp(double value, double min, double max, double fallback)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return fallback;
        return Math.Min(max, Math.Max(min, value));
    }
}
