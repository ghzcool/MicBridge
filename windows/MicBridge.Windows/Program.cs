using System.Runtime.InteropServices;
using System.Text;
using MicBridge.Core;
using MicBridge.Core.Localization;
using MicBridge.Core.Updates;
using MicBridge.Core.Video;
using MicBridge.UI;

namespace MicBridge;

internal static class Program
{
    private const string MutexName = @"Local\MicBridge.Windows.SingleInstance";
    private const string ShowEventName = @"Local\MicBridge.Windows.ShowPanel";

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    [STAThread]
    private static int Main(string[] args)
    {
        // Язык интерфейса: MICBRIDGE_LANG (поддерживаемый код) → язык системы → английский.
        Loc.Initialize();

        bool show = HasArg(args, "--show") || HasArg(args, "--show-panel");
        if (HasArg(args, "--version"))
        {
            WriteConsole($"{AppInfo.Name} {AppInfo.Version}");
            return 0;
        }
        if (HasArg(args, "--help") || HasArg(args, "-h") || HasArg(args, "/?"))
        {
            WriteConsole(Loc.T(L.HelpText));
            return 0;
        }
        if (HasArg(args, "--check-updates"))
            return CheckUpdatesCli();
        if (HasArg(args, "--vcam-status"))
            return VirtualCameraStatusCli();
        if (HasArg(args, "--autostart-status"))
            return AutostartStatusCli();
        if (HasArg(args, "--autostart") || args.Any(a => a.StartsWith("--autostart=", StringComparison.OrdinalIgnoreCase)))
            return AutostartSetCli(args);

        // Диагностическое переопределение имён объектов одного экземпляра (для параллельного тестового запуска).
        string instanceSuffix = NormalizeInstanceSuffix(Environment.GetEnvironmentVariable("MICBRIDGE_INSTANCE_SUFFIX"));
        string mutexName = instanceSuffix.Length == 0 ? MutexName : MutexName + "." + instanceSuffix;
        string showEventName = instanceSuffix.Length == 0 ? ShowEventName : ShowEventName + "." + instanceSuffix;

        Mutex mutex;
        bool createdNew;
        try
        {
            mutex = new Mutex(initiallyOwned: true, mutexName, out createdNew);
        }
        catch (AbandonedMutexException)
        {
            // предыдущий экземпляр завершился аварийно — считаем, что мы первые
            mutex = new Mutex(initiallyOwned: true, mutexName, out createdNew);
            createdNew = true;
        }

        using (mutex)
        {
            if (!createdNew)
            {
                // Второй экземпляр: если передан --show — просим работающий экземпляр показать панель, затем выходим.
                if (show)
                {
                    try
                    {
                        using var showEvent = EventWaitHandle.OpenExisting(showEventName);
                        showEvent.Set();
                    }
                    catch
                    {
                        // работающий экземпляр ещё не успел создать событие
                    }
                }
                return 0;
            }

            try
            {
                AppLog.Initialize();
                AppLog.Info($"--- Запуск {AppInfo.Name} {AppInfo.Version} (аргументы: {(args.Length > 0 ? string.Join(" ", args) : "нет")}) ---");

                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (_, e) => AppLog.Error($"Необработанное исключение UI: {e.Exception}");
                AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Error($"Необработанное исключение: {e.ExceptionObject}");
                TaskScheduler.UnobservedTaskException += (_, e) =>
                {
                    AppLog.Error($"Необработанное исключение задачи: {e.Exception}");
                    e.SetObserved();
                };

                using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, showEventName);
                using var context = new TrayApplicationContext(show, showEvent);
                Application.Run(context);
                return 0;
            }
            catch (Exception ex)
            {
                AppLog.Error($"Критическая ошибка: {ex}");
                return 1;
            }
            finally
            {
                AppLog.Info("--- Процесс завершён ---");
                try { mutex.ReleaseMutex(); } catch { }
            }
        }
    }

    private static bool HasArg(string[] args, string name) =>
        args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

    private static int CheckUpdatesCli()
    {
        try
        {
            using var service = new UpdateService();
            var result = service.CheckAsync().GetAwaiter().GetResult();
            switch (result.Kind)
            {
                case UpdateCheckKind.UpToDate:
                    WriteConsole($"{AppInfo.Name} {AppInfo.Version}: {Loc.T(L.UpdateUpToDate)}");
                    return 0;
                case UpdateCheckKind.Available:
                    WriteConsole(Loc.T(L.UpdateAvailable, result.Plan?.VersionText ?? result.Version ?? "?"));
                    return 0;
                default:
                    WriteConsole(Loc.T(L.UpdateErrorCheck));
                    return 1;
            }
        }
        catch (Exception ex)
        {
            WriteConsole(Loc.T(L.UpdateErrorCheck) + ": " + ex.Message);
            return 1;
        }
    }

    private static int VirtualCameraStatusCli()
    {
        AppLog.Initialize();
        using var host = VirtualCameraHost.Start();
        string text = host.State switch
        {
            VirtualCameraHostState.Available => Loc.T(L.VideoWaiting),
            VirtualCameraHostState.NeedsSetup => Loc.T(L.VideoUnavailableSetup),
            _ => Loc.T(L.VideoUnsupported),
        };
        WriteConsole($"{Loc.T(L.VideoTitle)}: {text} [{host.State}, 0x{host.HResult:X8}] {host.Detail}");
        return host.IsAvailable ? 0 : 1;
    }

    private static int AutostartStatusCli()
    {
        var manager = new AutostartManager();
        string? command = manager.GetCommand();
        bool enabled = !string.IsNullOrWhiteSpace(command);
        WriteConsole($"Autostart: {(enabled ? "enabled" : "disabled")}\nCommand: {(enabled ? command : "(none)")}");
        return 0;
    }

    private static int AutostartSetCli(string[] args)
    {
        if (!TryParseAutostartArgs(args, out bool enabled))
        {
            WriteConsole("Usage: MicBridge.exe --autostart on|off");
            return 1;
        }

        AppLog.Initialize();
        var manager = new AutostartManager();
        bool previous = manager.IsEnabled();
        if (!manager.Apply(enabled))
        {
            WriteConsole($"Autostart: failed to {(enabled ? "enable" : "disable")} (registry error)");
            return 1;
        }

        var store = new SettingsStore();
        var settings = store.Load();
        settings.StartWithWindows = enabled;
        if (!store.Save(settings))
        {
            // Откатываем реестр к предыдущему наличию значения.
            manager.Apply(previous);
            WriteConsole("Autostart: failed to save settings");
            return 1;
        }

        if (enabled)
        {
            string? command = manager.GetCommand();
            WriteConsole($"Autostart: enabled\nCommand: {command ?? string.Empty}");
        }
        else
        {
            WriteConsole("Autostart: disabled");
        }
        return 0;
    }

    private static bool TryParseAutostartArgs(string[] args, out bool enabled)
    {
        enabled = false;
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--autostart", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                    return false;
                return TryParseOnOff(args[i + 1], out enabled);
            }
            const string prefix = "--autostart=";
            if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return TryParseOnOff(arg.Substring(prefix.Length), out enabled);
        }
        return false;
    }

    private static bool TryParseOnOff(string value, out bool enabled)
    {
        enabled = false;
        string normalized = value.Trim();
        if (string.Equals(normalized, "on", StringComparison.OrdinalIgnoreCase))
        {
            enabled = true;
            return true;
        }
        if (string.Equals(normalized, "off", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private static string NormalizeInstanceSuffix(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        var sb = new StringBuilder();
        foreach (char c in value.Trim())
        {
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
                sb.Append(c);
        }
        return sb.Length > 24 ? sb.ToString(0, 24) : sb.ToString();
    }

    private static void WriteConsole(string text)
    {
        try
        {
            AttachConsole(-1);
            // UTF-8, чтобы локализованный текст (в т. ч. при перенаправлении вывода) не зависел от кодовой страницы консоли
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false); } catch { }
            Console.Out.WriteLine(text);
            Console.Out.Flush();
            FreeConsole();
        }
        catch
        {
            // консоль недоступна (запуск из проводника) — молча выходим
        }
    }
}
