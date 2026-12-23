using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Glyph.Core.Logging;

namespace ArrowDeck.Core.Applications;

/// <summary>
/// Thread-safe JSON repository for %APPDATA%\ArrowDeck\config.json.
/// Uses stable Guid IDs, atomic writes, a last-known-good .bak file, corrupt JSON backup and schema migration hooks.
/// </summary>
public sealed class ApplicationRepository
{
    private readonly object _sync = new();
    private ArrowDeckConfig _config = new();

    public static JsonSerializerOptions SerializerOptions { get; } = CreateSerializerOptions();

    public string ConfigDirectory { get; }
    public string ConfigPath { get; }
    public string IconsDirectory { get; }
    public string CustomArrowsDirectory { get; }

    public ConfigRecoveryKind LastRecoveryKind { get; private set; }
    public string? LastBackupPath { get; private set; }

    public event EventHandler? Changed;

    public ApplicationRepository(string? configDirectory = null, bool loadOnCreate = true)
    {
        ConfigDirectory = string.IsNullOrWhiteSpace(configDirectory)
            ? AppPaths.ConfigDirectory
            : Path.GetFullPath(configDirectory);
        ConfigPath = Path.Combine(ConfigDirectory, "config.json");
        IconsDirectory = Path.Combine(ConfigDirectory, "icons");
        CustomArrowsDirectory = Path.Combine(ConfigDirectory, "arrows");

        if (loadOnCreate)
        {
            LoadFromDisk();
        }
    }

    private static JsonSerializerOptions CreateSerializerOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new JsonStringEnumConverter() }
    };

    public void LoadFromDisk()
    {
        lock (_sync)
        {
            LastRecoveryKind = ConfigRecoveryKind.None;
            LastBackupPath = null;
            Directory.CreateDirectory(ConfigDirectory);

            if (!File.Exists(ConfigPath))
            {
                _config = new ArrowDeckConfig();
                SaveLocked();
                LastRecoveryKind = ConfigRecoveryKind.DefaultsCreated;
                Logger.Info($"Config created with defaults: {ConfigPath}");
                return;
            }

            string text;
            try
            {
                text = File.ReadAllText(ConfigPath);
            }
            catch (Exception ex)
            {
                Logger.Error("Failed reading config file", ex);
                RecoverFromBadFile(ConfigRecoveryKind.CorruptBackedUp, "corrupt");
                return;
            }

            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    throw new JsonException("Root must be a JSON object");
                }

                var schemaVersion = ArrowDeckConfig.CurrentSchemaVersion;
                if (doc.RootElement.TryGetProperty("schemaVersion", out var sv) &&
                    sv.ValueKind == JsonValueKind.Number && sv.TryGetInt32(out var n))
                {
                    schemaVersion = n;
                }

                if (schemaVersion > ArrowDeckConfig.CurrentSchemaVersion)
                {
                    RecoverFromBadFile(ConfigRecoveryKind.UnsupportedSchemaBackedUp, "unsupported");
                    return;
                }

                var parsed = JsonSerializer.Deserialize<ArrowDeckConfig>(text, SerializerOptions);
                if (parsed is null)
                {
                    throw new JsonException("Deserialized config was null");
                }

                parsed.SchemaVersion = ArrowDeckConfig.CurrentSchemaVersion;
                parsed.Settings ??= new ArrowDeckSettings();
                parsed.Applications ??= new List<ApplicationEntry>();
                parsed.Settings.Normalize();
                NormalizeEntries(parsed.Applications);

                _config = parsed;
                Logger.Info($"Config loaded: {parsed.Applications.Count} applications, schemaVersion={parsed.SchemaVersion}");
            }
            catch (Exception ex) when (ex is JsonException || ex is FormatException || ex is ArgumentException)
            {
                Logger.Error("Config JSON is corrupt; backing up and restoring defaults", ex);
                RecoverFromBadFile(ConfigRecoveryKind.CorruptBackedUp, "corrupt");
            }
        }
    }

    private void RecoverFromBadFile(ConfigRecoveryKind kind, string prefix)
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var backup = Path.Combine(ConfigDirectory, $"config.{prefix}-{timestamp}.json");
        int counter = 1;
        while (File.Exists(backup))
        {
            backup = Path.Combine(ConfigDirectory, $"config.{prefix}-{timestamp}-{counter++}.json");
        }

        try
        {
            File.Copy(ConfigPath, backup, overwrite: false);
            LastBackupPath = backup;
        }
        catch (Exception ex)
        {
            Logger.Error("Failed to back up bad config file", ex);
        }

        LastRecoveryKind = kind;
        _config = new ArrowDeckConfig();
        SaveLocked();
    }

    private static void NormalizeEntries(List<ApplicationEntry> entries)
    {
        var seenIds = new HashSet<Guid>();
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e.Id == Guid.Empty || !seenIds.Add(e.Id))
            {
                e.Id = Guid.NewGuid();
                seenIds.Add(e.Id);
            }
            e.Name ??= string.Empty;
            e.TargetPath ??= string.Empty;
            e.Sequence ??= new List<Direction>();
            e.Sequence = e.Sequence.Where(d => Enum.IsDefined(typeof(Direction), d)).ToList();
            e.SortOrder = i;
        }
    }

    public ArrowDeckConfig GetSnapshot()
    {
        lock (_sync) return _config.Clone();
    }

    public ArrowDeckSettings GetSettings()
    {
        lock (_sync) return _config.Settings.Clone();
    }

    public IReadOnlyList<ApplicationEntry> GetApplications()
    {
        lock (_sync) return _config.Applications.OrderBy(a => a.SortOrder).Select(a => a.Clone()).ToList();
    }

    public ApplicationEntry? GetApplication(Guid id)
    {
        lock (_sync) return _config.Applications.FirstOrDefault(a => a.Id == id)?.Clone();
    }

    public bool SaveSettings(ArrowDeckSettings settings)
    {
        if (settings is null) return false;
        if (!ActivationKeyHelper.TryParse(settings.ActivationKey, out _))
        {
            return false;
        }

        lock (_sync)
        {
            var candidate = settings.Clone();
            candidate.Normalize();
            _config.Settings = candidate;
            try
            {
                SaveLocked();
            }
            catch (Exception ex)
            {
                Logger.Error("Failed saving settings", ex);
                return false;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// Saves a candidate config mutation atomically via the provided mutator.
    /// Mutator receives an isolated deep copy; on failure nothing on disk or in memory changes.
    /// </summary>
    public ConfigOperationResult Mutate(Func<ArrowDeckConfig, ConfigOperationResult> mutator)
    {
        ArgumentNullException.ThrowIfNull(mutator);

        ArrowDeckConfig working;
        lock (_sync) working = _config.Clone();

        ConfigOperationResult result;
        try
        {
            result = mutator(working);
        }
        catch (Exception ex)
        {
            Logger.Error("Config mutator threw exception", ex);
            return ConfigOperationResult.Fail(ConfigErrorCode.IoError);
        }

        if (!result.Success)
        {
            return result;
        }

        working.Settings ??= new ArrowDeckSettings();
        working.Applications ??= new List<ApplicationEntry>();
        working.Settings.Normalize();
        NormalizeEntries(working.Applications);

        lock (_sync)
        {
            try
            {
                SaveConfigAtomic(working);
                _config = working;
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to persist config", ex);
                return ConfigOperationResult.Fail(ConfigErrorCode.IoError);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return ConfigOperationResult.Ok();
    }

    public ConfigOperationResult AddApplication(ApplicationEntry entry, out Guid assignedId, bool autoAssignSequence = true)
    {
        assignedId = Guid.Empty;
        if (entry is null) return ConfigOperationResult.Fail(ConfigErrorCode.NameRequired);
        if (string.IsNullOrWhiteSpace(entry.Name)) return ConfigOperationResult.Fail(ConfigErrorCode.NameRequired);
        if (string.IsNullOrWhiteSpace(entry.TargetPath)) return ConfigOperationResult.Fail(ConfigErrorCode.TargetPathRequired);

        var copy = entry.Clone();
        copy.Name = copy.Name.Trim();
        copy.TargetPath = copy.TargetPath.Trim();
        var newId = copy.Id == Guid.Empty ? Guid.NewGuid() : copy.Id;
        copy.Id = newId;

        var result = Mutate(cfg =>
        {
            if (cfg.Applications.Any(a => a.Id == newId))
            {
                newId = Guid.NewGuid();
                copy.Id = newId;
            }

            // Only auto-assign if no sequence was provided and auto-assignment requested; never touch other entries.
            if (copy.Sequence.Count == 0 && autoAssignSequence)
            {
                if (!SequenceGenerator.TryGenerate(cfg.Applications, excludeId: null, out var generated) || generated is null)
                {
                    return ConfigOperationResult.Fail(ConfigErrorCode.SequenceInvalidLength);
                }
                copy.Sequence = generated;
            }

            var validation = SequenceValidator.ValidateForSave(copy.Sequence, cfg.Applications, excludingId: null, isCandidateEnabled: copy.Enabled);
            if (!validation.IsValid)
            {
                if (validation.Error == SequenceValidationError.Conflict)
                {
                    return ConfigOperationResult.Fail(ConfigErrorCode.SequenceConflict, GetDistinctConflictNames(validation));
                }
                return ConfigOperationResult.Fail(ConfigErrorCode.SequenceInvalidLength, copy.Sequence.Count.ToString());
            }

            copy.SortOrder = cfg.Applications.Count == 0 ? 0 : cfg.Applications.Max(a => a.SortOrder) + 1;
            cfg.Applications.Add(copy);
            return ConfigOperationResult.Ok();
        });

        if (result.Success)
        {
            assignedId = copy.Id;
        }
        return result;
    }

    public ConfigOperationResult UpdateApplication(ApplicationEntry updated)
    {
        if (updated is null) return ConfigOperationResult.Fail(ConfigErrorCode.NameRequired);
        if (string.IsNullOrWhiteSpace(updated.Name)) return ConfigOperationResult.Fail(ConfigErrorCode.NameRequired);
        if (string.IsNullOrWhiteSpace(updated.TargetPath)) return ConfigOperationResult.Fail(ConfigErrorCode.TargetPathRequired);

        return Mutate(cfg =>
        {
            var idx = cfg.Applications.FindIndex(a => a.Id == updated.Id);
            if (idx < 0) return ConfigOperationResult.Fail(ConfigErrorCode.NotFound);

            var copy = updated.Clone();
            copy.Name = copy.Name.Trim();
            copy.TargetPath = copy.TargetPath.Trim();
            copy.Id = cfg.Applications[idx].Id;           // stable identity never changes
            copy.SortOrder = cfg.Applications[idx].SortOrder; // reorder only via MoveApplication

            var validation = SequenceValidator.ValidateForSave(copy.Sequence, cfg.Applications, excludingId: copy.Id, isCandidateEnabled: copy.Enabled);
            if (!validation.IsValid)
            {
                if (validation.Error == SequenceValidationError.Conflict)
                {
                    return ConfigOperationResult.Fail(ConfigErrorCode.SequenceConflict, GetDistinctConflictNames(validation));
                }
                return ConfigOperationResult.Fail(ConfigErrorCode.SequenceInvalidLength, copy.Sequence.Count.ToString());
            }

            cfg.Applications[idx] = copy;
            return ConfigOperationResult.Ok();
        });
    }

    public ConfigOperationResult AutoAssignSequence(Guid id)
    {
        return Mutate(cfg =>
        {
            var entry = cfg.Applications.FirstOrDefault(a => a.Id == id);
            if (entry is null) return ConfigOperationResult.Fail(ConfigErrorCode.NotFound);

            if (!SequenceGenerator.TryGenerate(cfg.Applications, excludeId: id, out var generated) || generated is null)
            {
                return ConfigOperationResult.Fail(ConfigErrorCode.SequenceInvalidLength);
            }

            var validation = SequenceValidator.ValidateForSave(generated, cfg.Applications, excludingId: id);
            if (!validation.IsValid)
            {
                return ConfigOperationResult.Fail(ConfigErrorCode.SequenceConflict, GetDistinctConflictNames(validation));
            }

            entry.Sequence = generated;
            return ConfigOperationResult.Ok();
        });
    }

    private static string[] GetDistinctConflictNames(SequenceValidationResult validation) =>
        validation.Conflicts.Select(c => c.ConflictingEntry.Name).Distinct(StringComparer.Ordinal).ToArray();

    public ConfigOperationResult RemoveApplication(Guid id)
    {
        return Mutate(cfg =>
        {
            var removed = cfg.Applications.RemoveAll(a => a.Id == id);
            if (removed == 0) return ConfigOperationResult.Fail(ConfigErrorCode.NotFound);
            ReorderSortOrders(cfg.Applications);
            return ConfigOperationResult.Ok();
        });
    }

    public ConfigOperationResult SetEnabled(Guid id, bool enabled)
    {
        return Mutate(cfg =>
        {
            var item = cfg.Applications.FirstOrDefault(a => a.Id == id);
            if (item is null) return ConfigOperationResult.Fail(ConfigErrorCode.NotFound);
            item.Enabled = enabled;

            if (enabled)
            {
                var validation = SequenceValidator.ValidateForSave(item.Sequence, cfg.Applications, excludingId: id);
                if (!validation.IsValid)
                {
                    if (validation.Error == SequenceValidationError.Conflict)
                    {
                        return ConfigOperationResult.Fail(ConfigErrorCode.SequenceConflict, GetDistinctConflictNames(validation));
                    }
                    return ConfigOperationResult.Fail(ConfigErrorCode.SequenceInvalidLength, item.Sequence.Count.ToString());
                }
            }
            return ConfigOperationResult.Ok();
        });
    }

    public ConfigOperationResult MoveApplication(Guid id, int targetIndex)
    {
        return Mutate(cfg =>
        {
            var ordered = cfg.Applications.OrderBy(a => a.SortOrder).ToList();
            var idx = ordered.FindIndex(a => a.Id == id);
            if (idx < 0) return ConfigOperationResult.Fail(ConfigErrorCode.NotFound);

            var item = ordered[idx];
            ordered.RemoveAt(idx);
            var clamped = Math.Clamp(targetIndex, 0, ordered.Count);
            ordered.Insert(clamped, item);
            for (int i = 0; i < ordered.Count; i++) ordered[i].SortOrder = i;
            cfg.Applications = ordered;
            return ConfigOperationResult.Ok();
        });
    }

    private static void ReorderSortOrders(List<ApplicationEntry> entries)
    {
        var ordered = entries.OrderBy(e => e.SortOrder).ToList();
        entries.Clear();
        for (int i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
            entries.Add(ordered[i]);
        }
    }

    private void SaveLocked()
    {
        SaveConfigAtomic(_config);
    }

    private void SaveConfigAtomic(ArrowDeckConfig config)
    {
        Directory.CreateDirectory(ConfigDirectory);
        var json = JsonSerializer.Serialize(config, SerializerOptions);
        var tmpPath = ConfigPath + ".tmp";
        var bakPath = ConfigPath + ".bak";

        File.WriteAllText(tmpPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        if (File.Exists(ConfigPath))
        {
            try { File.Copy(ConfigPath, bakPath, overwrite: true); } catch { }
        }

        File.Move(tmpPath, ConfigPath, overwrite: true);
    }
}
