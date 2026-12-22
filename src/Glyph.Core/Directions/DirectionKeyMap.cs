namespace ArrowDeck.Core;

/// <summary>
/// Single source of truth for physical key ↔ Direction mapping.
/// W → Up, A → Left, S → Down, D → Right.
/// Physical arrow keys, number keys, other letters and Ctrl/Alt combinations are NEVER sequence symbols.
/// </summary>
public static class DirectionKeyMap
{
    public const int VkA = 0x41;
    public const int VkS = 0x53;
    public const int VkD = 0x44;
    public const int VkW = 0x57;

    public static readonly IReadOnlyList<Direction> AllDirections = new[]
    {
        Direction.Up,
        Direction.Left,
        Direction.Down,
        Direction.Right
    };

    public static bool TryFromVirtualKey(int vkCode, out Direction direction)
    {
        switch (vkCode)
        {
            case VkW:
                direction = Direction.Up;
                return true;
            case VkA:
                direction = Direction.Left;
                return true;
            case VkS:
                direction = Direction.Down;
                return true;
            case VkD:
                direction = Direction.Right;
                return true;
            default:
                direction = default;
                return false;
        }
    }

    public static bool IsDirectionKey(int vkCode) => TryFromVirtualKey(vkCode, out _);

    public static int ToVirtualKey(Direction direction) => direction switch
    {
        Direction.Up => VkW,
        Direction.Left => VkA,
        Direction.Down => VkS,
        Direction.Right => VkD,
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
    };

    public static string ToStorageName(Direction direction) => direction switch
    {
        Direction.Up => "Up",
        Direction.Left => "Left",
        Direction.Down => "Down",
        Direction.Right => "Right",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
    };

    public static bool TryFromStorageName(string? name, out Direction direction)
    {
        if (string.Equals(name, "Up", StringComparison.OrdinalIgnoreCase)) { direction = Direction.Up; return true; }
        if (string.Equals(name, "Left", StringComparison.OrdinalIgnoreCase)) { direction = Direction.Left; return true; }
        if (string.Equals(name, "Down", StringComparison.OrdinalIgnoreCase)) { direction = Direction.Down; return true; }
        if (string.Equals(name, "Right", StringComparison.OrdinalIgnoreCase)) { direction = Direction.Right; return true; }
        direction = default;
        return false;
    }
}
