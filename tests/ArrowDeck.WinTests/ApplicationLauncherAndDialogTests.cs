using System.Diagnostics;
using System.IO;
using System.Windows;
using ArrowDeck.Applications;
using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using Xunit;

using WpfApplication = System.Windows.Application;

namespace ArrowDeck.WinTests;

public class ApplicationLauncherTests : IDisposable
{
    private readonly string _dir;

    public ApplicationLauncherTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "arrowdeck-launcher-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static string CmdExe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");

    [Fact]
    public void ExeLaunch_UsesSeparatedArgumentsAndWorkingDirectory_AndStartsRealProcess()
    {
        Assert.True(File.Exists(CmdExe));
        var subDir = Path.Combine(_dir, "working dir with spaces");
        Directory.CreateDirectory(subDir);
        var markerFile = Path.Combine(_dir, "out.txt");
        var cwdFile = Path.Combine(_dir, "cwd.txt");

        var entry = new ApplicationEntry
        {
            Name = "TestCmd",
            TargetPath = CmdExe,
            // Single quotes not expanded by cmd, use safe path via short 8.3 or forward slashes? cmd supports quotes:
            Arguments = $"/c echo launched> \"{markerFile}\" && cd> \"{cwdFile}\"",
            WorkingDirectory = subDir,
            Enabled = true
        };

        var res = ApplicationLauncher.Launch(entry);
        Assert.True(res.Success, $"Launch failed: {res.ErrorCode} {res.Detail}");
        Assert.True(res.ProcessId.HasValue);

        using (var proc = Process.GetProcessById(res.ProcessId!.Value))
        {
            Assert.True(proc.WaitForExit(10000), "Launched cmd.exe did not exit in time");
        }

        Assert.True(File.Exists(markerFile));
        Assert.Equal("launched", File.ReadAllText(markerFile).Trim());
        Assert.True(File.Exists(cwdFile));
        Assert.Equal(subDir.TrimEnd('\\'), File.ReadAllText(cwdFile).Trim().TrimEnd('\\'), ignoreCase: true);
    }

    [Fact]
    public void ExeLaunch_NonexistentWorkingDirectory_FallsBackToTargetDirInsteadOfThrowing()
    {
        var cwdFile = Path.Combine(_dir, "cwd-fallback.txt");
        var entry = new ApplicationEntry
        {
            Name = "FallbackCwd",
            TargetPath = CmdExe,
            Arguments = $"/c cd> \"{cwdFile}\"",
            WorkingDirectory = Path.Combine(_dir, "nonexistent-dir-99999"),
            Enabled = true
        };

        var res = ApplicationLauncher.Launch(entry);
        Assert.True(res.Success, $"Launch failed: {res.ErrorCode} {res.Detail}");
        using var proc = Process.GetProcessById(res.ProcessId!.Value);
        Assert.True(proc.WaitForExit(10000));
        Assert.True(File.Exists(cwdFile));
        Assert.NotEqual(entry.WorkingDirectory, File.ReadAllText(cwdFile).Trim());
    }

    [Fact]
    public void MissingTarget_ReturnsTargetNotFoundError_WithoutThrowingOrCrashing()
    {
        var entry = new ApplicationEntry
        {
            Name = "Missing",
            TargetPath = Path.Combine(_dir, "definitely-not-here-xyz.exe"),
            Enabled = true
        };

        var res = ApplicationLauncher.Launch(entry);
        Assert.False(res.Success);
        Assert.Equal(LaunchErrorCode.TargetNotFound, res.ErrorCode);
        Assert.Contains("definitely-not-here-xyz.exe", res.Detail);
    }

    [Fact]
    public void LnkShortcutLaunch_UsesShellExecuteAndLaunchesShortcutTarget()
    {
        var lnk = Path.Combine(_dir, "LaunchMe.lnk");
        var marker = Path.Combine(_dir, "from-lnk.txt");
        // Put arguments inside the shortcut itself (standard .lnk behavior via ShellExecute).
        var ok = ShellLinkReader.TryWrite(lnk, new ShortcutInfo
        {
            TargetPath = CmdExe,
            Arguments = $"/c echo fromlnk> \"{marker}\"",
            WorkingDirectory = _dir
        }, out var lnkErr);
        Assert.True(ok, lnkErr);

        var entry = new ApplicationEntry
        {
            Name = "ShortcutTest",
            TargetPath = lnk, // .lnk path -> launcher chooses UseShellExecute=true
            Enabled = true
        };

        var res = ApplicationLauncher.Launch(entry);
        Assert.True(res.Success, $"LNK launch failed: {res.ErrorCode} {res.Detail}");

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!File.Exists(marker) && DateTime.UtcNow < deadline) Thread.Sleep(150);

        Assert.True(File.Exists(marker), "Shortcut target did not create marker file within timeout");
        Assert.Equal("fromlnk", File.ReadAllText(marker).Trim());
    }
}

public class ApplicationDiscoveryTests : IDisposable
{
    private readonly string _dir;

    public ApplicationDiscoveryTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "arrowdeck-discovery-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void InspectExe_ReadsNamePathAndWorkingDirectory()
    {
        var notepad = @"C:\Windows\notepad.exe";
        Assert.True(File.Exists(notepad));
        Assert.True(ApplicationDiscovery.InspectTarget(notepad, out var draft, out var err), err);
        Assert.False(string.IsNullOrWhiteSpace(draft.Name));
        Assert.Equal(notepad, draft.TargetPath);
        Assert.Equal(Path.GetDirectoryName(notepad), draft.WorkingDirectory);
    }

    [Fact]
    public void InspectLnk_ReadsShortcutMetadataAndCustomIcon()
    {
        var notepad = @"C:\Windows\notepad.exe";
        var shell32 = Path.Combine(Environment.SystemDirectory, "shell32.dll");
        var lnk = Path.Combine(_dir, "Custom Notepad Link.lnk");
        Assert.True(ShellLinkReader.TryWrite(lnk, new ShortcutInfo
        {
            TargetPath = notepad,
            Arguments = "/read-only",
            WorkingDirectory = _dir,
            IconLocation = shell32,
            IconIndex = 5
        }, out var writeErr), writeErr);

        var iconCache = Path.Combine(_dir, "icons");
        Assert.True(ApplicationDiscovery.InspectTarget(lnk, out var draft, out var readErr, iconCache), readErr);

        Assert.Equal("Custom Notepad Link", draft.Name);
        Assert.Equal(notepad, draft.TargetPath, ignoreCase: true);
        Assert.Equal("/read-only", draft.Arguments);
        Assert.Equal(_dir, draft.WorkingDirectory, ignoreCase: true);
        // Custom icon extracted to user icons directory so it survives original lnk deletion.
        Assert.False(string.IsNullOrWhiteSpace(draft.IconPath));
        Assert.True(File.Exists(draft.IconPath!));
    }

    [Fact]
    public void EnumerateStartMenu_ReturnsExistingShortcutFiles()
    {
        var items = ApplicationDiscovery.EnumerateStartMenuShortcuts();
        Assert.All(items, i => Assert.True(File.Exists(i.ShortcutPath)));
        // This Windows 11 machine has installed Start Menu shortcuts (Edge, Steam, etc.).
        Assert.NotEmpty(items);
    }
}

public class ApplicationEditDialogValidationTests
{
    [Fact]
    public void EditDialog_BlocksConflictAndShortSequence_AndAutoAssignResolvesConflict()
    {
        StaRunner.Run(() =>
        {
            EnsureWpfApplicationForTests();

            var dir = Path.Combine(Path.GetTempPath(), "arrowdeck-dialog-tests", Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                var repo = new ApplicationRepository(dir);
                var existing = new ApplicationEntry
                {
                    Name = "ChromeMain",
                    TargetPath = @"C:\Windows\notepad.exe",
                    Enabled = true,
                    Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left, Direction.Right }
                };
                Assert.True(repo.AddApplication(existing, out var existingId).Success);

                // New app with sequence that is a PREFIX of ChromeMain (3-length vs 4-length)
                var draft = new ApplicationEntry
                {
                    Name = "NewApp",
                    TargetPath = @"C:\Windows\System32\calc.exe",
                    Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left }
                };

                var dlg = new ArrowDeck.UI.ApplicationEditDialog(repo, null, draft);
                try
                {
                    Assert.False(dlg.UpdateValidation());
                    Assert.False(dlg.OkButtonControl.IsEnabled, "OK button must be disabled on prefix conflict");
                    Assert.Contains("ChromeMain", dlg.FindName("SequenceValidationText") is System.Windows.Controls.TextBlock tb ? tb.Text : "");
                    Assert.Contains("指令冲突", dlg.FindName("SequenceValidationText") is System.Windows.Controls.TextBlock tb2 ? tb2.Text : "");

                    // Short sequence (2 items) also blocked: remove one item via public method -> length 2
                    dlg.RemoveLastDirectionInEditor(); // removes L -> U,D (length 2, no conflict with UDLR? U,D is prefix of UDLR so still conflict)
                    // Test length validation directly with a non-prefix 2-item sequence:
                    var draft2 = new ApplicationEntry
                    {
                        Name = "ShortSeqApp",
                        TargetPath = @"C:\Windows\System32\calc.exe",
                        Sequence = new List<Direction> { Direction.Left, Direction.Left }
                    };
                    var dlgShort = new ArrowDeck.UI.ApplicationEditDialog(repo, null, draft2);
                    try
                    {
                        Assert.False(dlgShort.UpdateValidation());
                        Assert.False(dlgShort.OkButtonControl.IsEnabled);
                    }
                    finally { dlgShort.Close(); }

                    // AutoAssign in dialog assigns non-conflicting length-4 sequence -> OK enabled again
                    dlg.AutoAssignSequenceInEditor();
                    Assert.True(dlg.UpdateValidation());
                    Assert.True(dlg.OkButtonControl.IsEnabled, "OK button must be enabled after valid auto assignment");
                    Assert.Equal(4, dlg.EditorSequence.Count);
                    Assert.DoesNotContain(repo.GetApplications(), a => SequenceValidator.AreConflicting(a.Sequence, dlg.EditorSequence));
                }
                finally
                {
                    dlg.Close();
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        });
    }

    private static void EnsureWpfApplicationForTests()
    {
        if (WpfApplication.Current is null)
        {
            var app = new WpfApplication();
            app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary { Theme = Wpf.Ui.Appearance.ApplicationTheme.Dark });
            app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
            app.Resources["Loc"] = new ArrowDeck.Localization.Localizer();
        }
    }
}
