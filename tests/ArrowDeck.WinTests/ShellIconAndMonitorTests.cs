using System.IO;
using System.Windows.Media.Imaging;
using ArrowDeck.Applications;
using Glyph.Win32.Windowing;
using Xunit;

namespace ArrowDeck.WinTests;

internal static class StaRunner
{
    public static void Run(Action action)
    {
        Exception? captured = null;
        var t = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { captured = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
        if (!t.Join(TimeSpan.FromSeconds(30)))
            throw new TimeoutException("STA test thread timed out");
        if (captured is not null)
            throw new Xunit.Sdk.XunitException($"STA test failed: {captured}");
    }
}

public class ShellLinkReaderTests : IDisposable
{
    private readonly string _dir;

    public ShellLinkReaderTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "arrowdeck-lnk-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void Shortcut_WriteAndRead_RoundTripsTargetArgsCwdAndIcon()
    {
        var notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
        if (!File.Exists(notepad)) notepad = @"C:\Windows\notepad.exe";
        Assert.True(File.Exists(notepad));

        var lnkPath = Path.Combine(_dir, "My Notepad Shortcut.lnk");
        var iconLocation = Path.Combine(Environment.SystemDirectory, "shell32.dll");
        var original = new ShortcutInfo
        {
            TargetPath = notepad,
            Arguments = "/A \"hello world.txt\"",
            WorkingDirectory = _dir,
            IconLocation = iconLocation,
            IconIndex = 3,
            Description = "Test shortcut"
        };

        Assert.True(ShellLinkReader.TryWrite(lnkPath, original, out var writeErr), writeErr);
        Assert.True(File.Exists(lnkPath));

        Assert.True(ShellLinkReader.TryRead(lnkPath, out var read, out var readErr), readErr);
        Assert.Equal(notepad, read.TargetPath, ignoreCase: true);
        Assert.Equal("/A \"hello world.txt\"", read.Arguments);
        Assert.Equal(_dir, read.WorkingDirectory, ignoreCase: true);
        Assert.Contains("shell32.dll", read.IconLocation, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, read.IconIndex);
    }

    [Fact]
    public void Shortcut_MissingFile_ReturnsFalseWithoutThrowing()
    {
        Assert.False(ShellLinkReader.TryRead(Path.Combine(_dir, "missing.lnk"), out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}

public class ShellIconProviderTests
{
    [Fact]
    public void IconExtraction_ExtractsExeAndShortcutIcon_CachesToDiskAndMemory_AndFallbackOnMissing()
    {
        StaRunner.Run(() =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "arrowdeck-icon-tests", Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                var cacheDir = Path.Combine(dir, "icons");
                var provider = new ShellIconProvider(cacheDir);

                var notepad = @"C:\Windows\notepad.exe";
                Assert.True(File.Exists(notepad));

                var icon1 = provider.GetIcon(null, notepad);
                Assert.NotNull(icon1);
                Assert.True(icon1.Width > 0);
                Assert.True(icon1.IsFrozen); // frozen images are safe to share on UI threads

                // Disk PNG cache file was created.
                var cachedPngs = Directory.GetFiles(cacheDir, "icon-*.png");
                Assert.NotEmpty(cachedPngs);

                // Second call returns memory-cached instance (no EXE re-extraction).
                var icon2 = provider.GetIcon(null, notepad);
                Assert.Same(icon1, icon2);

                // Shortcut icon extraction.
                var lnk = Path.Combine(dir, "AppShortcut.lnk");
                Assert.True(ShellLinkReader.TryWrite(lnk, new ShortcutInfo { TargetPath = notepad, WorkingDirectory = dir }, out var lnkErr), lnkErr);
                var lnkIcon = provider.GetIcon(null, lnk);
                Assert.NotNull(lnkIcon);
                Assert.True(lnkIcon.Width > 0);

                // Missing file -> fallback placeholder icon, never throws.
                var missingIcon = provider.GetIcon(null, Path.Combine(dir, "missing-app-12345.exe"));
                Assert.NotNull(missingIcon);
                Assert.True(missingIcon.Width >= 32);

                // Custom icon copy to user store.
                var customPng = Path.Combine(dir, "source-icon.png");
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create((BitmapSource)lnkIcon));
                using (var fs = File.Open(customPng, FileMode.Create, FileAccess.Write)) encoder.Save(fs);

                var userIconDir = Path.Combine(dir, "user-custom-icons");
                var copied = ShellIconProvider.CopyCustomIconToUserStore(customPng, userIconDir, Guid.NewGuid());
                Assert.True(File.Exists(copied));
                Assert.StartsWith(userIconDir, copied);

                // Deleting original custom icon source must NOT break the copied icon.
                File.Delete(customPng);
                var customRendered = provider.GetIcon(copied, notepad);
                Assert.NotNull(customRendered);
                Assert.True(customRendered.Width > 0);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        });
    }
}

public class MonitorHelperTests
{
    [Fact]
    public void GetAllMonitors_ReturnsPrimaryFirstWithValidWorkAreas()
    {
        var monitors = MonitorHelper.GetAllMonitors();
        Assert.NotEmpty(monitors);
        Assert.True(monitors[0].IsPrimary, "First monitor should be the primary monitor");
        Assert.All(monitors, m =>
        {
            Assert.True(m.WorkArea.Width > 0 && m.WorkArea.Height > 0);
            Assert.True(m.WorkArea.Height <= m.Bounds.Height);
            Assert.True(m.WorkArea.Width <= m.Bounds.Width);
        });
    }
}
