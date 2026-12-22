using System.Collections.Concurrent;
using ArrowDeck.Core.Applications;

namespace ArrowDeck.Core;

/// <summary>
/// Deterministic automatic sequence allocator.
/// - Prefers length 4; only considers length 5+ when preferred length-4 candidates are unavailable.
/// - Deterministic human-friendly ordering (penalizes all-same-direction like UUUU and excessive 3-in-a-row runs).
/// - Never modifies any existing application's sequence and never uses randomness at runtime.
/// </summary>
public static class SequenceGenerator
{
    private static readonly ConcurrentDictionary<int, List<Direction[]>> CandidateCache = new();

    public static IReadOnlyList<Direction[]> GetOrderedCandidates(int length)
    {
        if (length < SequenceValidator.MinLength || length > SequenceValidator.MaxLength)
            throw new ArgumentOutOfRangeException(nameof(length), $"Length must be {SequenceValidator.MinLength}–{SequenceValidator.MaxLength}");

        var list = CandidateCache.GetOrAdd(length, BuildOrderedCandidates);
        return list;
    }

    private static List<Direction[]> BuildOrderedCandidates(int length)
    {
        var all = new List<Direction[]>();
        var current = new Direction[length];
        Enumerate(all, current, 0);

        // Stable deterministic sort by (readability score, base-4 lexicographic order in W,A,S,D order).
        var scored = all.Select(seq => (Seq: seq, Score: ComputeReadabilityScore(seq), Index: LexIndex(seq)))
                        .OrderBy(x => x.Score)
                        .ThenBy(x => x.Index)
                        .Select(x => x.Seq)
                        .ToList();
        return scored;
    }

    private static void Enumerate(List<Direction[]> output, Direction[] current, int pos)
    {
        if (pos == current.Length)
        {
            output.Add((Direction[])current.Clone());
            return;
        }

        foreach (var d in DirectionKeyMap.AllDirections)
        {
            current[pos] = d;
            Enumerate(output, current, pos + 1);
        }
    }

    private static int LexIndex(IReadOnlyList<Direction> seq)
    {
        int idx = 0;
        foreach (var d in seq) idx = idx * 4 + (int)d;
        return idx;
    }

    private static int ComputeReadabilityScore(IReadOnlyList<Direction> seq)
    {
        var distinct = seq.Distinct().Count();
        int score = distinct switch
        {
            1 => 100000, // keep all-same-direction sequences available, but last in priority
            2 => 300,
            3 => 80,
            _ => 0
        };

        int adjacentRepeats = 0;
        int threeInRow = 0;
        for (int i = 1; i < seq.Count; i++)
        {
            if (seq[i] == seq[i - 1])
            {
                adjacentRepeats++;
                if (i >= 2 && seq[i - 2] == seq[i]) threeInRow++;
            }
        }

        score += adjacentRepeats * 25 + threeInRow * 200;
        return score;
    }

    /// <summary>
    /// Picks the first candidate from an ordered candidate list that has no duplicate or prefix conflict
    /// with any occupied sequence.
    /// </summary>
    public static Direction[]? FindFirstCompatible(
        IEnumerable<IReadOnlyList<Direction>> orderedCandidates,
        IEnumerable<IReadOnlyList<Direction>> occupiedSequences)
    {
        var occupied = occupiedSequences.Where(o => o is { Count: > 0 }).ToList();
        foreach (var candidate in orderedCandidates)
        {
            if (candidate.Count == 0) continue;
            bool ok = true;
            foreach (var occ in occupied)
            {
                if (SequenceValidator.AreConflicting(candidate, occ))
                {
                    ok = false;
                    break;
                }
            }
            if (ok) return candidate.ToArray();
        }
        return null;
    }

    /// <summary>
    /// Finds an automatic sequence for an application without touching any existing app's sequence.
    /// Length search priority starts at preferredLength (4), then remaining longer lengths (5, 6) then 3.
    /// First avoids all entries (including disabled ones); only if exhausted avoids just enabled entries.
    /// </summary>
    public static bool TryGenerate(
        IEnumerable<ApplicationEntry> existingApplications,
        Guid? excludeId,
        out List<Direction>? sequence,
        int preferredLength = SequenceValidator.PreferredAutoLength)
    {
        var apps = existingApplications
            .Where(a => !(excludeId.HasValue && a.Id == excludeId.Value))
            .ToList();

        var lengths = new List<int>();
        foreach (var l in new[] { preferredLength, 5, 6, 4, 3 })
        {
            if (l < SequenceValidator.MinLength || l > SequenceValidator.MaxLength) continue;
            if (!lengths.Contains(l)) lengths.Add(l);
        }

        var allOccupied = apps.Select(a => (IReadOnlyList<Direction>)a.Sequence).Where(s => s.Count > 0).ToList();
        var enabledOccupied = apps.Where(a => a.Enabled).Select(a => (IReadOnlyList<Direction>)a.Sequence).Where(s => s.Count > 0).ToList();

        foreach (var occupied in new[] { allOccupied, enabledOccupied })
        {
            foreach (var len in lengths)
            {
                var picked = FindFirstCompatible(GetOrderedCandidates(len), occupied);
                if (picked is not null)
                {
                    sequence = picked.ToList();
                    return true;
                }
            }
        }

        sequence = null;
        return false;
    }
}
