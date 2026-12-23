using System.Text.Json.Serialization;

namespace ArrowDeck.Core.Applications;

/// <summary>
/// One launchable application row. Primary key is the stable Guid Id, never the display name.
/// </summary>
public sealed class ApplicationEntry
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("targetPath")]
    public string TargetPath { get; set; } = string.Empty;

    [JsonPropertyName("arguments")]
    public string? Arguments { get; set; }

    [JsonPropertyName("workingDirectory")]
    public string? WorkingDirectory { get; set; }

    [JsonPropertyName("iconPath")]
    public string? IconPath { get; set; }

    [JsonPropertyName("sequence")]
    public List<Direction> Sequence { get; set; } = new();

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("sortOrder")]
    public int SortOrder { get; set; }

    public ApplicationEntry Clone() => new()
    {
        Id = Id,
        Name = Name,
        TargetPath = TargetPath,
        Arguments = Arguments,
        WorkingDirectory = WorkingDirectory,
        IconPath = IconPath,
        Sequence = Sequence is null ? new List<Direction>() : new List<Direction>(Sequence),
        Enabled = Enabled,
        SortOrder = SortOrder
    };
}
