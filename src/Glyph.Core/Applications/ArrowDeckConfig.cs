using System.Text.Json.Serialization;

namespace ArrowDeck.Core.Applications;

public sealed class ArrowDeckConfig
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("settings")]
    public ArrowDeckSettings Settings { get; set; } = new();

    [JsonPropertyName("applications")]
    public List<ApplicationEntry> Applications { get; set; } = new();

    public ArrowDeckConfig Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Settings = (Settings ?? new ArrowDeckSettings()).Clone(),
        Applications = (Applications ?? new List<ApplicationEntry>()).Select(a => a.Clone()).ToList()
    };
}

public enum ConfigErrorCode
{
    None = 0,
    NameRequired,
    TargetPathRequired,
    NotFound,
    SequenceInvalidLength,
    SequenceConflict,
    InvalidActivationKey,
    InvalidSettingValue,
    IoError
}

public enum ConfigRecoveryKind
{
    None = 0,
    DefaultsCreated,
    CorruptBackedUp,
    UnsupportedSchemaBackedUp
}

public sealed class ConfigOperationResult
{
    public bool Success { get; init; }
    public ConfigErrorCode ErrorCode { get; init; }
    public IReadOnlyList<string> Details { get; init; } = Array.Empty<string>();

    public static ConfigOperationResult Ok() => new() { Success = true, ErrorCode = ConfigErrorCode.None };

    public static ConfigOperationResult Fail(ConfigErrorCode code, params string[] details) =>
        new() { Success = false, ErrorCode = code, Details = details };
}
