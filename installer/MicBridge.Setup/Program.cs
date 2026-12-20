using System.Runtime.InteropServices;
using System.Text;
using MicBridge.Setup.Core;
using MicBridge.Setup.UI;

namespace MicBridge.Setup;

internal static class Program
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        CliOptions options = CliParser.Parse(args);
        Loc.Initialize();

        if (options.Command == CliCommand.Help)
        {
            WriteOut(Loc.T("cli.help"));
            return 0;
        }

        if (options.Command == CliCommand.Version)
        {
            WriteOut($"{SetupConstants.AppName} {SetupConstants.Version}");
            return 0;
        }

        SetupLog.Initialize();
        SetupLog.Info($"--- Start {SetupConstants.AppName} {SetupConstants.Version} (args: {(args.Length > 0 ? string.Join(" ", args) : "<none>")}) ---");

        if (options.Command == CliCommand.Invalid)
        {
            string message = Loc.Format("cli.invalidArgs", options.Error ?? "unknown");
            SetupLog.Warn(message);
            WriteOut(message + Environment.NewLine + Loc.T("cli.help"));
            return (int)SetupExitCode.Error;
        }

        try
        {
            if (options.Command == CliCommand.Gui)
                return RunGui();

            var engine = new SetupEngine();
            switch (options.Command)
            {
                case CliCommand.Status:
                    return RunStatus(engine, options.Json);
                case CliCommand.Install:
                    {
                        SetupOutcome outcome = engine.Install(forceReinstall: false, progress: null);
                        WriteOutcome(outcome);
                        return outcome.Code;
                    }
                case CliCommand.Uninstall:
                    {
                        SetupOutcome outcome = engine.Uninstall(progress: null);
                        WriteOutcome(outcome);
                        return outcome.Code;
                    }
                default:
                    return (int)SetupExitCode.Error;
            }
        }
        catch (Exception ex)
        {
            SetupLog.Error("Command failed with unhandled exception", ex);
            WriteOut(Loc.Format("msg.unexpected", ex.Message));
            return (int)SetupExitCode.Error;
        }
        finally
        {
            SetupLog.Info("--- Exit ---");
        }
    }

    private static int RunStatus(SetupEngine engine, bool json)
    {
        try
        {
            DriverStatusSnapshot status = engine.GetStatus(verifySignature: true);
            string output = json ? StatusFormatter.ToJson(status) : StatusFormatter.ToText(status);
            WriteOut(output);
            SetupLog.Info(
                $"Status outcome: installed={status.Installed}, conflict={status.Conflict}, " +
                $"resourcesValid={status.ResourcesValid}, exit code={(int)status.StatusExitCode}");
            return (int)status.StatusExitCode;
        }
        catch (Exception ex)
        {
            SetupLog.Error("Status query failed", ex);
            WriteOut(Loc.Format("msg.unexpected", ex.Message));
            return (int)SetupExitCode.Error;
        }
    }

    private static void WriteOutcome(SetupOutcome outcome)
    {
        string text = outcome.Message;
        if (!string.IsNullOrWhiteSpace(outcome.Detail) &&
            !outcome.Message.Contains(outcome.Detail, StringComparison.Ordinal))
        {
            text += Environment.NewLine + outcome.Detail;
        }
        if (!string.IsNullOrWhiteSpace(outcome.Warning))
            text += Environment.NewLine + outcome.Warning;
        WriteOut(text);
    }

    private static int RunGui()
    {
        try
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => SetupLog.Error("UI thread exception", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                SetupLog.Error("Unhandled exception: " + e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                SetupLog.Error("Unobserved task exception", e.Exception);
                e.SetObserved();
            };

            using var form = new SetupForm();
            Application.Run(form);
            return 0;
        }
        catch (Exception ex)
        {
            SetupLog.Error("GUI failed", ex);
            return (int)SetupExitCode.Error;
        }
    }

    private static void WriteOut(string text)
    {
        try
        {
            AttachConsole(-1);
            try { Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false); } catch { }
            Console.Out.WriteLine(text);
            Console.Out.Flush();
        }
        catch
        {
            // No parent console available (for example, launched from Explorer).
        }
    }
}
