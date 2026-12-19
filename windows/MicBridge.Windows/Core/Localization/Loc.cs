using System.Collections.Frozen;
using System.Globalization;

namespace MicBridge.Core.Localization;

/// <summary>
/// Встроенный механизм локализации Windows-приложения: словари по кодам языков без внешних файлов и satellite-сборок.
/// Язык выбирается один раз при старте: MICBRIDGE_LANG (непустой поддерживаемый код) → CurrentUICulture.TwoLetterISOLanguageName → английский fallback.
/// </summary>
public static class Loc
{
    public const string DefaultLanguage = "en";
    public const string LanguageEnvVar = "MICBRIDGE_LANG";

    public static readonly IReadOnlyList<string> SupportedLanguages = new[]
    {
        "en", "ru", "es", "pt", "de", "fr", "it", "tr", "zh", "ja", "ko", "hi", "id",
    };

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Dictionaries =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en"] = Strings.En,
            ["ru"] = Strings.Ru,
            ["es"] = Strings.Es,
            ["pt"] = Strings.Pt,
            ["de"] = Strings.De,
            ["fr"] = Strings.Fr,
            ["it"] = Strings.It,
            ["tr"] = Strings.Tr,
            ["zh"] = Strings.Zh,
            ["ja"] = Strings.Ja,
            ["ko"] = Strings.Ko,
            ["hi"] = Strings.Hi,
            ["id"] = Strings.Id,
        };

    private static volatile string _currentLanguage;

    static Loc()
    {
        _currentLanguage = ResolveLanguage(Environment.GetEnvironmentVariable(LanguageEnvVar), CultureInfo.CurrentUICulture);
    }

    /// <summary>Текущий язык интерфейса (код из SupportedLanguages).</summary>
    public static string CurrentLanguage => _currentLanguage;

    /// <summary>Перечитывает язык из переменной окружения MICBRIDGE_LANG и текущей UI-культуры.</summary>
    public static void Initialize()
    {
        Initialize(Environment.GetEnvironmentVariable(LanguageEnvVar), CultureInfo.CurrentUICulture);
    }

    /// <summary>Явная установка языка (используется при старте и в тестах).</summary>
    public static void Initialize(string? environmentOverride, CultureInfo? uiCulture)
    {
        _currentLanguage = ResolveLanguage(environmentOverride, uiCulture);
    }

    /// <summary>
    /// Правило выбора языка: непустой поддерживаемый код из envOverride → код из uiCulture.TwoLetterISOLanguageName → "en".
    /// Пустое или неизвестное значение envOverride игнорируется.
    /// </summary>
    public static string ResolveLanguage(string? environmentOverride, CultureInfo? uiCulture)
    {
        string? envCode = NormalizeCode(environmentOverride);
        if (envCode != null && IsSupported(envCode))
            return envCode;

        string? cultureCode = null;
        try
        {
            cultureCode = NormalizeCode(uiCulture?.TwoLetterISOLanguageName);
        }
        catch (CultureNotFoundException)
        {
            // нераспознанная культура — используем fallback
        }

        if (cultureCode != null && IsSupported(cultureCode))
            return cultureCode;

        return DefaultLanguage;
    }

    public static bool IsSupported(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return false;
        return Dictionaries.ContainsKey(code.Trim().ToLowerInvariant());
    }

    /// <summary>Строка на текущем языке. Если ключа нет — английский вариант, затем сам ключ.</summary>
    public static string T(string key) => TFor(_currentLanguage, key);

    /// <summary>Строка на текущем языке с форматированием ({0}, {1}, ...).</summary>
    public static string T(string key, params object?[] args) => TFor(_currentLanguage, key, args);

    /// <summary>Строка на указанном языке (с fallback на английский).</summary>
    public static string TFor(string language, string key, params object?[] args)
    {
        var dictionary = Dictionaries.TryGetValue(language, out var d) ? d : Dictionaries[DefaultLanguage];
        if (!dictionary.TryGetValue(key, out string? template))
        {
            if (!Dictionaries[DefaultLanguage].TryGetValue(key, out template))
                template = key;
        }

        if (args == null || args.Length == 0)
            return template;

        return string.Format(CultureInfo.InvariantCulture, template, args);
    }

    /// <summary>Словарь указанного языка (для тестов полноты и для диагностики).</summary>
    public static IReadOnlyDictionary<string, string> GetDictionary(string language) =>
        Dictionaries.TryGetValue(language, out var d) ? d : Dictionaries[DefaultLanguage];

    /// <summary>Полный набор ключей (по английскому словарю).</summary>
    public static IReadOnlyCollection<string> Keys => Strings.En.Keys;

    private static string? NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        return code.Trim().ToLowerInvariant();
    }
}

/// <summary>Встроенные словари строк (по одному файлу Strings.&lt;код&gt;.cs на язык).</summary>
internal static partial class Strings
{
    internal static FrozenDictionary<string, string> Create(Dictionary<string, string> values) =>
        values.ToFrozenDictionary(StringComparer.Ordinal);
}
