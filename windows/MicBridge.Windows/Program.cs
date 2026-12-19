using System.Runtime.InteropServices;
using MicBridge.Core;
using MicBridge.Core.Localization;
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

        Mutex mutex;
        bool createdNew;
        try
        {
            mutex = new Mutex(initiallyOwned: true, MutexName, out createdNew);
        }
        catch (AbandonedMutexException)
        {
            // предыдущий экземпляр завершился аварийно — считаем, что мы первые
            mutex = new Mutex(initiallyOwned: true, MutexName, out createdNew);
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
                        using var showEvent = EventWaitHandle.OpenExisting(ShowEventName);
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

                using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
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
