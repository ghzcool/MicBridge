using System.Globalization;
using System.Text.RegularExpressions;
using MicBridge.Core.Localization;

namespace MicBridge.Tests;

public class LocalizationTests
{
    private static readonly string[] ExpectedLanguages =
    {
        "en", "ru", "es", "pt", "de", "fr", "it", "tr", "zh", "ja", "ko", "hi", "id",
    };

    private static readonly Regex PlaceholderRegex = new(@"\{(\d+)(?:[^}]*)\}", RegexOptions.Compiled);

    [Fact]
    public void SupportedLanguages_AreExactlyTheThirteenCodes()
    {
        Assert.Equal(13, Loc.SupportedLanguages.Count);
        Assert.Equal(ExpectedLanguages.OrderBy(x => x, StringComparer.Ordinal), Loc.SupportedLanguages.OrderBy(x => x, StringComparer.Ordinal));
        Assert.All(ExpectedLanguages, code => Assert.True(Loc.IsSupported(code)));
        Assert.Equal("en", Loc.DefaultLanguage);
    }

    [Theory]
    [InlineData(null, "ru-RU", "ru")]
    [InlineData(null, "de-AT", "de")]
    [InlineData(null, "pt-BR", "pt")]
    [InlineData(null, "pt-PT", "pt")]
    [InlineData(null, "zh-CN", "zh")]
    [InlineData(null, "zh-TW", "zh")]
    [InlineData(null, "ja-JP", "ja")]
    [InlineData(null, "ko-KR", "ko")]
    [InlineData(null, "hi-IN", "hi")]
    [InlineData(null, "id-ID", "id")]
    [InlineData(null, "tr-TR", "tr")]
    [InlineData(null, "it-IT", "it")]
    [InlineData(null, "fr-CA", "fr")]
    [InlineData(null, "es-MX", "es")]
    [InlineData(null, "en-GB", "en")]
    [InlineData(null, "uk-UA", "en")]   // неподдерживаемый язык → английский
    [InlineData(null, "ar-SA", "en")]
    [InlineData(null, "vi-VN", "en")]
    [InlineData(null, "", "en")]         // инвариантная культура → английский
    public void ResolveLanguage_FromSystemCulture(string? env, string cultureName, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        Assert.Equal(expected, Loc.ResolveLanguage(env, culture));
    }

    [Theory]
    [InlineData("de", "ru-RU", "de")]
    [InlineData("JA", "ru-RU", "ja")]
    [InlineData(" zh ", "en-US", "zh")]
    [InlineData("en", "ru-RU", "en")]
    [InlineData("pt", "de-DE", "pt")]
    [InlineData("", "ru-RU", "ru")]       // пустое переопределение игнорируется → системный язык
    [InlineData("   ", "ru-RU", "ru")]
    [InlineData("xx", "ru-RU", "ru")]     // неизвестный код игнорируется → системный язык
    [InlineData("xx", "uk-UA", "en")]     // неизвестный env и неподдерживаемый системный → английский
    [InlineData("de-DE", "ru-RU", "ru")]  // региональный код в env не является кодом из списка → системный язык
    [InlineData(null, "fr-FR", "fr")]
    public void ResolveLanguage_EnvironmentOverride(string? env, string cultureName, string expected)
    {
        Assert.Equal(expected, Loc.ResolveLanguage(env, CultureInfo.GetCultureInfo(cultureName)));
    }

    [Fact]
    public void IsSupported_HandlesCaseSpacesAndUnknownCodes()
    {
        Assert.True(Loc.IsSupported("de"));
        Assert.True(Loc.IsSupported("DE"));
        Assert.True(Loc.IsSupported(" ru "));
        Assert.False(Loc.IsSupported("uk"));
        Assert.False(Loc.IsSupported("de-DE"));
        Assert.False(Loc.IsSupported(""));
        Assert.False(Loc.IsSupported("   "));
        Assert.False(Loc.IsSupported(null));
    }

    [Fact]
    public void Initialize_ExplicitLanguage_SelectsTranslations()
    {
        string previous = Loc.CurrentLanguage;
        try
        {
            Loc.Initialize("de", CultureInfo.GetCultureInfo("ru-RU"));
            Assert.Equal("de", Loc.CurrentLanguage);
            Assert.Equal("Server", Loc.T(L.CardServer));
            Assert.Equal("Beenden", Loc.T(L.ButtonExit));

            Loc.Initialize("zh", CultureInfo.GetCultureInfo("en-US"));
            Assert.Equal("zh", Loc.CurrentLanguage);
            Assert.Equal("退出", Loc.T(L.ButtonExit));

            Loc.Initialize(null, CultureInfo.GetCultureInfo("ja-JP"));
            Assert.Equal("ja", Loc.CurrentLanguage);
            Assert.Equal("終了", Loc.T(L.ButtonExit));

            Loc.Initialize("zz", CultureInfo.GetCultureInfo("uk-UA"));
            Assert.Equal(Loc.DefaultLanguage, Loc.CurrentLanguage);
            Assert.Equal("Exit", Loc.T(L.ButtonExit));
        }
        finally
        {
            Loc.Initialize(previous, CultureInfo.InvariantCulture);
        }
    }

    [Fact]
    public void Initialize_UsesEnvironmentVariable_AndIgnoresEmptyOrUnknown()
    {
        string previousLanguage = Loc.CurrentLanguage;
        string? previousEnv = Environment.GetEnvironmentVariable(Loc.LanguageEnvVar);
        try
        {
            Environment.SetEnvironmentVariable(Loc.LanguageEnvVar, "ko");
            Loc.Initialize();
            Assert.Equal("ko", Loc.CurrentLanguage);
            Assert.Equal("종료", Loc.T(L.ButtonExit));

            Environment.SetEnvironmentVariable(Loc.LanguageEnvVar, "xx");
            Loc.Initialize();
            Assert.Equal(Loc.ResolveLanguage(null, CultureInfo.CurrentUICulture), Loc.CurrentLanguage);

            Environment.SetEnvironmentVariable(Loc.LanguageEnvVar, "");
            Loc.Initialize();
            Assert.Equal(Loc.ResolveLanguage(null, CultureInfo.CurrentUICulture), Loc.CurrentLanguage);
        }
        finally
        {
            Environment.SetEnvironmentVariable(Loc.LanguageEnvVar, previousEnv);
            Loc.Initialize(previousEnv, CultureInfo.CurrentUICulture);
            Assert.Equal(previousLanguage, Loc.CurrentLanguage);
        }
    }

    [Fact]
    public void AllLanguages_HaveSameCompleteKeySet_WithNonEmptyValues()
    {
        var en = Loc.GetDictionary("en");
        Assert.True(en.Count == 113, $"Ожидается ровно 113 ключей, есть {en.Count}");
        Assert.Equal(en.Count, Loc.Keys.Count);

        foreach (string lang in Loc.SupportedLanguages)
        {
            var dict = Loc.GetDictionary(lang);
            Assert.Equal(
                en.Keys.OrderBy(k => k, StringComparer.Ordinal),
                dict.Keys.OrderBy(k => k, StringComparer.Ordinal));

            foreach (var kv in dict)
            {
                Assert.False(string.IsNullOrWhiteSpace(kv.Value), $"{lang}:{kv.Key} — пустое значение");
                Assert.False(kv.Value.StartsWith(" ", StringComparison.Ordinal), $"{lang}:{kv.Key} — ведущий пробел");
                Assert.False(kv.Value.StartsWith("\t", StringComparison.Ordinal), $"{lang}:{kv.Key} — ведущая табуляция");
                Assert.DoesNotContain("\r", kv.Value, StringComparison.Ordinal);
                Assert.Equal(kv.Value.TrimEnd('\n'), kv.Value.TrimEnd('\n').TrimEnd());
            }
        }
    }

    [Fact]
    public void AllLanguages_HaveMatchingPlaceholders_AndValidBraces()
    {
        var en = Loc.GetDictionary("en");
        int placeholderKeys = 0;

        foreach (var enKv in en)
        {
            var expected = PlaceholderRegex.Matches(enKv.Value)
                .Select(m => m.Groups[1].Value)
                .Distinct()
                .OrderBy(v => v, StringComparer.Ordinal)
                .ToArray();
            if (expected.Length > 0)
                placeholderKeys++;

            foreach (string lang in Loc.SupportedLanguages)
            {
                string value = Loc.GetDictionary(lang)[enKv.Key];
                var matches = PlaceholderRegex.Matches(value);
                var actual = matches.Select(m => m.Groups[1].Value).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToArray();

                Assert.Equal(expected, actual);
                foreach (Match m in matches)
                    Assert.Equal("{" + m.Groups[1].Value + "}", m.Value);

                string stripped = PlaceholderRegex.Replace(value, string.Empty);
                Assert.DoesNotContain("{", stripped, StringComparison.Ordinal);
                Assert.DoesNotContain("}", stripped, StringComparison.Ordinal);
            }
        }

        Assert.True(placeholderKeys >= 6, $"Ключей с плейсхолдерами: {placeholderKeys}");
    }

    [Fact]
    public void Format_SubstitutesArgumentsInEveryLanguage()
    {
        foreach (string lang in Loc.SupportedLanguages)
        {
            string bindInUse = Loc.TFor(lang, L.ServerBindInUse, 47800);
            Assert.Contains("47800", bindInUse);
            Assert.Equal(2, Regex.Matches(bindInUse, "47800").Count);

            string unexpected = Loc.TFor(lang, L.ServerUnexpectedFrame, 7);
            Assert.Contains("7", unexpected);

            string connected = Loc.TFor(lang, L.HeaderConnected, "Pixel 8");
            Assert.Contains("Pixel 8", connected);

            string bindFailed = Loc.TFor(lang, L.ServerBindFailed, 47800, "Access denied");
            Assert.Contains("47800", bindFailed);
            Assert.Contains("Access denied", bindFailed);
        }

        Assert.Equal("Connected: Pixel 8", Loc.TFor("en", L.HeaderConnected, "Pixel 8"));
        Assert.Contains("47800", Loc.TFor("ru", L.ServerBindInUse, 47800));
    }

    [Fact]
    public void Format_AllPlaceholderKeys_WorkInAllLanguages()
    {
        var en = Loc.GetDictionary("en");
        foreach (var enKv in en)
        {
            var indices = PlaceholderRegex.Matches(enKv.Value).Select(m => int.Parse(m.Groups[1].Value)).ToArray();
            if (indices.Length == 0)
                continue;
            int argCount = indices.Max() + 1;
            object?[] args = Enumerable.Range(0, argCount).Select(i => (object?)("ARG" + i)).ToArray();

            foreach (string lang in Loc.SupportedLanguages)
            {
                string formatted = Loc.TFor(lang, enKv.Key, args);
                Assert.DoesNotContain("{", formatted, StringComparison.Ordinal);
                Assert.DoesNotContain("}", formatted, StringComparison.Ordinal);
                Assert.Contains("ARG0", formatted);
                for (int i = 1; i < argCount; i++)
                {
                    if (indices.Contains(i))
                        Assert.Contains("ARG" + i, formatted);
                }
            }
        }
    }

    [Fact]
    public void MissingKey_FallsBackToEnglish_ThenToKeyItself()
    {
        Assert.Equal("no.such.key", Loc.TFor("de", "no.such.key"));
        Assert.Equal("no.such.key", Loc.TFor("en", "no.such.key"));
        Assert.Equal("Exit", Loc.TFor("en", L.ButtonExit));
        Assert.Equal("Выход", Loc.TFor("ru", L.ButtonExit));
        Assert.Equal("Exit", Loc.TFor("xx", L.ButtonExit)); // неизвестный язык → английский словарь
    }

    [Fact]
    public void TechnicalNames_ArePreservedInAllTranslations()
    {
        foreach (string lang in Loc.SupportedLanguages)
        {
            Assert.StartsWith("MicBridge — ", Loc.TFor(lang, L.TooltipDisconnected), StringComparison.Ordinal);
            Assert.Contains("MicBridge", Loc.TFor(lang, L.TooltipConnected));

            string notFound = Loc.TFor(lang, L.MicNotFound);
            Assert.Contains("MicBridge Virtual Microphone", notFound);
            Assert.Contains("MicBridge.Setup.exe", notFound);
            Assert.Contains("Steam Streaming Microphone", notFound);
            Assert.Contains("VB-Audio Virtual Cable", notFound);
            Assert.Contains("MicBridge", notFound);

            string openFailed = Loc.TFor(lang, L.MicOpenFailed);
            Assert.Contains("MicBridge Virtual Microphone", openFailed);
            Assert.Contains("Steam Streaming Microphone", openFailed);
            Assert.Contains("VB-Audio Virtual Cable", openFailed);

            string help = Loc.TFor(lang, L.HelpText);
            Assert.Contains("MicBridge.exe", help);
            Assert.Contains("--show", help);
            Assert.Contains("--version", help);
            Assert.Contains("--help", help);
            Assert.True(help.Split('\n').Length >= 8, $"{lang}: справка слишком короткая");
        }
    }

    [Fact]
    public void NonEnglishLanguages_AreActuallyTranslated()
    {
        var en = Loc.GetDictionary("en");
        foreach (string lang in Loc.SupportedLanguages)
        {
            var dict = Loc.GetDictionary(lang);
            int same = en.Count(kv => string.Equals(kv.Value, dict[kv.Key], StringComparison.Ordinal));
            if (lang == "en")
            {
                Assert.Equal(en.Count, same);
            }
            else
            {
                int translated = en.Count - same;
                Assert.True(translated >= 40, $"{lang}: переведено только {translated} из {en.Count} строк");
                Assert.True(same <= en.Count / 2, $"{lang}: слишком много строк совпадает с английскими ({same})");
            }
        }
    }

    [Theory]
    [InlineData(L.CardPcAudio)]
    [InlineData(L.PcAudioConnectPhone)]
    [InlineData(L.PcAudioUnsupported)]
    [InlineData(L.PcAudioOff)]
    [InlineData(L.PcAudioOn)]
    [InlineData(L.PcAudioErrorFallback)]
    [InlineData(L.PcAudioUnavailableMessage)]
    [InlineData(L.A11yPcAudioToggle)]
    [InlineData(L.HelloBadFeatures)]
    [InlineData(L.ServerUnsupportedFeature)]
    [InlineData(L.ServerBadSpeaker)]
    public void PcAudioKeys_AreTranslatedInEveryLanguage(string key)
    {
        var en = Loc.GetDictionary("en");
        string english = en[key];
        foreach (string lang in Loc.SupportedLanguages)
        {
            string value = Loc.GetDictionary(lang)[key];
            Assert.False(string.IsNullOrWhiteSpace(value), $"{lang}:{key}");
            if (lang != "en")
                Assert.NotEqual(english, value);
        }
    }

    [Fact]
    public void PcAudioLabels_RussianAndEnglish()
    {
        Assert.Equal("Phone speaker", Loc.TFor("en", L.CardPcAudio));
        Assert.Equal("Звук на телефон", Loc.TFor("ru", L.CardPcAudio));
        Assert.Equal("Sending to phone", Loc.TFor("en", L.PcAudioOn));
        Assert.Equal("Передаётся на телефон", Loc.TFor("ru", L.PcAudioOn));
        Assert.Equal("Connect a phone", Loc.TFor("en", L.PcAudioConnectPhone));
        Assert.Equal("Подключите телефон", Loc.TFor("ru", L.PcAudioConnectPhone));
        Assert.Equal("Not supported by this phone", Loc.TFor("en", L.PcAudioUnsupported));
        Assert.Equal("Недоступно для этого телефона", Loc.TFor("ru", L.PcAudioUnsupported));
    }

    [Theory]
    [InlineData(L.UpdateTitle)]
    [InlineData(L.UpdateCheck)]
    [InlineData(L.UpdateChecking)]
    [InlineData(L.UpdateUpToDate)]
    [InlineData(L.UpdateAvailable)]
    [InlineData(L.UpdateInstall)]
    [InlineData(L.UpdateDownloading)]
    [InlineData(L.UpdateRestarting)]
    [InlineData(L.UpdateIdle)]
    [InlineData(L.UpdateOpenRelease)]
    [InlineData(L.UpdateErrorCheck)]
    [InlineData(L.UpdateErrorMissingAsset)]
    [InlineData(L.UpdateErrorChecksum)]
    [InlineData(L.UpdateErrorDownload)]
    [InlineData(L.UpdateErrorNotWritable)]
    [InlineData(L.UpdateErrorInstall)]
    public void UpdateKeys_AreTranslatedInEveryLanguage(string key)
    {
        var en = Loc.GetDictionary("en");
        string english = en[key];
        Assert.False(string.IsNullOrWhiteSpace(english), $"en:{key}");
        foreach (string lang in Loc.SupportedLanguages)
        {
            string value = Loc.GetDictionary(lang)[key];
            Assert.False(string.IsNullOrWhiteSpace(value), $"{lang}:{key}");
            if (lang != "en")
                Assert.NotEqual(english, value);
        }
    }

    [Theory]
    [InlineData(L.VideoTitle)]
    [InlineData(L.VideoWaiting)]
    [InlineData(L.VideoStreaming)]
    [InlineData(L.VideoUnavailableSetup)]
    [InlineData(L.VideoUnsupported)]
    [InlineData(L.VideoCameraUnavailable)]
    [InlineData(L.VideoErrorNotConnected)]
    [InlineData(L.VideoErrorUnsupported)]
    [InlineData(L.VideoErrorProtocol)]
    public void VideoKeys_AreTranslatedInEveryLanguage(string key)
    {
        var en = Loc.GetDictionary("en");
        string english = en[key];
        Assert.False(string.IsNullOrWhiteSpace(english), $"en:{key}");
        foreach (string lang in Loc.SupportedLanguages)
        {
            string value = Loc.GetDictionary(lang)[key];
            Assert.False(string.IsNullOrWhiteSpace(value), $"{lang}:{key}");
            if (lang != "en")
                Assert.NotEqual(english, value);
        }
    }

    [Fact]
    public void AutostartKey_IsTranslatedInEveryLanguage()
    {
        var en = Loc.GetDictionary("en");
        string english = en[L.AutostartTitle];
        Assert.Equal("Start with Windows", english);
        Assert.Equal("Запуск с Windows", Loc.TFor("ru", L.AutostartTitle));
        foreach (string lang in Loc.SupportedLanguages)
        {
            string value = Loc.GetDictionary(lang)[L.AutostartTitle];
            Assert.False(string.IsNullOrWhiteSpace(value), $"{lang}:{L.AutostartTitle}");
            if (lang != "en")
                Assert.NotEqual(english, value);
        }
    }

    [Fact]
    public void VideoLabels_RussianAndEnglish()
    {
        Assert.Equal("Virtual camera", Loc.TFor("en", L.VideoTitle));
        Assert.Equal("Виртуальная камера", Loc.TFor("ru", L.VideoTitle));
        Assert.Equal("Waiting for phone", Loc.TFor("en", L.VideoWaiting));
        Assert.Equal("Ожидание телефона", Loc.TFor("ru", L.VideoWaiting));
        Assert.Equal("Video from phone", Loc.TFor("en", L.VideoStreaming));
        Assert.Equal("Видео с телефона", Loc.TFor("ru", L.VideoStreaming));
        Assert.Equal("Unavailable (run MicBridge.Setup.exe)", Loc.TFor("en", L.VideoUnavailableSetup));
        Assert.Equal("Недоступна (запустите MicBridge.Setup.exe)", Loc.TFor("ru", L.VideoUnavailableSetup));
        Assert.Equal("Not supported by Windows", Loc.TFor("en", L.VideoUnsupported));
        Assert.Equal("Camera unavailable", Loc.TFor("en", L.VideoCameraUnavailable));
        Assert.Contains("MicBridge.Setup.exe", Loc.TFor("ru", L.VideoUnavailableSetup));
    }

    [Fact]
    public void UpdateLabels_RussianAndEnglish()
    {
        Assert.Equal("Updates", Loc.TFor("en", L.UpdateTitle));
        Assert.Equal("Обновления", Loc.TFor("ru", L.UpdateTitle));
        Assert.Equal("You have the latest version", Loc.TFor("en", L.UpdateUpToDate));
        Assert.Equal("Установлена последняя версия", Loc.TFor("ru", L.UpdateUpToDate));
        Assert.Equal("Update v{0} is available", Loc.TFor("en", L.UpdateAvailable));
        Assert.Equal("Update v1.4.0 is available", Loc.TFor("en", L.UpdateAvailable, "1.4.0"));
        Assert.Equal("Доступно обновление v1.4.0", Loc.TFor("ru", L.UpdateAvailable, "1.4.0"));
        Assert.Equal("Downloading… 42%", Loc.TFor("en", L.UpdateDownloading, 42));
        Assert.Equal("Загрузка… 42%", Loc.TFor("ru", L.UpdateDownloading, 42));
        Assert.Contains("MicBridge.exe", Loc.TFor("ru", L.UpdateErrorMissingAsset));
    }

    [Fact]
    public void ExitLabel_IsLocalizedInEveryLanguage()
    {
        var labels = Loc.SupportedLanguages.ToDictionary(l => l, l => Loc.TFor(l, L.ButtonExit));
        Assert.Equal("Exit", labels["en"]);
        Assert.Equal("Выход", labels["ru"]);
        Assert.Equal("Salir", labels["es"]);
        Assert.Equal("Sair", labels["pt"]);
        Assert.Equal("Beenden", labels["de"]);
        Assert.Equal("Quitter", labels["fr"]);
        Assert.Equal("Esci", labels["it"]);
        Assert.Equal("Çıkış", labels["tr"]);
        Assert.Equal("退出", labels["zh"]);
        Assert.Equal("終了", labels["ja"]);
        Assert.Equal("종료", labels["ko"]);
        Assert.Equal("बाहर निकलें", labels["hi"]);
        Assert.Equal("Keluar", labels["id"]);
    }
}
