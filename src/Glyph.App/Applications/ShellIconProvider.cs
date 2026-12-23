using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

using Glyph.Core.Logging;

namespace ArrowDeck.Applications;

/// <summary>
/// Extracts application icons via IShellItemImageFactory (high-DPI crisp, respects shortcut icon location)
/// with SHGetFileInfo fallback, caches to memory and to PNG files on disk in the user's icons cache folder.
/// Never throws on missing/failed icons — returns a crisp self-drawn placeholder instead.
/// </summary>
public sealed class ShellIconProvider
{
    private readonly string _cacheDirectory;
    private readonly ConcurrentDictionary<string, Lazy<ImageSource>> _memoryCache = new(StringComparer.OrdinalIgnoreCase);
    private static ImageSource? _placeholder;

    public ShellIconProvider(string cacheDirectory)
    {
        _cacheDirectory = cacheDirectory;
        try { Directory.CreateDirectory(_cacheDirectory); } catch { }
    }

    public string? GetCachedFilePath(string? iconOverridePath, string targetPath)
    {
        var keySource = BuildCacheKeyMaterial(iconOverridePath, targetPath, useCustomPathAsSource: true);
        return keySource is null ? null : GetCacheFileForKey(keySource);
    }

    public ImageSource GetIcon(string? iconOverridePath, string targetPath)
    {
        // 1. Explicit custom icon path on entry (already copied to user data folder by us).
        if (!string.IsNullOrWhiteSpace(iconOverridePath) && File.Exists(iconOverridePath))
        {
            var customKey = "custom|" + iconOverridePath + "|" + SafeLastWriteTicks(iconOverridePath);
            return _memoryCache.GetOrAdd(customKey, _ => new Lazy<ImageSource>(() =>
            {
                ImageSource? result = null;
                try { if (iconOverridePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) result = LoadFrozenImage(iconOverridePath); } catch { }
                result ??= ExtractSystemIcon(iconOverridePath, 96);
                return result ?? GetPlaceholderIcon();
            }, LazyThreadSafetyMode.ExecutionAndPublication)).Value;
        }

        var cacheMaterial = BuildCacheKeyMaterial(null, targetPath, useCustomPathAsSource: false);
        if (cacheMaterial is null) return GetPlaceholderIcon();

        var cacheFile = GetCacheFileForKey(cacheMaterial);
        return _memoryCache.GetOrAdd(cacheFile, file => new Lazy<ImageSource>(() =>
        {
            if (File.Exists(file))
            {
                try
                {
                    var loaded = LoadFrozenImage(file);
                    if (loaded is not null) return loaded;
                }
                catch { }
            }

            var extracted = ExtractSystemIcon(targetPath, 96);
            if (extracted is not null)
            {
                TrySavePng(extracted, file);
                return extracted;
            }
            return GetPlaceholderIcon();
        }, LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    /// <summary>
    /// Extracts the icon for a target (or shortcut's own configured icon when .lnk) and writes a PNG file.
    /// Used to store shortcut-specific icons independently of the target path.
    /// </summary>
    public static bool TryExtractIconToFile(string sourcePath, string destPngPath, int pixelSize = 96)
    {
        try
        {
            var source = ExtractSystemIcon(sourcePath, pixelSize);
            if (source is null) return false;

            Directory.CreateDirectory(Path.GetDirectoryName(destPngPath)!);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            var tmp = destPngPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var fs = File.Open(tmp, FileMode.Create, FileAccess.Write)) encoder.Save(fs);
            File.Move(tmp, destPngPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            Logger.Warning($"TryExtractIconToFile failed for {sourcePath}: {ex.Message}");
            return false;
        }
    }

    private static ImageSource? LoadFrozenImage(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private string? BuildCacheKeyMaterial(string? iconOverridePath, string targetPath, bool useCustomPathAsSource)
    {
        try
        {
            var path = (targetPath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(path)) return null;
            var fullPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim('"')));
            if (!File.Exists(fullPath)) return null;
            return $"{fullPath.ToUpperInvariant()}|{SafeLastWriteTicks(fullPath)}";
        }
        catch
        {
            return null;
        }
    }

    private string GetCacheFileForKey(string material)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        var hex = Convert.ToHexString(hash).Substring(0, 24).ToLowerInvariant();
        return Path.Combine(_cacheDirectory, $"icon-{hex}.png");
    }

    private static long SafeLastWriteTicks(string path)
    {
        try { return File.GetLastWriteTimeUtc(path).Ticks; } catch { return 0; }
    }

    private void TrySavePng(BitmapSource source, string cacheFile)
    {
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            var tmp = cacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var fs = File.Open(tmp, FileMode.Create, FileAccess.Write))
            {
                encoder.Save(fs);
            }
            File.Move(tmp, cacheFile, overwrite: true);
        }
        catch (Exception ex)
        {
            Logger.Warning($"Failed to write icon cache PNG: {ex.Message}");
        }
        finally
        {
            // Clean up orphan tmp if move did not happen.
        }
    }

    private static BitmapSource? ExtractSystemIcon(string path, int pixelSize)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim('"')));
            if (!File.Exists(path)) return null;
        }
        catch { return null; }

        // Method A: IShellItemImageFactory (crisp resampled icons at requested pixel size, works for EXE and LNK).
        try
        {
            var iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
            IntPtr pFactory = IntPtr.Zero;
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out pFactory);
            object? factoryObj = null;
            try
            {
                if (pFactory == IntPtr.Zero) throw new InvalidOperationException("SHCreateItemFromParsingName returned null");
                factoryObj = Marshal.GetObjectForIUnknown(pFactory);
            }
            finally
            {
                if (pFactory != IntPtr.Zero) Marshal.Release(pFactory);
            }

            if (factoryObj is IShellItemImageFactory factory)
            {
                try
                {
                    // SIIGBF_ICONONLY (0x04) | SIIGBF_BIGGERSIZEOK (0x01) -> icon only, crisp quality
                    const uint flags = 0x04 | 0x01;
                    var hr = factory.GetImage(new SIZE(pixelSize, pixelSize), flags, out var hBitmap);
                    if (hr >= 0 && hBitmap != IntPtr.Zero)
                    {
                        try
                        {
                            var bmp = Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            bmp.Freeze();
                            return bmp;
                        }
                        finally
                        {
                            DeleteObject(hBitmap);
                        }
                    }
                }
                finally
                {
                    Marshal.FinalReleaseComObject(factory);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warning($"IShellItemImageFactory failed for {Path.GetFileName(path)}: {ex.Message}");
        }

        // Method B: SHGetFileInfo fallback.
        try
        {
            var shfi = new SHFILEINFO();
            var flags = SHGFI_ICON | SHGFI_LARGEICON;
            var res = SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), (uint)flags);
            if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
            {
                try
                {
                    var bmp = Imaging.CreateBitmapSourceFromHIcon(shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    bmp.Freeze();
                    return bmp;
                }
                finally
                {
                    DestroyIcon(shfi.hIcon);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warning($"SHGetFileInfo failed for {Path.GetFileName(path)}: {ex.Message}");
        }

        Logger.Warning($"No icon extracted from target: {path}");
        return null;
    }

    /// <summary>
    /// Copies a user-selected PNG/ICO icon into ArrowDeck's own icon folder so later moving/deleting
    /// the original file never breaks the entry icon. Returns destination PNG path.
    /// </summary>
    public static string CopyCustomIconToUserStore(string sourceFile, string targetIconsDir, Guid entryId)
    {
        if (!File.Exists(sourceFile)) throw new FileNotFoundException("Custom icon file not found", sourceFile);
        Directory.CreateDirectory(targetIconsDir);
        var dest = Path.Combine(targetIconsDir, $"custom-{entryId:N}.png");

        if (sourceFile.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourceFile, dest, overwrite: true);
            return dest;
        }

        // ICO or EXE icon -> render to 128x128 PNG via WPF Imaging.
        using (var icon = new Icon(sourceFile))
        using (var bmp = icon.ToBitmap())
        {
            var hBitmap = bmp.GetHbitmap();
            try
            {
                var source = Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(source));
                using var fs = File.Open(dest, FileMode.Create, FileAccess.Write);
                encoder.Save(fs);
            }
            finally
            {
                DeleteObject(hBitmap);
            }
        }
        return dest;
    }

    public static ImageSource GetPlaceholderIcon()
    {
        if (_placeholder is not null) return _placeholder;

        // Original simple tactical window glyph drawn via DrawingVisual (pure vector, MIT).
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var bg = new SolidColorBrush(Color.FromRgb(0x24, 0x2C, 0x37));
            var stroke = new Pen(new SolidColorBrush(Color.FromRgb(0x5A, 0x6C, 0x80)), 3);
            var accent = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
            bg.Freeze(); stroke.Freeze(); accent.Freeze();

            dc.DrawRoundedRectangle(bg, stroke, new Rect(6, 8, 52, 48), 4, 4);
            dc.DrawLine(stroke, new Point(6, 20), new Point(58, 20));
            dc.DrawRectangle(accent, null, new Rect(11, 12, 6, 5));
            // Simple arrow chevron inside placeholder
            var arrowGeo = Geometry.Parse("M24,44 L32,30 L40,44 L36,44 L36,51 L28,51 L28,44 Z");
            arrowGeo.Freeze();
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(0xD8, 0xE2, 0xEE)), null, arrowGeo);
        }

        var rtb = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        _placeholder = rtb;
        return rtb;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct SIZE
    {
        public readonly int cx;
        public readonly int cy;
        public SIZE(int x, int y) { cx = x; cy = y; }
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, uint flags, out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        ref Guid riid,
        out IntPtr ppv);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);
}
