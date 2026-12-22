using ArrowDeck.Core.Applications;

namespace ArrowDeck.Core;

public enum MatchKind
{
    NoMatch = 0,
    PartialMatch = 1,
    ExactMatch = 2
}

public readonly record struct SequenceMatchResult(MatchKind Kind, ApplicationEntry? Entry)
{
    public static SequenceMatchResult NoMatch => new(MatchKind.NoMatch, null);
    public static SequenceMatchResult Partial => new(MatchKind.PartialMatch, null);
    public static SequenceMatchResult Exact(ApplicationEntry entry) => new(MatchKind.ExactMatch, entry);
}

/// <summary>
/// Matches Direction sequences against ENABLED application entries only.
/// With strict no-prefix-conflict validation, an exact match can immediately fire with no disambiguation delay.
/// </summary>
public sealed class SequenceMatcher
{
    private sealed class Node
    {
        public readonly Dictionary<Direction, Node> Children = new();
        public ApplicationEntry? Entry;
    }

    private readonly Node _root = new();
    private readonly List<ApplicationEntry> _enabledEntries = new();

    public IReadOnlyList<ApplicationEntry> EnabledEntries => _enabledEntries;

    public SequenceMatcher(IEnumerable<ApplicationEntry> applications)
    {
        Rebuild(applications);
    }

    public void Rebuild(IEnumerable<ApplicationEntry> applications)
    {
        _enabledEntries.Clear();
        _root.Children.Clear();
        _root.Entry = null;

        var list = applications
            .Where(a => a.Enabled && a.Sequence is { Count: > 0 })
            .OrderBy(a => a.SortOrder)
            .ToList();

        foreach (var entry in list)
        {
            _enabledEntries.Add(entry.Clone());
            var node = _root;
            foreach (var d in entry.Sequence)
            {
                if (!node.Children.TryGetValue(d, out var next))
                {
                    next = new Node();
                    node.Children[d] = next;
                }
                node = next;
            }

            // Runtime safety even if user hand-edited JSON to contain conflicts:
            // first entry in SortOrder wins for a given terminal node; do not overwrite.
            if (node.Entry is null) node.Entry = entry.Clone();
        }
    }

    public SequenceMatchResult Match(IReadOnlyList<Direction> input)
    {
        var node = _root;
        foreach (var d in input)
        {
            if (!node.Children.TryGetValue(d, out var next)) return SequenceMatchResult.NoMatch;
            node = next;
        }

        if (node.Entry is not null) return SequenceMatchResult.Exact(node.Entry.Clone());

        // A non-terminal node that has children (or root with enabled apps) is a partial prefix.
        return node.Children.Count > 0 ? SequenceMatchResult.Partial : SequenceMatchResult.NoMatch;
    }

    public IReadOnlyList<ApplicationEntry> GetCandidates(IReadOnlyList<Direction> input)
    {
        var node = _root;
        foreach (var d in input)
        {
            if (!node.Children.TryGetValue(d, out var next)) return Array.Empty<ApplicationEntry>();
            node = next;
        }

        var results = new List<ApplicationEntry>();
        CollectEntries(node, results);
        results.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
        return results;
    }

    private static void CollectEntries(Node node, List<ApplicationEntry> results)
    {
        if (node.Entry is not null) results.Add(node.Entry.Clone());
        foreach (var child in node.Children.Values) CollectEntries(child, results);
    }
}
