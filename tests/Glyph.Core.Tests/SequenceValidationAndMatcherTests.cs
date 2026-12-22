using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using Xunit;

namespace Glyph.Core.Tests;

public class SequenceValidatorTests
{
    private static ApplicationEntry App(string name, bool enabled, params Direction[] seq) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        TargetPath = @"C:\dummy\app.exe",
        Enabled = enabled,
        Sequence = seq.ToList()
    };

    private static readonly Direction[] U = { Direction.Up };
    private static Direction[] S(params Direction[] d) => d;

    [Fact]
    public void EmptySequence_IsInvalid()
    {
        var r = SequenceValidator.ValidateLength(Array.Empty<Direction>());
        Assert.False(r.IsValid);
        Assert.Equal(SequenceValidationError.Empty, r.Error);
        Assert.False(SequenceValidator.ValidateLength(null).IsValid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TooShortSequences_AreInvalid(int len)
    {
        var seq = Enumerable.Repeat(Direction.Up, len).ToList();
        var r = SequenceValidator.ValidateLength(seq);
        Assert.False(r.IsValid);
        Assert.Equal(SequenceValidationError.TooShort, r.Error);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(10)]
    public void TooLongSequences_AreInvalid(int len)
    {
        var seq = Enumerable.Range(0, len).Select(i => (Direction)(i % 4)).ToList();
        var r = SequenceValidator.ValidateLength(seq);
        Assert.False(r.IsValid);
        Assert.Equal(SequenceValidationError.TooLong, r.Error);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Lengths3To6_AreValidLengths(int len)
    {
        var seq = Enumerable.Range(0, len).Select(i => (Direction)(i % 4)).ToList();
        Assert.True(SequenceValidator.ValidateLength(seq).IsValid);
    }

    [Fact]
    public void IdenticalSequence_IsConflict()
    {
        var apps = new[] { App("Chrome", true, Direction.Up, Direction.Down, Direction.Left, Direction.Right) };
        var r = SequenceValidator.ValidateForSave(new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right }, apps);
        Assert.False(r.IsValid);
        Assert.Equal(SequenceValidationError.Conflict, r.Error);
        Assert.Single(r.Conflicts);
        Assert.Equal("Chrome", r.Conflicts[0].ConflictingEntry.Name);
        Assert.Equal(SequenceConflictKind.Duplicate, r.Conflicts[0].Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrefixConflict_IsDetectedInBothDirections(bool candidateShorter)
    {
        var chrome = App("Chrome", true, Direction.Up, Direction.Down, Direction.Left);
        var code = App("VS Code", true, Direction.Up, Direction.Down, Direction.Left, Direction.Right);

        var candidate = candidateShorter ? chrome.Sequence : code.Sequence;
        var otherApps = candidateShorter ? new[] { code } : new[] { chrome };
        var r = SequenceValidator.ValidateForSave(candidate, otherApps);

        Assert.False(r.IsValid);
        Assert.Equal(SequenceConflictKind.PrefixConflict, r.Conflicts.Single().Kind);
    }

    [Fact]
    public void SameLengthDifferentOrder_IsNotConflict()
    {
        var apps = new[] { App("One", true, Direction.Up, Direction.Down, Direction.Left, Direction.Right) };
        var r = SequenceValidator.ValidateForSave(new[] { Direction.Up, Direction.Down, Direction.Right, Direction.Left }, apps);
        Assert.True(r.IsValid);
        Assert.Empty(r.Conflicts);
    }

    [Fact]
    public void DisabledApp_DoesNotBlockButIsReportedAsWarning()
    {
        var disabled = App("DisabledApp", false, Direction.Up, Direction.Down, Direction.Left);
        var r = SequenceValidator.ValidateForSave(new[] { Direction.Up, Direction.Down, Direction.Left }, new[] { disabled });
        Assert.True(r.IsValid);
        Assert.Empty(r.Conflicts);
        Assert.Single(r.DisabledOverlaps);
    }

    [Fact]
    public void ExcludingSelfId_AllowsEditingOtherFieldsWithoutSelfConflict()
    {
        var self = App("Self", true, Direction.Up, Direction.Down, Direction.Left);
        var r = SequenceValidator.ValidateForSave(self.Sequence, new[] { self }, excludingId: self.Id);
        Assert.True(r.IsValid);
    }
}

public class SequenceGeneratorTests
{
    private static ApplicationEntry App(string name, bool enabled, params Direction[] seq) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        TargetPath = @"C:\dummy\app.exe",
        Enabled = enabled,
        Sequence = seq.ToList()
    };

    [Fact]
    public void DefaultGeneratedLength_Is4_AndDeterministic()
    {
        var existing = new List<ApplicationEntry>();
        Assert.True(SequenceGenerator.TryGenerate(existing, null, out var seq1));
        Assert.True(SequenceGenerator.TryGenerate(existing, null, out var seq2));
        Assert.Equal(4, seq1!.Count);
        Assert.Equal(seq1, seq2);
    }

    [Fact]
    public void AllSameDirection_IsLowPriority_NotFirstChoice()
    {
        Assert.True(SequenceGenerator.TryGenerate(new List<ApplicationEntry>(), null, out var first));
        Assert.True(first!.Distinct().Count() > 1);

        var ordered4 = SequenceGenerator.GetOrderedCandidates(4);
        var allSameIndices = DirectionKeyMap.AllDirections
            .Select(d => new[] { d, d, d, d })
            .Select(same => ordered4.ToList().FindIndex(c => c.SequenceEqual(same)));
        foreach (var idx in allSameIndices) Assert.True(idx > 150, "all-same sequences should rank near the end of length 4");
    }

    [Fact]
    public void AutoAssign_AddsNeverChangeExistingSequences_AndProduceNoConflicts()
    {
        var repoDir = Path.Combine(Path.GetTempPath(), "arrowdeck-gen-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repo = new ApplicationRepository(repoDir);
            var allIds = new List<Guid>();

            for (int i = 0; i < 20; i++)
            {
                var snapshotBefore = repo.GetApplications().Select(a => new { a.Id, Seq = a.Sequence.ToArray() }).ToList();

                var candidate = new ApplicationEntry { Name = $"App {i}", TargetPath = $@"C:\apps\app{i}.exe" };
                Assert.True(repo.AddApplication(candidate, out var id, autoAssignSequence: true).Success, $"failed at {i}");
                allIds.Add(id);

                var after = repo.GetApplications();
                // Existing apps unchanged in sequence and count.
                Assert.Equal(i + 1, after.Count);
                foreach (var old in snapshotBefore)
                {
                    var nowEntry = after.Single(a => a.Id == old.Id);
                    Assert.Equal(old.Seq, nowEntry.Sequence);
                }

                // New sequence pairwise prefix-free with all enabled apps.
                var newEntry = after.Single(a => a.Id == id);
                Assert.InRange(newEntry.Sequence.Count, 3, 6);
                foreach (var other in after.Where(a => a.Id != id))
                {
                    Assert.False(SequenceValidator.AreConflicting(newEntry.Sequence, other.Sequence),
                        $"Conflict between app {i} and app {other.SortOrder}");
                }
            }

            Assert.Equal(20, allIds.Distinct().Count());
            Assert.All(repo.GetApplications(), a => Assert.Equal(4, a.Sequence.Count)); // all 20 fit in length 4
        }
        finally
        {
            try { Directory.Delete(repoDir, true); } catch { }
        }
    }

    [Fact]
    public void FindFirstCompatible_FallsBackToLength5_WhenLength4CandidatesBlocked()
    {
        // Custom candidate space: two length-4 strings and a length-5 string.
        var orderedCandidates = new List<IReadOnlyList<Direction>>
        {
            new Direction[] { Direction.Up, Direction.Up, Direction.Left, Direction.Right },
            new Direction[] { Direction.Up, Direction.Left, Direction.Left, Direction.Right },
        };
        // Occupy prefixes that block both length-4 candidates via proper prefix:
        var occupied = new List<IReadOnlyList<Direction>>
        {
            new Direction[] { Direction.Up, Direction.Up, Direction.Left },
            new Direction[] { Direction.Up, Direction.Left, Direction.Left }
        };
        // Length 4 has no free candidate because of 3-length prefixes; length 5 outside those prefixes is free.
        Assert.Null(SequenceGenerator.FindFirstCompatible(orderedCandidates, occupied));

        var length5Candidates = new List<IReadOnlyList<Direction>>
        {
            new Direction[] { Direction.Left, Direction.Up, Direction.Up, Direction.Left, Direction.Right }
        };
        var found5 = SequenceGenerator.FindFirstCompatible(length5Candidates, occupied);
        Assert.NotNull(found5);
        Assert.Equal(5, found5!.Length);
    }

    [Fact]
    public void ManualConflictEdit_IsRejectedAndShowsConflictingAppName()
    {
        var dir = Path.Combine(Path.GetTempPath(), "arrowdeck-conflict-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repo = new ApplicationRepository(dir);
            Assert.True(repo.AddApplication(new ApplicationEntry
            {
                Name = "Chrome",
                TargetPath = @"C:\chrome.exe",
                Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left }
            }, out var chromeId).Success);

            // Adding a longer sequence prefixed by Chrome's sequence fails and names Chrome.
            var failAdd = repo.AddApplication(new ApplicationEntry
            {
                Name = "VS Code",
                TargetPath = @"C:\Code.exe",
                Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left, Direction.Right }
            }, out _, autoAssignSequence: false);
            Assert.False(failAdd.Success);
            Assert.Equal(ConfigErrorCode.SequenceConflict, failAdd.ErrorCode);
            Assert.Contains("Chrome", failAdd.Details);

            // Adding a valid second app then trying to give it Chrome's sequence fails and preserves its old sequence.
            Assert.True(repo.AddApplication(new ApplicationEntry
            {
                Name = "VS Code",
                TargetPath = @"C:\Code.exe"
            }, out var codeId, autoAssignSequence: true).Success);

            var codeBefore = repo.GetApplication(codeId)!;
            var codeEdit = codeBefore.Clone();
            codeEdit.Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left };
            var failEdit = repo.UpdateApplication(codeEdit);
            Assert.False(failEdit.Success);
            Assert.Contains("Chrome", failEdit.Details);
            Assert.Equal(codeBefore.Sequence, repo.GetApplication(codeId)!.Sequence);
            Assert.Equal(chromeId, repo.GetApplication(chromeId)!.Id);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void DisabledAppOverlap_BlocksReEnablingUntilConflictResolved()
    {
        var dir = Path.Combine(Path.GetTempPath(), "arrowdeck-enable-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repo = new ApplicationRepository(dir);
            Assert.True(repo.AddApplication(new ApplicationEntry
            {
                Name = "EnabledOne",
                TargetPath = @"C:\e.exe",
                Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left }
            }, out _).Success);

            // Add disabled app with identical sequence (not blocked at insert while disabled).
            var disabledEntry = new ApplicationEntry
            {
                Name = "DisabledTwin",
                TargetPath = @"C:\d.exe",
                Sequence = new List<Direction> { Direction.Up, Direction.Down, Direction.Left },
                Enabled = false
            };
            // Add via Mutate with Enabled=false (SetEnabled(false) path)
            Assert.True(repo.Mutate(cfg => { cfg.Applications.Add(disabledEntry); disabledEntry.Enabled = false; return ConfigOperationResult.Ok(); }).Success);

            var disabledId = disabledEntry.Id;
            var enableRes = repo.SetEnabled(disabledId, true);
            Assert.False(enableRes.Success);
            Assert.Equal(ConfigErrorCode.SequenceConflict, enableRes.ErrorCode);
            Assert.False(repo.GetApplication(disabledId)!.Enabled); // remains disabled

            // AutoAssignSequence on disabled app gives it a non-conflicting sequence, enabling then succeeds.
            Assert.True(repo.AutoAssignSequence(disabledId).Success);
            Assert.True(repo.SetEnabled(disabledId, true).Success);
            Assert.True(repo.GetApplication(disabledId)!.Enabled);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}

public class SequenceMatcherTests
{
    private static ApplicationEntry App(string name, bool enabled, int order, params Direction[] seq) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        TargetPath = @"C:\a.exe",
        Enabled = enabled,
        SortOrder = order,
        Sequence = seq.ToList()
    };

    private static SequenceMatcher BuildDefaultMatcher() => new(new[]
    {
        App("Chrome", true, 0, Direction.Up, Direction.Down, Direction.Left, Direction.Right),
        App("Notepad", true, 1, Direction.Up, Direction.Up, Direction.Down),
        App("DisabledApp", false, 2, Direction.Left, Direction.Left, Direction.Left, Direction.Left)
    });

    [Fact]
    public void PartialMatch_ReturnsPartial_AndCandidates()
    {
        var m = BuildDefaultMatcher();
        var r = m.Match(new[] { Direction.Up });
        Assert.Equal(MatchKind.PartialMatch, r.Kind);
        Assert.Null(r.Entry);

        var cands = m.GetCandidates(new[] { Direction.Up });
        Assert.Equal(2, cands.Count);
        Assert.Contains(cands, c => c.Name == "Chrome");
        Assert.Contains(cands, c => c.Name == "Notepad");
    }

    [Fact]
    public void ExactMatch_ReturnsMatchingEntry()
    {
        var m = BuildDefaultMatcher();
        var r = m.Match(new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right });
        Assert.Equal(MatchKind.ExactMatch, r.Kind);
        Assert.Equal("Chrome", r.Entry?.Name);

        var r3 = m.Match(new[] { Direction.Up, Direction.Up, Direction.Down });
        Assert.Equal(MatchKind.ExactMatch, r3.Kind);
        Assert.Equal("Notepad", r3.Entry?.Name);
    }

    [Fact]
    public void InvalidInput_ReturnsNoMatch()
    {
        var m = BuildDefaultMatcher();
        Assert.Equal(MatchKind.NoMatch, m.Match(new[] { Direction.Right, Direction.Left }).Kind);
        Assert.Equal(MatchKind.NoMatch, m.Match(new[] { Direction.Up, Direction.Left }).Kind); // Up,Left not a prefix of any
        Assert.Empty(m.GetCandidates(new[] { Direction.Right, Direction.Left }));
    }

    [Fact]
    public void DisabledApps_DoNotParticipateInRuntimeMatching()
    {
        var m = BuildDefaultMatcher();
        var r = m.Match(new[] { Direction.Left, Direction.Left, Direction.Left, Direction.Left });
        Assert.Equal(MatchKind.NoMatch, r.Kind);
        Assert.DoesNotContain(m.EnabledEntries, e => e.Name == "DisabledApp");
    }

    [Fact]
    public void EmptyInput_ReturnsRootPartialMatchWithAllEnabledCandidates_WhenAppsExist()
    {
        var m = BuildDefaultMatcher();
        Assert.Equal(MatchKind.PartialMatch, m.Match(Array.Empty<Direction>()).Kind);
        Assert.Equal(2, m.GetCandidates(Array.Empty<Direction>()).Count);

        var empty = new SequenceMatcher(Array.Empty<ApplicationEntry>());
        Assert.Equal(MatchKind.NoMatch, empty.Match(Array.Empty<Direction>()).Kind);
    }
}
