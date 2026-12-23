using System.IO;
using System.Windows.Media;

namespace ArrowDeck.UI.Common;

/// <summary>
/// Original geometric block-arrow geometry authored for ArrowDeck in a 100x100 coordinate space.
/// NOT traced from game assets or Wiki SVG paths. Licensed under MIT with this project.
/// Direction mapping: W=Up, A=Left, S=Down, D=Right.
/// </summary>
public static class DirectionGlyphs
{
    public const string UpPath = "M50,8 L90,48 L66,48 L66,92 L34,92 L34,48 L10,48 Z";
    public const string DownPath = "M50,92 L90,52 L66,52 L66,8 L34,8 L34,52 L10,52 Z";
    public const string LeftPath = "M8,50 L48,10 L48,34 L92,34 L92,66 L48,66 L48,90 Z";
    public const string RightPath = "M92,50 L52,10 L52,34 L8,34 L8,66 L52,66 L52,90 Z";

    private static readonly Geometry UpGeo = Parse(UpPath);
    private static readonly Geometry LeftGeo = Parse(LeftPath);
    private static readonly Geometry DownGeo = Parse(DownPath);
    private static readonly Geometry RightGeo = Parse(RightPath);

    static DirectionGlyphs()
    {
        UpGeo.Freeze();
        LeftGeo.Freeze();
        DownGeo.Freeze();
        RightGeo.Freeze();
    }

    public static Geometry GetGeometry(ArrowDeck.Core.Direction direction) => direction switch
    {
        ArrowDeck.Core.Direction.Up => UpGeo,
        ArrowDeck.Core.Direction.Left => LeftGeo,
        ArrowDeck.Core.Direction.Down => DownGeo,
        ArrowDeck.Core.Direction.Right => RightGeo,
        _ => UpGeo
    };

    private static Geometry Parse(string pathData)
    {
        var g = Geometry.Parse(pathData);
        g.Freeze();
        return g;
    }
}

/// <summary>
/// Optional user-supplied local SVG arrows placed in the user's own config directory.
/// Not bundled with the app. Requires all 4 files to be present to activate so the HUD never mixes sets.
/// </summary>
public static class ArrowDeckArrowSource
{
    private static Dictionary<ArrowDeck.Core.Direction, string>? _customPaths;

    public static bool IsUsingCustomSvg => _customPaths is not null;
    public static string? CustomDirectory { get; private set; }

    public static bool Initialize(string? customDirectory)
    {
        CustomDirectory = customDirectory;
        _customPaths = null;

        if (string.IsNullOrWhiteSpace(customDirectory) || !Directory.Exists(customDirectory))
        {
            return false;
        }

        var map = new Dictionary<ArrowDeck.Core.Direction, string>
        {
            [ArrowDeck.Core.Direction.Up] = Path.Combine(customDirectory, "Up.svg"),
            [ArrowDeck.Core.Direction.Left] = Path.Combine(customDirectory, "Left.svg"),
            [ArrowDeck.Core.Direction.Down] = Path.Combine(customDirectory, "Down.svg"),
            [ArrowDeck.Core.Direction.Right] = Path.Combine(customDirectory, "Right.svg")
        };

        if (map.Values.All(p => File.Exists(p) && new FileInfo(p).Length > 0))
        {
            _customPaths = map;
            return true;
        }

        return false;
    }

    public static string? GetSvgSourceString(ArrowDeck.Core.Direction direction)
    {
        if (_customPaths is not null && _customPaths.TryGetValue(direction, out var p))
        {
            return new Uri(p, UriKind.Absolute).AbsoluteUri;
        }
        return null;
    }
}
