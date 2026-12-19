using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class LocalizationAndOutcomeTests
{
    [Fact]
    public void Dictionaries_HaveSameKeysAndPlaceholders()
    {
        var en = Loc.Strings("en");
        var ru = Loc.Strings("ru");

        Assert.True(en.Count >= 60, $"too few English keys: {en.Count}");
        Assert.Equal(en.Keys.OrderBy(k => k, StringComparer.Ordinal), ru.Keys.OrderBy(k => k, StringComparer.Ordinal));

        foreach (var pair in en)
        {
            Assert.False(string.IsNullOrWhiteSpace(pair.Value), "empty English value: " + pair.Key);
            Assert.False(string.IsNullOrWhiteSpace(ru[pair.Key]), "empty Russian value: " + pair.Key);
            Assert.Equal(Loc.Placeholders(pair.Value), Loc.Placeholders(ru[pair.Key]));
        }
    }

    [Theory]
    [InlineData("ru", null, "ru")]
    [InlineData("ru-RU", null, "ru")]
    [InlineData("en-US", null, "en")]
    [InlineData("de-DE", null, "en")]
    [InlineData("uk", null, "en")]
    [InlineData(null, null, "en")]
    [InlineData("", null, "en")]
    [InlineData("de", "RU", "ru")]
    [InlineData("ru", "de", "ru")]
    [InlineData("ru", " en ", "en")]
    [InlineData("ru", "", "ru")]
    [InlineData("de", "zh", "en")]
    public void ResolveLanguage_MatchesRules(string? culture, string? overrideLang, string expected)
    {
        Assert.Equal(expected, Loc.ResolveLanguage(culture, overrideLang));
    }

    [Fact]
    public void Messages_AreLocalizedEnAndRu()
    {
        TestPaths.WithLanguage("en", () =>
        {
            Assert.Contains("Done. Restart MicBridge", Loc.T("msg.install.success"));
            Assert.Contains("ROOT\\VirtualAudioDriver", Loc.T("msg.conflict"));
            Assert.Contains("--install", Loc.T("cli.help"));
            Assert.Equal("Installed: yes", Loc.Format("cli.status.installed", Loc.T("cli.status.yes")));
            Assert.Contains("Speakers (Unitra Virtual Audio Cable)", Loc.T("status.installed"));
            Assert.Contains("Microphone Array (Unitra Virtual Audio Cable)", Loc.T("status.endpoints"));
            Assert.Contains("Speakers (Unitra Virtual Audio Cable)", Loc.T("confirm.uninstall.text"));
            Assert.Contains("Microphone Array (Unitra Virtual Audio Cable)", Loc.T("step.waitDevices"));
            Assert.Contains("Speakers (Unitra Virtual Audio Cable)=", Loc.T("cli.status.endpoints"));
        });

        TestPaths.WithLanguage("ru", () =>
        {
            Assert.Contains("Готово. Перезапустите MicBridge", Loc.T("msg.install.success"));
            Assert.Contains("ROOT\\VirtualAudioDriver", Loc.T("msg.conflict"));
            Assert.Contains("--install", Loc.T("cli.help"));
            Assert.Equal("Установлен: да", Loc.Format("cli.status.installed", Loc.T("cli.status.yes")));
            Assert.Contains("Speakers (Unitra Virtual Audio Cable)", Loc.T("status.installed"));
            Assert.Contains("Microphone Array (Unitra Virtual Audio Cable)", Loc.T("status.endpoints"));
            Assert.Contains("Speakers (Unitra Virtual Audio Cable)", Loc.T("confirm.uninstall.text"));
            Assert.Contains("Microphone Array (Unitra Virtual Audio Cable)", Loc.T("step.waitDevices"));
            Assert.Contains("Microphone Array (Unitra Virtual Audio Cable)=", Loc.T("cli.status.endpoints"));
            Assert.Equal("en", Loc.ResolveLanguage("en-US", null));
        });
    }

    [Theory]
    [InlineData(OutcomeKind.Success, 0)]
    [InlineData(OutcomeKind.AlreadyInstalled, 0)]
    [InlineData(OutcomeKind.RebootRequired, 10)]
    [InlineData(OutcomeKind.Conflict, 20)]
    [InlineData(OutcomeKind.ResourceError, 21)]
    [InlineData(OutcomeKind.InstallError, 22)]
    [InlineData(OutcomeKind.UninstallSuccess, 0)]
    [InlineData(OutcomeKind.UninstallNotInstalled, 0)]
    [InlineData(OutcomeKind.UninstallRebootRequired, 10)]
    [InlineData(OutcomeKind.UninstallError, 22)]
    [InlineData(OutcomeKind.NotAdministrator, 1)]
    [InlineData(OutcomeKind.UnexpectedError, 1)]
    public void OutcomeKinds_MapToExpectedExitCodes(OutcomeKind kind, int expectedCode)
    {
        Assert.Equal(expectedCode, (int)OutcomeCodes.ToExitCode(kind));
        SetupOutcome outcome = SetupOutcome.Create(kind, "detail");
        Assert.Equal(kind, outcome.Kind);
        Assert.Equal(expectedCode, outcome.Code);
        Assert.False(string.IsNullOrWhiteSpace(outcome.Message));
        Assert.Equal("detail", outcome.Detail);
    }

    [Fact]
    public void AllOutcomeKindsAreCoveredByMapping()
    {
        foreach (OutcomeKind kind in Enum.GetValues<OutcomeKind>())
        {
            string key = OutcomeCodes.MessageKey(kind);
            Assert.True(Loc.Strings("en").ContainsKey(key), "missing message key for " + kind + ": " + key);
            Assert.True(Loc.Strings("ru").ContainsKey(key), "missing Russian message key for " + kind + ": " + key);
            SetupOutcome outcome = SetupOutcome.Create(kind);
            Assert.False(string.IsNullOrWhiteSpace(outcome.Message));
            Assert.DoesNotContain("{0}", outcome.Message);
        }
    }

    [Fact]
    public void ConflictAndErrorMessages_ContainDetail()
    {
        TestPaths.WithLanguage("en", () =>
        {
            SetupOutcome conflict = SetupOutcome.Create(OutcomeKind.Conflict);
            Assert.Equal(20, conflict.Code);
            Assert.Contains("ROOT\\VirtualAudioDriver", conflict.Message);

            SetupOutcome installError = SetupOutcome.Create(OutcomeKind.InstallError, "Win32 5 (Access is denied)");
            Assert.Equal(22, installError.Code);
            Assert.Contains("Win32 5 (Access is denied)", installError.Message);

            SetupOutcome resourceError = SetupOutcome.Create(OutcomeKind.ResourceError, "bad hash");
            Assert.Equal(21, resourceError.Code);
            Assert.Equal("bad hash", resourceError.Detail);

            SetupOutcome notAdmin = SetupOutcome.Create(OutcomeKind.NotAdministrator);
            Assert.Equal(1, notAdmin.Code);
            Assert.Contains("Administrator", notAdmin.Message);
        });
    }
}
