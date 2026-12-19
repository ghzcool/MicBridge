using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class CliParserTests
{
    [Fact]
    public void Parse_NoArgs_ReturnsGui()
    {
        CliOptions options = CliParser.Parse(Array.Empty<string>());
        Assert.Equal(CliCommand.Gui, options.Command);
        Assert.False(options.Silent);
        Assert.False(options.Json);
        Assert.Null(options.Error);
    }

    [Theory]
    [InlineData("--install", CliCommand.Install)]
    [InlineData("--uninstall", CliCommand.Uninstall)]
    [InlineData("--status", CliCommand.Status)]
    [InlineData("--help", CliCommand.Help)]
    [InlineData("--version", CliCommand.Version)]
    public void Parse_SingleCommand_Works(string arg, CliCommand expected)
    {
        CliOptions options = CliParser.Parse(new[] { arg });
        Assert.Equal(expected, options.Command);
        Assert.Null(options.Error);
    }

    [Fact]
    public void Parse_InstallSilent()
    {
        CliOptions options = CliParser.Parse(new[] { "--install", "--silent" });
        Assert.Equal(CliCommand.Install, options.Command);
        Assert.True(options.Silent);
        Assert.False(options.Json);
        Assert.Null(options.Error);
    }

    [Fact]
    public void Parse_UninstallSilent()
    {
        CliOptions options = CliParser.Parse(new[] { "--uninstall", "--silent" });
        Assert.Equal(CliCommand.Uninstall, options.Command);
        Assert.True(options.Silent);
    }

    [Fact]
    public void Parse_StatusJson()
    {
        CliOptions options = CliParser.Parse(new[] { "--status", "--json" });
        Assert.Equal(CliCommand.Status, options.Command);
        Assert.True(options.Json);
        Assert.False(options.Silent);
    }

    [Fact]
    public void Parse_CaseInsensitiveAndSilentStatus()
    {
        CliOptions options = CliParser.Parse(new[] { "--STATUS", "--SILENT", "--JSON" });
        Assert.Equal(CliCommand.Status, options.Command);
        Assert.True(options.Json);
        Assert.True(options.Silent);
    }

    [Theory]
    [InlineData("--install", "--uninstall")]
    [InlineData("--status", "--install")]
    [InlineData("--bogus")]
    [InlineData("--silent")]
    [InlineData("--json")]
    [InlineData("--install", "--json")]
    [InlineData("--uninstall", "--json")]
    public void Parse_InvalidCombinations(params string[] args)
    {
        CliOptions options = CliParser.Parse(args);
        Assert.Equal(CliCommand.Invalid, options.Command);
        Assert.False(string.IsNullOrWhiteSpace(options.Error));
    }
}
