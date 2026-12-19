namespace MicBridge.Setup.Core;

public enum CliCommand
{
    Gui,
    Install,
    Uninstall,
    Status,
    Help,
    Version,
    Invalid
}

public sealed record CliOptions(CliCommand Command, bool Silent, bool Json, string? Error)
{
    public static CliOptions Gui { get; } = new(CliCommand.Gui, false, false, null);
}

public static class CliParser
{
    public static CliOptions Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
            return CliOptions.Gui;

        bool silent = false;
        bool json = false;
        bool help = false;
        bool version = false;
        var commands = new List<CliCommand>();

        foreach (string raw in args)
        {
            string arg = (raw ?? string.Empty).Trim();
            switch (arg.ToLowerInvariant())
            {
                case "--install":
                    commands.Add(CliCommand.Install);
                    break;
                case "--uninstall":
                    commands.Add(CliCommand.Uninstall);
                    break;
                case "--status":
                    commands.Add(CliCommand.Status);
                    break;
                case "--silent":
                    silent = true;
                    break;
                case "--json":
                    json = true;
                    break;
                case "--help":
                case "-h":
                case "/?":
                    help = true;
                    break;
                case "--version":
                    version = true;
                    break;
                default:
                    return Invalid($"unknown argument '{raw}'");
            }
        }

        if (help)
            return new CliOptions(CliCommand.Help, silent, json, null);
        if (version)
            return new CliOptions(CliCommand.Version, silent, json, null);
        if (commands.Count == 0)
            return Invalid("no command specified");
        if (commands.Count > 1)
            return Invalid("multiple commands specified");

        CliCommand command = commands[0];
        if (json && command != CliCommand.Status)
            return Invalid("--json is only supported with --status");

        return new CliOptions(command, silent, json, null);
    }

    private static CliOptions Invalid(string error) =>
        new(CliCommand.Invalid, false, false, error);
}
