namespace ArrowDeck.Core;

/// <summary>
/// Parses and validates the single activation key (default F12; supports keyboard keys and mouse side buttons XButton1/XButton2).
/// Reserved keys (W/A/S/D, Esc, Backspace, Space and Ctrl/Alt/Shift/Win modifiers) cannot be activation keys
/// so they never conflict with direction input, cancel/undo controls or normal typing.
/// Mouse side buttons use virtual key codes 0x05 (XButton1, Back) and 0x06 (XButton2, Forward).
/// </summary>
public static class ActivationKeyHelper
{
    public const string DefaultActivationKeyName = "F12";
    public const int DefaultActivationVk = 0x7B; // VK_F12

    public const int VkXButton1 = 0x05;
    public const int VkXButton2 = 0x06;

    private const int VkEscape = 0x1B;
    private const int VkBackspace = 0x08;
    private const int VkSpace = 0x20;

    public static bool IsMouseSideButtonVk(int vk) => vk is VkXButton1 or VkXButton2;

    public static bool IsAllowedActivationVk(int vk)
    {
        if (vk <= 0 || vk > 0xFE) return false;
        if (DirectionKeyMap.IsDirectionKey(vk)) return false; // W / A / S / D
        if (vk == VkEscape || vk == VkBackspace || vk == VkSpace) return false;

        // Left/right/middle mouse buttons are standard UI clicks and must not become global activation hooks.
        if (vk == 0x01 || vk == 0x02 || vk == 0x04) return false;

        // Reject Ctrl / Shift / Alt / Win and their left/right variants.
        if (vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x5B || vk == 0x5C) return false;
        if (vk >= 0xA0 && vk <= 0xA5) return false;

        return true;
    }

    public static bool TryParse(string? text, out int vkCode)
    {
        vkCode = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var t = text.Trim();

        // Mouse side button names and friendly aliases (canonical storage: MouseX1 / MouseX2).
        if (IsMouseX1Name(t))
        {
            vkCode = VkXButton1;
            return true;
        }
        if (IsMouseX2Name(t))
        {
            vkCode = VkXButton2;
            return true;
        }

        if (t.StartsWith("VK_", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(t.Substring(3), System.Globalization.NumberStyles.HexNumber, null, out var hexVk) &&
            IsAllowedActivationVk(hexVk))
        {
            vkCode = hexVk;
            return true;
        }

        if (t.Length >= 2 && (t[0] == 'F' || t[0] == 'f') &&
            int.TryParse(t.Substring(1), out var fn) && fn is >= 1 and <= 24)
        {
            vkCode = 0x70 + (fn - 1);
            return IsAllowedActivationVk(vkCode);
        }

        if (t.Length == 1)
        {
            var ch = char.ToUpperInvariant(t[0]);
            if (ch is >= 'A' and <= 'Z' || ch is >= '0' and <= '9')
            {
                vkCode = (int)ch;
                return IsAllowedActivationVk(vkCode);
            }
        }

        var named = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Tab"] = 0x09,
            ["CapsLock"] = 0x14,
            ["Caps"] = 0x14,
            ["Enter"] = 0x0D,
            ["Return"] = 0x0D,
            ["Pause"] = 0x13,
            ["PrintScreen"] = 0x2C,
            ["Print"] = 0x2C,
            ["PrtSc"] = 0x2C,
            ["ScrollLock"] = 0x91,
            ["Scroll"] = 0x91,
            ["Insert"] = 0x2D,
            ["Ins"] = 0x2D,
            ["Delete"] = 0x2E,
            ["Del"] = 0x2E,
            ["Home"] = 0x24,
            ["End"] = 0x23,
            ["PageUp"] = 0x21,
            ["PgUp"] = 0x21,
            ["PageDown"] = 0x22,
            ["PgDn"] = 0x22,
            ["Left"] = 0x25,
            ["Up"] = 0x26,
            ["Right"] = 0x27,
            ["Down"] = 0x28,
        };

        if (named.TryGetValue(t, out var namedVk) && IsAllowedActivationVk(namedVk))
        {
            vkCode = namedVk;
            return true;
        }

        return false;
    }

    public static string ToDisplayName(int vkCode)
    {
        if (vkCode == VkXButton1) return "MouseX1";
        if (vkCode == VkXButton2) return "MouseX2";

        if (vkCode is >= 0x70 and <= 0x87)
        {
            return "F" + (vkCode - 0x70 + 1);
        }

        if (vkCode is >= 0x41 and <= 0x5A || vkCode is >= 0x30 and <= 0x39)
        {
            return ((char)vkCode).ToString();
        }

        return vkCode switch
        {
            0x09 => "Tab",
            0x14 => "CapsLock",
            0x0D => "Enter",
            0x13 => "Pause",
            0x2C => "PrintScreen",
            0x91 => "ScrollLock",
            0x2D => "Insert",
            0x2E => "Delete",
            0x24 => "Home",
            0x23 => "End",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            _ => $"VK_0x{vkCode:X2}"
        };
    }

    public static int ResolveActivationVkOrDefault(string? name) =>
        TryParse(name, out var vk) ? vk : DefaultActivationVk;

    public static string NormalizeName(string? name) =>
        TryParse(name, out var vk) ? ToDisplayName(vk) : DefaultActivationKeyName;

    private static bool IsMouseX1Name(string t) =>
        string.Equals(t, "MouseX1", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "XButton1", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "XButton 1", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "X1", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "鼠标侧键1", StringComparison.Ordinal) ||
        string.Equals(t, "鼠标侧键 1", StringComparison.Ordinal) ||
        string.Equals(t, "后退侧键", StringComparison.Ordinal);

    private static bool IsMouseX2Name(string t) =>
        string.Equals(t, "MouseX2", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "XButton2", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "XButton 2", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "X2", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(t, "鼠标侧键2", StringComparison.Ordinal) ||
        string.Equals(t, "鼠标侧键 2", StringComparison.Ordinal) ||
        string.Equals(t, "前进侧键", StringComparison.Ordinal);
}
