using System.ComponentModel;
using System.Reflection;
using System.Text.Json;

namespace ArrowDeck.Localization;

/// <summary>
/// Embedded JSON-backed localizer. Default language is Simplified Chinese (zh-CN).
/// Can be used both via Localizer.Instance in code and as a XAML StaticResource ({Binding [Key], Source={StaticResource Loc}}).
/// Switching language raises PropertyChanged(string.Empty) so all bound UI labels update live.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    private static readonly Lazy<Localizer> _instance = new(() => new Localizer(registerShared: true));
    private static Localizer? _sharedInstance;

    private Dictionary<string, string> _zhCn = new(StringComparer.Ordinal);
    private Dictionary<string, string> _enUs = new(StringComparer.Ordinal);
    private string _language = ArrowDeck.Core.Applications.SupportedLanguages.ZhCn;

    public static Localizer Instance => _instance.Value;

    public Localizer() : this(registerShared: false)
    {
        // When created by XAML resource parser, forward change notifications from the shared singleton
        // so bindings on {Binding [Key], Source={StaticResource Loc}} refresh live on language switch.
        Instance.PropertyChanged += (_, _) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private Localizer(bool registerShared)
    {
        if (registerShared)
        {
            LoadDictionaries();
            _sharedInstance = this;
        }
    }

    private Localizer Effective => _sharedInstance ?? Instance;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentLanguage
    {
        get => Effective._language;
        set
        {
            var normalized = NormalizeLanguage(value);
            if (Effective._language == normalized) return;
            Effective._language = normalized;
            Effective.OnLanguageChanged();
        }
    }

    public string this[string key] => Get(key);

    public static string NormalizeLanguage(string? lang) =>
        string.Equals(lang, ArrowDeck.Core.Applications.SupportedLanguages.EnUs, StringComparison.OrdinalIgnoreCase)
            ? ArrowDeck.Core.Applications.SupportedLanguages.EnUs
            : ArrowDeck.Core.Applications.SupportedLanguages.ZhCn;

    public void SetLanguage(string? language) => CurrentLanguage = language ?? SupportedLanguagesLocal.Default;

    public string Get(string key)
    {
        var eff = Effective;
        var dict = eff._language == ArrowDeck.Core.Applications.SupportedLanguages.EnUs ? eff._enUs : eff._zhCn;
        if (dict.TryGetValue(key, out var value)) return value;
        if (eff._zhCn.TryGetValue(key, out var fallback)) return fallback;
        return key;
    }

    public string Format(string key, params object?[] args)
    {
        var template = Get(key);
        try
        {
            return string.Format(template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    private void OnLanguageChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
    }

    private void LoadDictionaries()
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (var name in asm.GetManifestResourceNames())
        {
            if (name.EndsWith("Localization.Strings.zh-CN.json", StringComparison.OrdinalIgnoreCase))
            {
                _zhCn = ReadJsonResource(asm, name);
            }
            else if (name.EndsWith("Localization.Strings.en-US.json", StringComparison.OrdinalIgnoreCase))
            {
                _enUs = ReadJsonResource(asm, name);
            }
        }
    }

    private static Dictionary<string, string> ReadJsonResource(Assembly asm, string resourceName)
    {
        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null) return new Dictionary<string, string>(StringComparer.Ordinal);
        var result = JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new Dictionary<string, string>();
        return new Dictionary<string, string>(result, StringComparer.Ordinal);
    }

    private static class SupportedLanguagesLocal
    {
        public const string Default = ArrowDeck.Core.Applications.SupportedLanguages.ZhCn;
    }
}
