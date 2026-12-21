using System.Globalization;
using System.Text.RegularExpressions;

namespace MicBridge.Setup.Core;

public static class Loc
{
    public static readonly IReadOnlyList<string> SupportedLanguages = new[] { "en", "ru" };

    private static readonly IReadOnlyDictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["app.title"] = "MicBridge Virtual Microphone Setup",
        ["app.subtitle"] = "Virtual audio driver setup · version {0}",

        ["status.heading"] = "Driver status",
        ["status.checking"] = "Checking driver status...",
        ["status.installed"] = "Installed — Speakers (Unitra Virtual Audio Cable) and Microphone Array (Unitra Virtual Audio Cable) are active",
        ["status.notInstalled"] = "Not installed",
        ["status.conflict"] = "Conflict: another driver already uses ROOT\\VirtualAudioDriver",
        ["status.installedRepair"] = "Installed, but audio endpoints are not active",
        ["status.yes"] = "yes",
        ["status.no"] = "no",
        ["status.endpoints"] = "Endpoints: Speakers (Unitra Virtual Audio Cable) — {0}, Microphone Array (Unitra Virtual Audio Cable) — {1}",
        ["status.device"] = "Driver device: {0}",
        ["status.deviceNotFound"] = "not found",
        ["status.devicePresent"] = "found ({0})",
        ["status.service"] = "Driver service: {0}",
        ["status.servicePresent"] = "present",
        ["status.serviceMissing"] = "not found",
        ["status.package"] = "Driver package: {0} v{1} · {2}",
        ["status.resourcesOk"] = "Embedded driver files: SHA-256 verified",
        ["status.resourcesBad"] = "Embedded driver files: verification FAILED",
        ["status.signatureOk"] = "Package signature: valid ({0})",
        ["status.signatureBad"] = "Package signature: not verified",
        ["status.signatureUnknown"] = "Package signature: check unavailable",
        ["status.deviceProblem"] = "Device problem code: {0}",
        ["status.repairHint"] = "Reinstall to repair the driver binding.",
        ["status.camera"] = "Virtual camera: {0}",
        ["camera.status.installed"] = "installed",
        ["camera.status.notRegistered"] = "not registered",
        ["camera.status.notFound"] = "not found",
        ["camera.status.invalid"] = "file is corrupted — reinstall",

        ["btn.install"] = "Install",
        ["btn.reinstall"] = "Reinstall",
        ["btn.uninstall"] = "Uninstall",
        ["btn.close"] = "Close",
        ["btn.working"] = "Working...",

        ["log.heading"] = "Action log",
        ["confirm.uninstall.title"] = "Remove MicBridge Virtual Microphone?",
        ["confirm.uninstall.text"] = "The Speakers (Unitra Virtual Audio Cable) and Microphone Array (Unitra Virtual Audio Cable) devices, the installed Unitra driver package and the MicBridge virtual camera will be removed. Continue?",

        ["msg.install.success"] = "Done. Restart MicBridge if it is already running.",
        ["msg.install.alreadyInstalled"] = "MicBridge Virtual Microphone is already installed. Restart MicBridge if it is already running.",
        ["msg.install.reboot"] = "Driver installed. Windows requires a restart to finish the installation.",
        ["msg.conflict"] = "Another driver already uses the device ID ROOT\\VirtualAudioDriver. MicBridge Setup did not change anything. Remove the conflicting driver manually and run setup again.",
        ["msg.resourceError"] = "Embedded installer resources are missing or corrupted. Nothing was changed.",
        ["msg.install.error"] = "Installation failed: {0}",
        ["msg.uninstall.success"] = "MicBridge Virtual Microphone has been removed.",
        ["msg.uninstall.notInstalled"] = "MicBridge Virtual Microphone is not installed.",
        ["msg.uninstall.reboot"] = "Driver removed. Windows requires a restart to finish the removal.",
        ["msg.uninstall.error"] = "Removal failed: {0}",
        ["msg.notAdmin"] = "Administrator privileges are required. Run MicBridge Setup as administrator.",
        ["msg.unexpected"] = "Unexpected error: {0}",
        ["msg.camera.warning"] = "Virtual camera warning: {0}",
        ["common.unknownError"] = "unknown error",

        ["step.verifyResources"] = "Verifying embedded driver files (SHA-256)...",
        ["step.status"] = "Checking installed driver...",
        ["step.extract"] = "Extracting driver package to a temporary folder...",
        ["step.signature"] = "Checking package signature...",
        ["step.copyInf"] = "Staging driver package (SetupCopyOEMInf)...",
        ["step.createDevice"] = "Creating root device ROOT\\VirtualAudioDriver...",
        ["step.bindDriver"] = "Binding driver to ROOT\\VirtualAudioDriver...",
        ["step.waitDevices"] = "Waiting for Speakers (Unitra Virtual Audio Cable) and Microphone Array (Unitra Virtual Audio Cable) endpoints (up to {0} s)...",
        ["step.waitRemoval"] = "Waiting for audio endpoints and device to disappear (up to {0} s)...",
        ["step.repairDevice"] = "Unhealthy device {0} detected; removing and recreating it...",
        ["step.defaultGuard"] = "Checking default playback device...",
        ["step.defaultKept"] = "Default playback device is {0}",
        ["step.defaultSwitched"] = "Default playback device switched: {0} → {1}",
        ["step.defaultNoCandidate"] = "Warning: default playback device is {0}, but no physical playback device was found to switch to.",
        ["step.cameraCopy"] = "Installing virtual camera media source...",
        ["step.cameraRegister"] = "Registering virtual camera COM server...",
        ["step.cameraInstalled"] = "Virtual camera installed: {0}",
        ["step.cameraUnregister"] = "Unregistering virtual camera COM server...",
        ["step.cameraRemove"] = "Removing virtual camera files...",
        ["step.cameraRemoved"] = "Virtual camera removed.",
        ["step.cameraWarning"] = "Virtual camera warning: {0}",
        ["step.removeDevice"] = "Removing device {0}...",
        ["step.deletePackage"] = "Removing driver package {0}...",
        ["step.done"] = "Operation finished (exit code {0}).",

        ["cli.status.header"] = "MicBridge Virtual Microphone Setup {0} (Unitra.Mic.Driver {1})",
        ["cli.status.installed"] = "Installed: {0}",
        ["cli.status.conflict"] = "HWID conflict: {0}",
        ["cli.status.device"] = "Device: {0}",
        ["cli.status.endpoints"] = "Endpoints: Speakers (Unitra Virtual Audio Cable)={0}, Microphone Array (Unitra Virtual Audio Cable)={1}",
        ["cli.status.service"] = "Service VirtualAudioDriver: {0}",
        ["cli.status.package"] = "Package: {0} {1}, signer: {2}",
        ["cli.status.resources"] = "Embedded resources: {0}",
        ["cli.status.signature"] = "Signature: {0}",
        ["cli.status.camera"] = "Virtual camera: {0} ({1})",
        ["cli.status.valid"] = "valid",
        ["cli.status.invalid"] = "invalid",
        ["cli.status.present"] = "present",
        ["cli.status.absent"] = "absent",
        ["cli.status.yes"] = "yes",
        ["cli.status.no"] = "no",
        ["cli.invalidArgs"] = "Invalid arguments: {0}",
        ["cli.help"] =
            "MicBridge.Setup 2.1.0 — MicBridge Virtual Microphone Setup\n" +
            "\n" +
            "Usage:\n" +
            "  MicBridge.Setup.exe                     Open the setup window (requires administrator, UAC).\n" +
            "  MicBridge.Setup.exe --install --silent  Install the embedded signed driver package.\n" +
            "  MicBridge.Setup.exe --uninstall --silent  Remove the Unitra driver device and package.\n" +
            "  MicBridge.Setup.exe --status [--json]   Print driver status to stdout.\n" +
            "  MicBridge.Setup.exe --help              Show this help.\n" +
            "  MicBridge.Setup.exe --version           Show the installer version.\n" +
            "\n" +
            "Exit codes for --install / --uninstall:\n" +
            "  0   success (installed / already installed / removed)\n" +
            "  10  success, Windows requires a restart\n" +
            "  20  HWID conflict (ROOT\\VirtualAudioDriver belongs to another driver); nothing changed\n" +
            "  21  embedded resources missing or corrupted; nothing changed\n" +
            "  22  installation or removal failed\n" +
            "  1   administrator privileges required or other error\n" +
            "\n" +
            "Exit codes for --status:\n" +
            "  0   installed\n" +
            "  20  HWID conflict\n" +
            "  21  embedded resources corrupted\n" +
            "  1   not installed or other error\n" +
            "\n" +
            "Log file: %LOCALAPPDATA%\\MicBridge\\logs\\micbridge-setup.log (fallback %TEMP%\\micbridge-setup.log)\n"
    };

    private static readonly IReadOnlyDictionary<string, string> Ru = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["app.title"] = "MicBridge Virtual Microphone Setup",
        ["app.subtitle"] = "Установка виртуального аудиодрайвера · версия {0}",

        ["status.heading"] = "Состояние драйвера",
        ["status.checking"] = "Проверка состояния драйвера...",
        ["status.installed"] = "Установлен — устройства Speakers (Unitra Virtual Audio Cable) и Microphone Array (Unitra Virtual Audio Cable) активны",
        ["status.notInstalled"] = "Не установлен",
        ["status.conflict"] = "Конфликт: другой драйвер уже использует ROOT\\VirtualAudioDriver",
        ["status.installedRepair"] = "Установлен, но аудиоустройства не активны",
        ["status.yes"] = "да",
        ["status.no"] = "нет",
        ["status.endpoints"] = "Устройства: Speakers (Unitra Virtual Audio Cable) — {0}, Microphone Array (Unitra Virtual Audio Cable) — {1}",
        ["status.device"] = "Устройство драйвера: {0}",
        ["status.deviceNotFound"] = "не найдено",
        ["status.devicePresent"] = "найдено ({0})",
        ["status.service"] = "Служба драйвера: {0}",
        ["status.servicePresent"] = "присутствует",
        ["status.serviceMissing"] = "не найдена",
        ["status.package"] = "Пакет драйвера: {0} v{1} · {2}",
        ["status.resourcesOk"] = "Встроенные файлы драйвера: SHA-256 подтверждены",
        ["status.resourcesBad"] = "Встроенные файлы драйвера: проверка НЕ ПРОЙДЕНА",
        ["status.signatureOk"] = "Подпись пакета: действительна ({0})",
        ["status.signatureBad"] = "Подпись пакета: не подтверждена",
        ["status.signatureUnknown"] = "Подпись пакета: проверка недоступна",
        ["status.deviceProblem"] = "Код проблемы устройства: {0}",
        ["status.repairHint"] = "Переустановите драйвер, чтобы восстановить привязку.",
        ["status.camera"] = "Виртуальная камера: {0}",
        ["camera.status.installed"] = "установлена",
        ["camera.status.notRegistered"] = "не зарегистрирована",
        ["camera.status.notFound"] = "не найдена",
        ["camera.status.invalid"] = "файл повреждён — переустановите",

        ["btn.install"] = "Установить",
        ["btn.reinstall"] = "Переустановить",
        ["btn.uninstall"] = "Удалить",
        ["btn.close"] = "Закрыть",
        ["btn.working"] = "Выполняется...",

        ["log.heading"] = "Журнал действий",
        ["confirm.uninstall.title"] = "Удалить MicBridge Virtual Microphone?",
        ["confirm.uninstall.text"] = "Будут удалены устройства Speakers (Unitra Virtual Audio Cable) и Microphone Array (Unitra Virtual Audio Cable), установленный пакет драйвера Unitra и виртуальная камера MicBridge. Продолжить?",

        ["msg.install.success"] = "Готово. Перезапустите MicBridge, если он уже запущен.",
        ["msg.install.alreadyInstalled"] = "Виртуальный микрофон MicBridge уже установлен. Перезапустите MicBridge, если он уже запущен.",
        ["msg.install.reboot"] = "Драйвер установлен. Для завершения установки требуется перезагрузка Windows.",
        ["msg.conflict"] = "Другое устройство уже использует идентификатор ROOT\\VirtualAudioDriver. Установщик ничего не изменил. Удалите конфликтующий драйвер вручную и запустите установку снова.",
        ["msg.resourceError"] = "Встроенные ресурсы установщика повреждены или отсутствуют. Ничего не изменено.",
        ["msg.install.error"] = "Ошибка установки: {0}",
        ["msg.uninstall.success"] = "Виртуальный микрофон MicBridge удалён.",
        ["msg.uninstall.notInstalled"] = "Виртуальный микрофон MicBridge не установлен.",
        ["msg.uninstall.reboot"] = "Драйвер удалён. Для завершения удаления требуется перезагрузка Windows.",
        ["msg.uninstall.error"] = "Ошибка удаления: {0}",
        ["msg.notAdmin"] = "Требуются права администратора. Запустите MicBridge Setup от имени администратора.",
        ["msg.unexpected"] = "Непредвиденная ошибка: {0}",
        ["msg.camera.warning"] = "Предупреждение виртуальной камеры: {0}",
        ["common.unknownError"] = "неизвестная ошибка",

        ["step.verifyResources"] = "Проверка встроенных файлов драйвера (SHA-256)...",
        ["step.status"] = "Проверка установленного драйвера...",
        ["step.extract"] = "Извлечение пакета драйвера во временный каталог...",
        ["step.signature"] = "Проверка подписи пакета...",
        ["step.copyInf"] = "Установка пакета драйвера в хранилище (SetupCopyOEMInf)...",
        ["step.createDevice"] = "Создание корневого устройства ROOT\\VirtualAudioDriver...",
        ["step.bindDriver"] = "Привязка драйвера к ROOT\\VirtualAudioDriver...",
        ["step.waitDevices"] = "Ожидание устройств Speakers (Unitra Virtual Audio Cable) и Microphone Array (Unitra Virtual Audio Cable) (до {0} с)...",
        ["step.waitRemoval"] = "Ожидание исчезновения аудиоустройств (до {0} с)...",
        ["step.repairDevice"] = "Обнаружено неисправное устройство {0}; удаление и пересоздание...",
        ["step.defaultGuard"] = "Проверка устройства воспроизведения по умолчанию...",
        ["step.defaultKept"] = "Устройство воспроизведения по умолчанию: {0}",
        ["step.defaultSwitched"] = "Устройство воспроизведения по умолчанию переключено: {0} → {1}",
        ["step.defaultNoCandidate"] = "Предупреждение: устройство воспроизведения по умолчанию — {0}, но физическое устройство для переключения не найдено.",
        ["step.cameraCopy"] = "Установка media source виртуальной камеры...",
        ["step.cameraRegister"] = "Регистрация COM-сервера виртуальной камеры...",
        ["step.cameraInstalled"] = "Виртуальная камера установлена: {0}",
        ["step.cameraUnregister"] = "Снятие регистрации COM-сервера виртуальной камеры...",
        ["step.cameraRemove"] = "Удаление файлов виртуальной камеры...",
        ["step.cameraRemoved"] = "Виртуальная камера удалена.",
        ["step.cameraWarning"] = "Предупреждение виртуальной камеры: {0}",
        ["step.removeDevice"] = "Удаление устройства {0}...",
        ["step.deletePackage"] = "Удаление пакета драйвера {0}...",
        ["step.done"] = "Операция завершена (код возврата {0}).",

        ["cli.status.header"] = "MicBridge Virtual Microphone Setup {0} (Unitra.Mic.Driver {1})",
        ["cli.status.installed"] = "Установлен: {0}",
        ["cli.status.conflict"] = "Конфликт HWID: {0}",
        ["cli.status.device"] = "Устройство: {0}",
        ["cli.status.endpoints"] = "Устройства: Speakers (Unitra Virtual Audio Cable)={0}, Microphone Array (Unitra Virtual Audio Cable)={1}",
        ["cli.status.service"] = "Служба VirtualAudioDriver: {0}",
        ["cli.status.package"] = "Пакет: {0} {1}, подпись: {2}",
        ["cli.status.resources"] = "Встроенные ресурсы: {0}",
        ["cli.status.signature"] = "Подпись: {0}",
        ["cli.status.camera"] = "Виртуальная камера: {0} ({1})",
        ["cli.status.valid"] = "действительна",
        ["cli.status.invalid"] = "недействительна",
        ["cli.status.present"] = "присутствует",
        ["cli.status.absent"] = "отсутствует",
        ["cli.status.yes"] = "да",
        ["cli.status.no"] = "нет",
        ["cli.invalidArgs"] = "Неверные аргументы: {0}",
        ["cli.help"] =
            "MicBridge.Setup 2.1.0 — установка MicBridge Virtual Microphone\n" +
            "\n" +
            "Использование:\n" +
            "  MicBridge.Setup.exe                     Открыть окно установщика (требуются права администратора, UAC).\n" +
            "  MicBridge.Setup.exe --install --silent  Установить встроенный подписанный пакет драйвера.\n" +
            "  MicBridge.Setup.exe --uninstall --silent  Удалить устройство и пакет драйвера Unitra.\n" +
            "  MicBridge.Setup.exe --status [--json]   Вывести состояние драйвера в stdout.\n" +
            "  MicBridge.Setup.exe --help              Показать справку.\n" +
            "  MicBridge.Setup.exe --version           Показать версию установщика.\n" +
            "\n" +
            "Коды возврата --install / --uninstall:\n" +
            "  0   успех (установлено / уже установлено / удалено)\n" +
            "  10  успех, требуется перезагрузка Windows\n" +
            "  20  конфликт HWID (ROOT\\VirtualAudioDriver занят другим драйвером); ничего не изменено\n" +
            "  21  встроенные ресурсы повреждены или отсутствуют; ничего не изменено\n" +
            "  22  ошибка установки или удаления\n" +
            "  1   нет прав администратора или прочая ошибка\n" +
            "\n" +
            "Коды возврата --status:\n" +
            "  0   установлен\n" +
            "  20  конфликт HWID\n" +
            "  21  встроенные ресурсы повреждены\n" +
            "  1   не установлен или прочая ошибка\n" +
            "\n" +
            "Журнал: %LOCALAPPDATA%\\MicBridge\\logs\\micbridge-setup.log (резерв: %TEMP%\\micbridge-setup.log)\n"
    };

    private static string _language = "en";

    public static string CurrentLanguage => _language;

    public static IReadOnlyDictionary<string, string> Strings(string language) =>
        string.Equals(language, "ru", StringComparison.OrdinalIgnoreCase) ? Ru : En;

    public static void Initialize()
    {
        string? overrideLang = Environment.GetEnvironmentVariable("MICBRIDGE_LANG");
        string culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _language = ResolveLanguage(culture, overrideLang);
    }

    public static string ResolveLanguage(string? cultureCode, string? overrideLang)
    {
        if (!string.IsNullOrWhiteSpace(overrideLang))
        {
            string normalizedOverride = overrideLang.Trim().ToLowerInvariant();
            if (SupportedLanguages.Contains(normalizedOverride))
                return normalizedOverride;
        }

        string code = (cultureCode ?? string.Empty).Trim().ToLowerInvariant();
        int dash = code.IndexOf('-');
        if (dash >= 0)
            code = code[..dash];

        return SupportedLanguages.Contains(code) ? code : "en";
    }

    public static string T(string key)
    {
        if (Strings(_language).TryGetValue(key, out var value))
            return value;
        if (En.TryGetValue(key, out var fallback))
            return fallback;
        return key;
    }

    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, T(key), args);

    public static IReadOnlyCollection<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{(\d+)\}")
            .Select(m => m.Groups[1].Value)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToArray();
}
