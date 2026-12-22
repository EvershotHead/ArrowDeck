using System.Text.Json;
using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using Xunit;

namespace Glyph.Core.Tests;

public class DirectionKeyMapTests
{
    [Theory]
    [InlineData(0x57, Direction.Up)]
    [InlineData(0x41, Direction.Left)]
    [InlineData(0x53, Direction.Down)]
    [InlineData(0x44, Direction.Right)]
    public void WasdKeys_MapToExpectedDirections(int vk, Direction expected)
    {
        Assert.True(DirectionKeyMap.TryFromVirtualKey(vk, out var dir));
        Assert.Equal(expected, dir);
        Assert.Equal(vk, DirectionKeyMap.ToVirtualKey(expected));
    }

    [Theory]
    [InlineData(0x25)] // physical Left arrow - must NOT be part of alphabet
    [InlineData(0x26)] // physical Up arrow
    [InlineData(0x27)] // physical Right arrow
    [InlineData(0x28)] // physical Down arrow
    [InlineData(0x31)] // digit 1
    [InlineData(0x51)] // Q
    [InlineData(0x45)] // E
    [InlineData(0x20)] // Space
    [InlineData(0x1B)] // Esc
    [InlineData(0x08)] // Backspace
    [InlineData(0x7B)] // F12
    public void NonWasdKeys_DoNotMapToDirection(int vk)
    {
        Assert.False(DirectionKeyMap.TryFromVirtualKey(vk, out _));
        Assert.False(DirectionKeyMap.IsDirectionKey(vk));
    }

    [Fact]
    public void AllDirections_HasExactlyFourEntries()
    {
        Assert.Equal(new[] { Direction.Up, Direction.Left, Direction.Down, Direction.Right }, DirectionKeyMap.AllDirections);
    }
}

public class ActivationKeyHelperTests
{
    [Theory]
    [InlineData("F12", 0x7B)]
    [InlineData("f9", 0x78)]
    [InlineData("CapsLock", 0x14)]
    [InlineData("Q", 0x51)]
    public void ValidActivationKeys_Parse(string text, int expectedVk)
    {
        Assert.True(ActivationKeyHelper.TryParse(text, out var vk));
        Assert.Equal(expectedVk, vk);
    }

    [Theory]
    [InlineData("W")]
    [InlineData("a")]
    [InlineData("s")]
    [InlineData("D")]
    [InlineData("Esc")]
    [InlineData("Backspace")]
    [InlineData("Space")]
    public void ReservedKeys_AreRejectedAsActivationKey(string text)
    {
        Assert.False(ActivationKeyHelper.TryParse(text, out _));
    }

    [Theory]
    [InlineData(0x11)] // VK_CONTROL
    [InlineData(0xA2)] // VK_LCONTROL
    [InlineData(0xA0)] // VK_LSHIFT
    [InlineData(0x5B)] // VK_LWIN
    public void ModifierKeys_AreRejectedAsActivationKey(int vk)
    {
        Assert.False(ActivationKeyHelper.IsAllowedActivationVk(vk));
    }

    [Fact]
    public void DisplayName_RoundTrips()
    {
        Assert.Equal("F12", ActivationKeyHelper.ToDisplayName(ActivationKeyHelper.DefaultActivationVk));
        Assert.Equal("CapsLock", ActivationKeyHelper.ToDisplayName(0x14));
    }
}

public class ApplicationRepositoryTests : IDisposable
{
    private readonly string _dir;

    public ApplicationRepositoryTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "arrowdeck-repo-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static ApplicationEntry Sample(string name, string path, params Direction[] seq) => new()
    {
        Name = name,
        TargetPath = path,
        Arguments = "--flag",
        WorkingDirectory = Path.GetDirectoryName(path),
        Sequence = seq.ToList(),
        Enabled = true,
        SortOrder = 0
    };

    [Fact]
    public void SaveAndReload_RoundTripsJson_WithStringEnumDirections()
    {
        var repo = new ApplicationRepository(_dir);
        var id = Guid.NewGuid();
        var entry = Sample("Google Chrome", @"C:\Tools\chrome.exe", Direction.Up, Direction.Down, Direction.Left, Direction.Right);
        entry.Id = id;

        Assert.True(repo.AddApplication(entry, out var assignedId).Success);
        Assert.Equal(id, assignedId);

        var rawJson = File.ReadAllText(Path.Combine(_dir, "config.json"));
        using (var doc = JsonDocument.Parse(rawJson))
        {
            Assert.Equal(1, doc.RootElement.GetProperty("schemaVersion").GetInt32());
            var seq = doc.RootElement.GetProperty("applications")[0].GetProperty("sequence");
            Assert.Equal("Up", seq[0].GetString());
            Assert.Equal("Right", seq[3].GetString());
        }

        var reloaded = new ApplicationRepository(_dir);
        var apps = reloaded.GetApplications();
        Assert.Single(apps);
        Assert.Equal(id, apps[0].Id);
        Assert.Equal(new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right }, apps[0].Sequence);
        Assert.Equal("Google Chrome", apps[0].Name);
    }

    [Fact]
    public void MissingFields_AreFilledWithDefaults()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, """{"schemaVersion":1,"applications":[{"name":"OnlyName"}]}""");

        var repo = new ApplicationRepository(_dir);
        var apps = repo.GetApplications();
        Assert.Single(apps);
        Assert.NotEqual(Guid.Empty, apps[0].Id);
        Assert.True(apps[0].Enabled);
        Assert.NotNull(apps[0].Sequence);
        Assert.Equal("F12", repo.GetSettings().ActivationKey);
        Assert.Equal("zh-CN", repo.GetSettings().Language);
    }

    [Fact]
    public void CorruptJson_IsBackedUpAndRecoveredToDefaults()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{ this is not valid json !!!");

        var repo = new ApplicationRepository(_dir);
        Assert.Equal(ConfigRecoveryKind.CorruptBackedUp, repo.LastRecoveryKind);
        Assert.NotNull(repo.LastBackupPath);
        Assert.True(File.Exists(repo.LastBackupPath));
        Assert.Equal("{ this is not valid json !!!", File.ReadAllText(repo.LastBackupPath!));
        Assert.Empty(repo.GetApplications());
        Assert.True(File.Exists(path));
        // New config written on top must be valid JSON.
        JsonDocument.Parse(File.ReadAllText(path)).Dispose();
    }

    [Fact]
    public void HigherSchemaVersion_IsBackedUpBeforeWritingDefaults()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, """{"schemaVersion":99,"settings":{"language":"en-US"}}""");

        var repo = new ApplicationRepository(_dir);
        Assert.Equal(ConfigRecoveryKind.UnsupportedSchemaBackedUp, repo.LastRecoveryKind);
        Assert.NotNull(repo.LastBackupPath);
        Assert.Contains("\"schemaVersion\":99", File.ReadAllText(repo.LastBackupPath!).Replace(" ", ""));
    }

    [Fact]
    public void Rename_KeepsStableIdAndSequence_AndEditSortingEnableWork()
    {
        var repo = new ApplicationRepository(_dir);
        var a = Sample("App A", @"C:\a.exe", Direction.Up, Direction.Up, Direction.Left);
        var b = Sample("App B", @"C:\b.exe", Direction.Down, Direction.Down, Direction.Right);
        Assert.True(repo.AddApplication(a, out var idA).Success);
        Assert.True(repo.AddApplication(b, out var idB).Success);

        a.Name = "Renamed A";
        Assert.True(repo.UpdateApplication(a).Success);
        var reloaded = new ApplicationRepository(_dir).GetApplications();
        Assert.Equal(2, reloaded.Count);
        Assert.Equal(idA, reloaded[0].Id);
        Assert.Equal("Renamed A", reloaded[0].Name);
        Assert.Equal(a.Sequence, reloaded[0].Sequence);
        Assert.Equal("App B", reloaded[1].Name); // other app untouched

        Assert.True(repo.SetEnabled(idA, false).Success);
        Assert.False(new ApplicationRepository(_dir).GetApplication(idA)!.Enabled);

        Assert.True(repo.MoveApplication(idB, 0).Success);
        var reordered = new ApplicationRepository(_dir).GetApplications();
        Assert.Equal(idB, reordered[0].Id);
        Assert.Equal(idA, reordered[1].Id);

        Assert.True(repo.RemoveApplication(idB).Success);
        Assert.Single(new ApplicationRepository(_dir).GetApplications());
    }

    [Fact]
    public void FailedMutation_DoesNotTouchExistingSequencesOrDisk()
    {
        var repo = new ApplicationRepository(_dir);
        Assert.True(repo.AddApplication(Sample("One", @"C:\1.exe", Direction.Up, Direction.Down, Direction.Left), out var id1).Success);
        var before = File.ReadAllText(repo.ConfigPath);

        var res = repo.UpdateApplication(Sample("", @"C:\invalid.exe", Direction.Right, Direction.Right, Direction.Right));
        Assert.False(res.Success);
        Assert.Equal(before, File.ReadAllText(repo.ConfigPath));
        Assert.Equal(id1, repo.GetApplications().Single().Id);
    }

    [Fact]
    public void Settings_RoundTripAndInvalidActivationKeyRejected()
    {
        var repo = new ApplicationRepository(_dir);
        var s = repo.GetSettings();
        s.ActivationKey = "F9";
        s.HudMode = HudModes.OnInvoke;
        s.HudOpacity = 0.5;
        s.InputTimeoutMs = 1500;
        s.Language = "en-US";
        Assert.True(repo.SaveSettings(s));

        var r2 = new ApplicationRepository(_dir);
        Assert.Equal("F9", r2.GetSettings().ActivationKey);
        Assert.Equal(HudModes.OnInvoke, r2.GetSettings().HudMode);
        Assert.Equal("en-US", r2.GetSettings().Language);

        var bad = r2.GetSettings();
        bad.ActivationKey = "W";
        Assert.False(r2.SaveSettings(bad));
        Assert.Equal("F9", new ApplicationRepository(_dir).GetSettings().ActivationKey);
    }
}
