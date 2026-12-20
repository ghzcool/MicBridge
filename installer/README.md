# MicBridge.Setup — установщик встроенного виртуального микрофона

Проект `installer/MicBridge.Setup/` собирает `MicBridge.Setup.exe` (WinForms, .NET 8, `win-x64`, self-contained single-file, версия 2.0.0) — установщик/удалятор/статус подписанного драйвера `Unitra.Mic.Driver v0.1.0` (файлы из `third_party/unitra-mic-driver/v0.1.0/`, не изменяются) и user-mode media source виртуальной камеры `MicBridge.VCam.Source.dll` (встраивается из `dist\vcam`, SHA-256 pin). С версии 1.3.0 установщик также защищает устройство воспроизведения по умолчанию от назначения виртуального микрофонного render-устройства (`Speakers (Unitra Virtual Audio Cable)`).

## Состав

- `MicBridge.Setup/Program.cs` — точка входа GUI/CLI (`--install --silent`, `--uninstall --silent`, `--status [--json]`, `--help`, `--version`), вывод в stdout через `AttachConsole`.
- `MicBridge.Setup/Core/` — встроенные ресурсы и SHA-256 pin (`ResourceManifest.cs`, `SetupConstants.cs`), локализация en/ru (`Localization.cs`), CLI (`CliParser.cs`), модели/коды возврата (`SetupModels.cs`), классификация статуса и конфликта HWID (`StatusClassifier.cs`), форматирование текста/JSON (`StatusFormatter.cs`), журнал (`SetupLog.cs`), извлечение пакета (`PackageStager.cs`), `WinVerifyTrust` (`SignatureVerifier.cs`), инвентаризация устройств/службы/OEM INF (`DeviceInventory.cs`), активные endpoints через NAudio (`AudioEndpoints.cs`), guard default playback (`DefaultPlaybackGuard.cs` — чистые правила, `DefaultAudioDevices.cs` — NAudio/`IPolicyConfig.SetDefaultEndpoint`), виртуальная камера (`VirtualCamera.cs` — пути/аргументы `regsvr32`, классификатор, реестр/CLSID, копирование/регистрация/удаление), собственно установка/удаление (`SetupEngine.cs`, `Native/SetupApiNative.cs`, `Native/ProcessRunner.cs`).
- `MicBridge.Setup/UI/` — тёмная тема, карточка статуса, кнопки, журнал, асинхронные операции (`SetupForm.cs`, `Controls.cs`, `Theme.cs`).
- `MicBridge.Setup/app.manifest` — `requireAdministrator`, `PerMonitorV2`, `supportedOS` Windows 10/11.
- `MicBridge.Setup.Tests/` — xUnit-тесты чистых функций и smoke-проверки.

## Сборка

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

Скрипт до сборки проверяет `dist\vcam\MicBridge.VCam.Source.dll` и её SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89` (при отсутствии/несовпадении — ошибка «сначала `scripts\build-vcam.ps1`»), копирует DLL в `installer\MicBridge.Setup\Resources\`, запускает `dotnet test installer\MicBridge.Setup.Tests\MicBridge.Setup.Tests.csproj -c Release`, публикует в `artifacts\installer\publish\`, проверяет версию 2.0.0.0 и манифест (`requireAdministrator`, `PerMonitorV2`, `supportedOS`) и копирует только `MicBridge.Setup.exe` в `dist\windows\MicBridge.Setup.exe` (существующий `dist\windows\MicBridge.exe` не затрагивается). Параметры: `-SkipTests`, `-SkipPublish`, `-Configuration Release`.

## Режимы

| Команда | Назначение | Коды возврата |
|---|---|---|
| без аргументов | окно установщика | — |
| `--install --silent` | установить пакет (без переустановки, если уже установлен) | 0, 10, 20, 21, 22, 1 |
| `--uninstall --silent` | удалить Unitra-устройство и пакет | 0, 10, 20, 22, 1 |
| `--status [--json]` | вывести статус в stdout без изменения драйверов | 0 (установлен), 20 (конфликт), 21 (ресурсы), 1 (не установлен/ошибка) |

Манифест `requireAdministrator` вызывает UAC при любом запуске exe, включая `--status`/`--help`.

Журнал: `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log` (резерв `%TEMP%\micbridge-setup.log`, переопределение `MICBRIDGE_SETUP_LOG`). Язык UI: `en`/`ru` по системе (переопределение `MICBRIDGE_LANG`).

## Защита default playback

- До установки запоминается текущее физическое устройство воспроизведения (`Role.Multimedia`).
- После установки, при повторном `--install --silent`/«Переустановить» и в сценарии `AlreadyInstalled`, если default render — виртуальный микрофонный рендер (`Unitra Virtual Audio Cable`, `Unitra Speaker`, `MicBridge Virtual Speaker`, `Steam Streaming Microphone`, `CABLE Input`), default переключается для ролей eConsole/eMultimedia/eCommunications через `IPolicyConfig.SetDefaultEndpoint`: сначала на сохранённый физический `previousDefault`, иначе на лучшего физического кандидата (исключаются Unitra, Steam Streaming, CABLE, VB-Audio, VoiceMeeter, Virtual, Oculus, NVIDIA Virtual Audio). Нет кандидата или ошибка COM — предупреждение в журнале, установка не падает. Default capture не меняется.

## Виртуальная камера (v2.0.0)

- DLL `MicBridge.VCam.Source.dll` (SHA-256 pin) копируется в `%ProgramFiles%\MicBridge\VirtualCamera\` и регистрируется COM: `regsvr32.exe /s "<dll>"`, проверка ключа `HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` (default = путь DLL, `ThreadingModel=Both`); fallback — прямая запись ключа. Проверка/установка выполняется также при `AlreadyInstalled`/повторном `--install`; ошибка камеры не фатальна для аудио (код 0 + `Warning` в CLI/UI/логе и поля камеры в статусе/JSON).
- Удаление: `regsvr32.exe /s /u "<dll>"` (fallback — удаление только своего CLSID), удаление DLL и пустых каталогов; занятый файл — предупреждение, не ломающее удаление аудио. Чужие файлы/ключи не затрагиваются.
- `--status --json` дополнен `virtualCameraDllPresent`, `virtualCameraDllPath`, `virtualCameraDllValid`, `virtualCameraComRegistered`, `virtualCameraClsid`, `virtualCameraStatus`, `virtualCameraWarning`; в UI и тексте статуса — строка виртуальной камеры. Подробности — `docs/webcam.md`, раздел 2.4.

## Документация и проверка

Подробное описание алгоритма, кодов возврата, конфликта HWID, guard default playback, виртуальной камеры и фактических результатов проверок — в `docs/virtual-microphone.md`, раздел 3 и `docs/webcam.md`, раздел 2.4. Реальная установка/удаление/переустановка с UAC проверены на Windows 11 22000 x64 (`artifacts/vcam/install_cycle.log`, `docs/webcam.md` §6); также проверены 152 unit-теста, манифест и версия опубликованного exe.
