using ArrowDeck.Core.Applications;

namespace ArrowDeck.Core;

public enum SequenceComparison
{
    Identical,
    AIsPrefixOfB,
    BIsPrefixOfA,
    Unrelated
}

public enum SequenceConflictKind
{
    Duplicate,
    PrefixConflict
}

public sealed record SequenceConflict(
    ApplicationEntry ConflictingEntry,
    SequenceConflictKind Kind,
    SequenceComparison Comparison);

public enum SequenceValidationError
{
    None = 0,
    Empty,
    TooShort,
    TooLong,
    Conflict
}

public sealed class SequenceValidationResult
{
    public bool IsValid { get; init; }
    public SequenceValidationError Error { get; init; }
    public IReadOnlyList<SequenceConflict> Conflicts { get; init; } = Array.Empty<SequenceConflict>();
    public IReadOnlyList<ApplicationEntry> DisabledOverlaps { get; init; } = Array.Empty<ApplicationEntry>();

    public int MinLength { get; init; } = SequenceValidator.MinLength;
    public int MaxLength { get; init; } = SequenceValidator.MaxLength;
}

/// <summary>
/// Validates direction sequences: length 3–6, no duplicates and no prefix conflicts among enabled applications.
/// Disabled applications never cause blocking runtime conflicts but are reported as non-blocking warnings.
/// </summary>
public static class SequenceValidator
{
    public const int MinLength = 3;
    public const int MaxLength = 6;
    public const int PreferredAutoLength = 4;

    public static SequenceComparison Compare(IReadOnlyList<Direction> a, IReadOnlyList<Direction> b)
    {
        var min = Math.Min(a.Count, b.Count);
        for (int i = 0; i < min; i++)
        {
            if (a[i] != b[i]) return SequenceComparison.Unrelated;
        }

        if (a.Count == b.Count) return SequenceComparison.Identical;
        return a.Count < b.Count ? SequenceComparison.AIsPrefixOfB : SequenceComparison.BIsPrefixOfA;
    }

    public static bool AreConflicting(IReadOnlyList<Direction> a, IReadOnlyList<Direction> b)
    {
        var c = Compare(a, b);
        return c != SequenceComparison.Unrelated;
    }

    public static bool IsPrefixOf(IReadOnlyList<Direction> prefix, IReadOnlyList<Direction> full)
    {
        if (prefix.Count > full.Count) return false;
        for (int i = 0; i < prefix.Count; i++)
        {
            if (prefix[i] != full[i]) return false;
        }
        return true;
    }

    public static SequenceValidationResult ValidateLength(
        IReadOnlyList<Direction>? sequence,
        int minLength = MinLength,
        int maxLength = MaxLength)
    {
        if (sequence is null || sequence.Count == 0)
        {
            return new SequenceValidationResult { IsValid = false, Error = SequenceValidationError.Empty, MinLength = minLength, MaxLength = maxLength };
        }

        if (sequence.Count < minLength)
        {
            return new SequenceValidationResult { IsValid = false, Error = SequenceValidationError.TooShort, MinLength = minLength, MaxLength = maxLength };
        }

        if (sequence.Count > maxLength)
        {
            return new SequenceValidationResult { IsValid = false, Error = SequenceValidationError.TooLong, MinLength = minLength, MaxLength = maxLength };
        }

        return new SequenceValidationResult { IsValid = true, Error = SequenceValidationError.None, MinLength = minLength, MaxLength = maxLength };
    }

    /// <summary>
    /// Full validation for manual or automatic save.
    /// Blocking conflicts = enabled other applications (runtime rule). Disabled apps are warnings only.
    /// </summary>
    public static SequenceValidationResult ValidateForSave(
        IReadOnlyList<Direction>? candidate,
        IEnumerable<ApplicationEntry> allEntries,
        Guid? excludingId = null,
        int minLength = MinLength,
        int maxLength = MaxLength,
        bool isCandidateEnabled = true)
    {
        var lengthCheck = ValidateLength(candidate, minLength, maxLength);
        if (!lengthCheck.IsValid || candidate is null)
        {
            return lengthCheck;
        }

        var blocking = new List<SequenceConflict>();
        var disabledOverlaps = new List<ApplicationEntry>();

        foreach (var other in allEntries)
        {
            if (other.Sequence is null || other.Sequence.Count == 0) continue;
            if (excludingId.HasValue && other.Id == excludingId.Value) continue;

            var cmp = Compare(candidate, other.Sequence);
            if (cmp == SequenceComparison.Unrelated) continue;

            var kind = cmp == SequenceComparison.Identical ? SequenceConflictKind.Duplicate : SequenceConflictKind.PrefixConflict;
            if (other.Enabled && isCandidateEnabled)
            {
                blocking.Add(new SequenceConflict(other.Clone(), kind, cmp));
            }
            else
            {
                disabledOverlaps.Add(other.Clone());
            }
        }

        return new SequenceValidationResult
        {
            IsValid = blocking.Count == 0,
            Error = blocking.Count > 0 ? SequenceValidationError.Conflict : SequenceValidationError.None,
            Conflicts = blocking,
            DisabledOverlaps = disabledOverlaps,
            MinLength = minLength,
            MaxLength = maxLength
        };
    }
}
