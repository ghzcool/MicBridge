# Свой виртуальный микрофон MicBridge (без зависимости от Steam)

## 1. Решение

- **Жизненный цикл устройства:** виртуальный микрофон устанавливается один раз и **постоянно присутствует** в системе как обычное устройство ввода. Когда телефон не подключён или микрофон выключен, в него идёт тишина. Динамически создавать/удалять устройство при подключении телефона нельзя: программы теряют выбранный микрофон, Windows может менять устройство ввода по умолчанию, а поведение выглядит как «микрофон включается и выключается».
- **Приоритет аудиобэкендов Windows-приложения:**
  1. **MicBridge Virtual Microphone** — пара `Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)` из встроенного подписанного драйвера (см. ниже); в интерфейсе отображается как «MicBridge Virtual Microphone».
  2. `Steam Streaming Microphone` — резерв, если драйвер MicBridge ещё не установлен, а Steam есть.
  3. `VB-Audio Virtual Cable` — резерв, если установлен.
- **Установка:** отдельный установщик `MicBridge.Setup.exe` из релизного архива. Требует одно подтверждение UAC (манифест `requireAdministrator`), ставит подписанный пакет драйвера в систему, проверяет появление аудиоустройств и сообщает результат. После установки MicBridge при следующем запуске (или перезапуске сервера) автоматически выбирает новый микрофон.
- **Steam больше не обязателен.** На компьютере без Steam после установки MicBridge Virtual Microphone приложение работает полностью; Steam/VB-Cable остаются только запасными вариантами.

## 2. Драйвер: что именно поставляется

Собственный kernel-mode драйвер требует подписи Microsoft (аттестация через Partner Center с EV-сертификатом), которой у проекта пока нет. Поэтому в v1.2.0 MicBridge поставляет **без изменений** готовый подписанный MIT-драйвер `Unitra.Mic.Driver v0.1.0`:

- исходники и релиз: https://github.com/unitra-ai/Unitra.Mic.Driver/releases/tag/v0.1.0 (лицензия MIT, уведомления в `third_party/unitra-mic-driver/v0.1.0/`);
- подпись: `VirtualAudioDriver.sys` и `virtualaudiodriver.cat` подписаны `CN=Microsoft Windows Hardware Compatibility Publisher` (проверено `signtool verify /kp`, сертификат действителен до 11.05.2027);
- устройство: root-enumerated `ROOT\VirtualAudioDriver`, служба `VirtualAudioDriver`; в системе после установки видны устройства `Speakers (Unitra Virtual Audio Cable)` (воспроизведение) и `Microphone Array (Unitra Virtual Audio Cable)` (запись) — это аудиопетля: звук, записанный в `Speakers (Unitra Virtual Audio Cable)`, читается из `Microphone Array (Unitra Virtual Audio Cable)` (имена `Unitra Speaker`/`Unitra Microphone` из INF в MMDevice не используются, но матчеры принимают их как легаси-алиасы);
- файлы и SHA-256 зафиксированы в `third_party/unitra-mic-driver/v0.1.0/SOURCE.md`; установщик встраивает их в себя и перед установкой сверяет SHA-256.

Ограничения этого пути (честно):

- ядро драйвера — сторонний код (UnitraMic, форк Microsoft Sysvad под MIT/MS-PL), а не код MicBridge; в списке устройств Windows отображаются `Microphone Array (Unitra Virtual Audio Cable)` и `Speakers (Unitra Virtual Audio Cable)`, а в панели MicBridge микрофон показывается как «MicBridge Virtual Microphone»;
- `ROOT\VirtualAudioDriver` совпадает с hardware ID другого открытого драйвера `VirtualDrivers/Virtual-Audio-Driver` (требует test signing); если такой драйвер уже установлен на ПК, установщик MicBridge обнаруживает конфликт и не ломает существующее устройство;
- обновления драйвера зависят от обновлений upstream; при переходе upstream на новый hardware ID (в v0.2.0 — `ROOT\UnitraVirtualAudioCable`) потребуется обновить установщик и проверки.

## 3. Установщик `MicBridge.Setup.exe`

### 3.1. Проект, сборка и артефакты

- Исходники: `installer/MicBridge.Setup/` — .NET 8 WinForms (`net8.0-windows`), `AssemblyName = MicBridge.Setup`, версия **1.2.0** (`FileVersion 1.2.0.0`), self-contained single-file win-x64. Манифест `app.manifest`: `requireAdministrator`, `PerMonitorV2`, `supportedOS` Windows 10/11.
- Тесты: `installer/MicBridge.Setup.Tests/` (xUnit 2.9.2, `Microsoft.NET.Test.Sdk 17.11.1`), 80 тестов.
- Сборка: `scripts\build-installer.ps1` (ищет .NET 8 SDK в порядке `DOTNET8_DOTNET` → `dotnet` в `PATH` с SDK 8 → `C:\Program Files\dotnet\dotnet.exe` → `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe`; параметры `-Configuration Release`, `-SkipTests`, `-SkipPublish`). Скрипт запускает тесты, публикует self-contained single-file в `artifacts\installer\publish\` с `-p:DebugType=none`, проверяет версию/манифест опубликованного exe и копирует только `MicBridge.Setup.exe` в `dist\windows\MicBridge.Setup.exe`, не трогая `dist\windows\MicBridge.exe`. Результат сборки: `dist\windows\MicBridge.Setup.exe` — **66 214 588 байт**, SHA-256 `E6A30708F7C582B98FACA0D8753064677D109B01FD2C30FDEAA7FA127C139EEE`; сведения — в `artifacts\installer\build_info.txt`, выводы — `artifacts\installer\build_output.txt`, `artifacts\installer\unit_tests_output.txt`.
- Встроенные ресурсы (`EmbeddedResource` из `third_party\unitra-mic-driver\v0.1.0\`, сами файлы не изменяются): `VirtualAudioDriver.inf` (SHA-256 `3D1143C381E716CCBEEF801F31845799805754F4A5F87C5FD7DA63DF6677DA95`), `VirtualAudioDriver.sys` (`CBA33FBE9AD01EF607A6B02883889A0F74E02EA7B03D9C6655B59680A4756B17`), `virtualaudiodriver.cat` (`19B6A11F9FC9AC2B9295FEABFFD39748AA988F9666E6E954990D400AD9B46ECB`), а также `LICENSE` и `THIRD_PARTY_NOTICES.md` (логические имена `MicBridge.Setup.Resources.*`).
- Проверка целостности: SHA-256 встроенных файлов сверяется с закреплёнными константами до и после извлечения во временный каталог; при любом несовпадении/отсутствии ресурса — код 21, в систему ничего не записывается. Дополнительно выполняется `WinVerifyTrust` (`wintrust.dll`) для `virtualaudiodriver.cat` и `VirtualAudioDriver.sys`; результат пишется в журнал и показывается в статусе/UI, но жёстким условием установки является SHA-256 pin (он гарантирует точные подписанные Microsoft файлы; Windows дополнительно проверяет подпись при установке драйвера).

### 3.2. Интерфейс (WinForms)

- Тёмная тема в стиле MicBridge (`#15171C` фон, `#1D2027` карточки, акцент `#4C8DFF`, успех `#34D399`, предупреждение `#F5B942`, ошибка `#F87171`), окно `MicBridge Virtual Microphone Setup`.
- Языки: `en`/`ru` по языку системы (`CultureInfo.CurrentUICulture.TwoLetterISOLanguageName`), любой другой — `en`; диагностическое переопределение `MICBRIDGE_LANG=en|ru`. Строки — встроенные словари `Core/Localization.cs`.
- Состояние драйвера: установлен ли (активны оба endpoint-а `Speakers (Unitra Virtual Audio Cable)` и `Microphone Array (Unitra Virtual Audio Cable)`; прежние имена `Unitra Speaker`/`Unitra Microphone` также распознаются), конфликт HWID, найденное устройство `ROOT\VirtualAudioDriver` (instance ID), служба `VirtualAudioDriver`, пакет `Unitra.Mic.Driver` v0.1.0 и подписант `Microsoft Windows Hardware Compatibility Publisher`, результат проверки SHA-256 встроенных файлов, результат `WinVerifyTrust`, код проблемы устройства/подсказка о переустановке.
- Кнопки: «Установить» / «Переустановить» (при установленном драйвере), «Удалить» (только при наличии Unitra-устройства/пакета; с диалогом подтверждения), «Закрыть». Во время операции кнопки блокируются, статус и сообщение о результате обновляются по завершении; область журнала показывает шаги и итог. Операции выполняются в фоне (`Task.Run`), UI-поток не блокируется. «Переустановить» выполняет повторную привязку/установку поверх существующего Unitra-устройства (без предварительного удаления); если endpoints уже активны — сообщает, что драйвер уже установлен.

### 3.3. Командная строка

- Без аргументов — GUI. `--help`/`-h`/`/?`, `--version` — справка/версия в stdout, код 0.
- `--install --silent` (допускается и `--install` без `--silent`; GUI не открывается, подтверждений нет) — установить встроенный пакет; если уже установлен — успех без переустановки.
- `--uninstall --silent` (допускается `--uninstall`) — удалить устройство и пакет Unitra; если не установлен — успех без изменений.
- `--status [--json]` — вывести состояние в stdout: текст (локализованный) или JSON с фиксированными ключами `app`, `version`, `installed`, `conflict`, `devicePresent`, `deviceIsUnitra`, `deviceInstanceId`, `deviceStarted`, `deviceProblem`, `servicePresent`, `endpoints{unitraSpeaker,unitraMicrophone}`, `unitraOemInfs`, `repairNeeded`, `resourcesValid`, `signatureValid`, `package{name,version,signer,hashes{sys,inf,cat}}`. Проверка только читает состояние (SetupAPI/реестр/MMDeviceEnumerator/SHA-256/`WinVerifyTrust`), не меняет драйверы и устройства; манифест `requireAdministrator` всё равно вызывает UAC при запуске exe.
- Неверные/несовместимые аргументы (неизвестный флаг, два режима сразу, `--json` не со `--status`, только `--silent`) — справка и код 1.

Коды возврата:

| Код | `--install` | `--uninstall` | `--status` |
|---:|---|---|---|
| `0` | установлено сейчас или уже было установлено | удалено сейчас или удалять было нечего | установлен, ресурсы валидны, конфликта нет |
| `10` | установка принята, Windows требует перезагрузку (endpoints ещё не активны) | удаление принято/требуется перезагрузка (остались endpoints/пакет/устройство либо `pnputil` сообщил о перезагрузке) | не возвращается |
| `20` | конфликт HWID: есть устройство `ROOT\VirtualAudioDriver`, не являющееся UnitraMic; ничего не изменено | то же; ничего не изменено | конфликт HWID |
| `21` | встроенные ресурсы отсутствуют/повреждены (в т. ч. SHA-256 после извлечения) | не возвращается (удалению ресурсы не нужны) | встроенные ресурсы отсутствуют/повреждены |
| `22` | ошибка установки: `SetupCopyOEMInf`/`pnputil`, создание устройства, привязка драйвера, endpoints не появились за 20 с без запроса перезагрузки | ошибка удаления: устройство/пакет/служба остались, перезагрузка не запрошена | не возвращается |
| `1` | не запущено от администратора, неверные аргументы, непредвиденная ошибка | то же | не установлен (нет конфликта и ресурсы валидны) или ошибка |

### 3.4. Обнаружение состояния и конфликта HWID

- Устройство `ROOT\VirtualAudioDriver`: перечисление присутствующих устройств через `SetupApi` (`SetupDiGetClassDevs`, `SetupDiEnumDeviceInfo`, `SPDRP_HARDWAREID`); для каждого читаются `SPDRP_SERVICE`, `SPDRP_DRIVER` → ключ класса (`ProviderName`, `DriverDesc`, `InfPath` в `HKLM\SYSTEM\CurrentControlSet\Control\Class\...`), `SPDRP_MFG/DEVICEDESC/FRIENDLYNAME` и INF из `%SystemRoot%\INF`, а также статус через `CM_Locate_DevNode`/`CM_Get_DevNode_Status`.
- Признак Unitra для устройства: активная пара endpoints в MMDeviceEnumerator (NAudio 2.2.1, только `Active`): render с маркером `Unitra Virtual Audio Cable` (фактическое имя `Speakers (Unitra Virtual Audio Cable)`) и capture с маркером `Unitra Virtual Audio Cable` (`Microphone Array (Unitra Virtual Audio Cable)`); для совместимости принимаются и прежние имена `Unitra Speaker`/`Unitra Microphone`. Либо имя/производитель/INF устройства содержат Unitra-признаки (`Unitra Virtual Audio Cable` + `ROOT\VirtualAudioDriver` в INF либо оба прежних endpoint-имени, `ProviderName`/`DriverDesc` с `Unitra`).
- Служба: `HKLM\SYSTEM\CurrentControlSet\Services\VirtualAudioDriver` (наличие, `DisplayName`/`Description` с `Unitra` либо SHA-256 бинарника из `ImagePath`, равный закреплённому хэшу `sys`). OEM-пакеты: `%SystemRoot%\INF\oem*.inf`, содержимое которых содержит `ROOT\VirtualAudioDriver` и `Unitra Virtual Audio Cable` (либо оба прежних endpoint-имени `Unitra Speaker` + `Unitra Microphone`); фактический INF Unitra содержит все эти строки.
- Правила: активная пара endpoints → `installed=true` (сильнее прочих признаков); иначе при наличии устройства с HWID и отсутствии Unitra-признаков у самого устройства → `conflict=true` (код 20; наличие Unitra OEM INF в хранилище не снимает конфликт с чужим устройством); Unitra-устройство без endpoints → `repairNeeded=true`, установка/удаление разрешены. Чужие драйверы и их OEM INF не удаляются и не изменяются.

### 3.5. Ход установки

1. Проверка прав администратора (`WindowsPrincipal.IsInRole(Administrator)`); без прав — код 1.
2. Проверка встроенных ресурсов по SHA-256; ошибка — код 21.
3. Сбор состояния (устройство/служба/OEM INF/endpoints, `WinVerifyTrust` каталога). Валидные ресурсы + конфликт → 20 до любых изменений; уже установлен и не «Переустановить» → 0 без изменений.
4. Извлечение всех встроенных файлов в `%TEMP%\MicBridge.Setup\<guid>\`, повторная сверка SHA-256 записанных `inf/sys/cat` (ошибка → удаление временного каталога, код 21), диагностическая проверка подписи `cat`/`sys` через `WinVerifyTrust`.
5. `SetupCopyOEMInfW(..., SPOST_PATH, ...)` ставит пакет в DriverStore/`%SystemRoot%\INF\oemNN.inf`; при ошибке — резерв `pnputil /add-driver <inf>`; если пакет так и не поставлен — код 22.
6. Если подходящего устройства нет: `SetupDiCreateDeviceInfoList` для класса MEDIA `{4d36e96c-e325-11ce-bfc1-08002be10318}`, `SetupDiCreateDeviceInfoW("VirtualAudioDriver", "Unitra Virtual Audio Cable", DICD_GENERATE_ID)` — при `DICD_GENERATE_ID` передаётся `RootDeviceId = "VirtualAudioDriver"` **без** префикса `ROOT\` (иначе Windows возвращает `SPAPI_E_INVALID_DEVINST_NAME 0xE0000205`), затем `SetupDiSetDeviceRegistryPropertyW(SPDRP_HARDWAREID, "ROOT\VirtualAudioDriver\0\0")`, `SetupDiCallClassInstaller(DIF_REGISTERDEVICE)` (создаётся instance `ROOT\VIRTUALAUDIODRIVER\0000`). Ошибка — код 22.
7. Привязка: `UpdateDriverForPlugAndPlayDevicesW(NULL, "ROOT\VirtualAudioDriver", <извлечённый inf>, INSTALLFLAG_FORCE | INSTALLFLAG_NONINTERACTIVE, &reboot)`; при неудаче — резерв `pnputil /add-driver <inf> /install`, затем `DIF_INSTALLDEVICE` через `SetupDiOpenDeviceInfo`/`SetupDiCallClassInstaller`. Если существующее Unitra-устройство уже было (переустановка/починка) — тот же вызов поверх существующего устройства.
8. Ожидание до 20 с (опрос каждые 0,5 с) активных endpoints `Speakers (Unitra Virtual Audio Cable)` (render) и `Microphone Array (Unitra Virtual Audio Cable)` (capture) через MMDeviceEnumerator. Оба активны → код 0 (для «Переустановить» при ранее установленном — сообщение «уже установлен», код 0). Не активны: при `reboot` от Windows → код 10; иначе код 22 с текстом Win32-ошибки и состоянием устройства (instance, started, problem code, service).
9. Временный каталог удаляется в любом случае. Сообщение об успехе: «Готово. Перезапустите MicBridge, если он уже запущен» (`Done. Restart MicBridge if it is already running.`).

### 3.6. Ход удаления

1. Проверка прав администратора; встроенные ресурсы не требуются. Сбор состояния: конфликт HWID → код 20 без изменений; если нет endpoints, Unitra-устройства, Unitra-пакета/службы → код 0 («не установлен», изменений нет).
2. Удаление устройств `ROOT\VirtualAudioDriver`: выбираются Unitra-устройства (при активной паре endpoints и отсутствии метки — присутствующие устройства с этим HWID); `SetupDiOpenDeviceInfo` + `SetupDiSetClassInstallParams(SP_REMOVEDEVICE_PARAMS: DIF_REMOVE, DI_REMOVEDEVICE_GLOBAL)` + `SetupDiCallClassInstaller(DIF_REMOVE)`; при ошибке — `pnputil /remove-device <instanceId>`.
3. Удаление только Unitra-пакетов: `SetupUninstallOEMInfW(oemNN.inf, SUOI_FORCEDELETE)` для каждого найденного Unitra `oem*.inf`; при ошибке — `pnputil /delete-driver <oemNN.inf> /uninstall /force`. Чужие OEM INF не перечисляются как Unitra и не удаляются.
4. Повторная проверка: если endpoints, устройство, Unitra OEM INF и служба отсутствуют → код 0 (при признаке перезагрузки от `pnputil` → 10); если остатки есть и был запрос перезагрузки → 10; если остатки есть без перезагрузки → код 22 со списком причин/ошибок.

### 3.7. Журнал и диагностика

- `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log`; если каталог недоступен — `%TEMP%\micbridge-setup.log`; диагностическое переопределение `MICBRIDGE_SETUP_LOG=<путь>`. Формат: `yyyy-MM-dd HH:mm:ss.fff [INFO|WARN|ERROR] сообщение` (UTF-8 без BOM; переводы строк в сообщении заменяются на ` | `). Ротация не выполняется.
- Пишутся аргументы запуска, шаги, результаты проверки SHA-256/`WinVerifyTrust`, команды и вывод `pnputil` с кодами возврата, коды и тексты Win32-ошибок, состояние устройств/endpoints, итоговый `OutcomeKind` и код возврата. Секреты не логируются. UI показывает эти же шаги и итог в области журнала и путь к файлу журнала при открытии.

### 3.8. Проверено и не проверено

- **Проверено автоматически** (`scripts\build-installer.ps1`, 80/80 тестов, 0 падений): наличие и SHA-256 встроенных файлов, побайтовое совпадение с `third_party\unitra-mic-driver\v0.1.0\`, обнаружение подмены/отсутствия/пустого ресурса, извлечение/проверка/очистка временного каталога, `WinVerifyTrust` для `virtualaudiodriver.cat`/`VirtualAudioDriver.sys`/встроенного каталога, разбор CLI и недопустимые комбинации, выбор языка `en`/`ru`/fallback, одинаковый набор ключей и плейсхолдеров en/ru, сообщения и коды возврата для всех `OutcomeKind`, чистые правила классификации `installed/conflict/repairNeeded`, распознавание Unitra INF (`Unitra Virtual Audio Cable` + `ROOT\VirtualAudioDriver` и прежний вариант) и фактических имён endpoints `Speakers (Unitra Virtual Audio Cable)`/`Microphone Array (Unitra Virtual Audio Cable)` с легаси-именами, форматирование текста/JSON статуса, smoke-вызов `SetupEngine.GetStatus` (чтение состояния без изменений). Сборка `MicBridge.Setup.exe` проверена: версия 1.2.0.0, в манифесте опубликованного exe присутствуют `requireAdministrator`, `PerMonitorV2`, `supportedOS`; скрипт копирует только `MicBridge.Setup.exe` и не изменяет `dist\windows\MicBridge.exe`.
- **Подтверждено оркестратором на живой системе** (`UAC`, Windows 11 22000, установка из `dist\windows\MicBridge.Setup.exe`):
  - после исправления `RootDeviceId` драйвер установлен: устройство `ROOT\VIRTUALAUDIODRIVER\0000` запущено, служба `VirtualAudioDriver` работает; фактические FriendlyName — `Speakers (Unitra Virtual Audio Cable)` (render) и `Microphone Array (Unitra Virtual Audio Cable)` (capture); тон 440 Гц, поданный в `Speakers (Unitra Virtual Audio Cable)`, читается из `Microphone Array (Unitra Virtual Audio Cable)` с пиком 0.50003;
  - `--status --json` → код **0**, `installed:true`, `endpoints{unitraSpeaker:true, unitraMicrophone:true}`, `deviceInstanceId:"ROOT\\VIRTUALAUDIODRIVER\\0000"`, `deviceStarted:true`, `resourcesValid:true`, `signatureValid:true`, `unitraOemInfs:["C:\\Windows\\INF\\oem199.inf"]`;
  - повторный `--install --silent` при установленном драйвере → код **0** («уже установлен», без переустановки);
  - `--uninstall --silent` → код **0**: устройство и `oem199.inf` удалены, endpoints исчезли; `--status --json` после удаления → код **1**, `installed:false`, `devicePresent:false`, `unitraOemInfs:[]`, `endpoints` оба `false` (по таблице кодов статус «не установлен» возвращает 1). Запись службы `VirtualAudioDriver` может оставаться в реестре до перезагрузки — это не считается ошибкой удаления и не мешает повторной установке;
  - `--install --silent` после удаления → код **0** (endpoints появились за ~1 с); заключительный `--status --json` → код **0**, `installed:true`, `oem199.inf` на месте, устройство запущено;
  - первая версия установщика с `DeviceName = "ROOT\VirtualAudioDriver"` при `DICD_GENERATE_ID` падала с `SPAPI_E_INVALID_DEVINST_NAME 0xE0000205` — исправлено на `RootDeviceId = "VirtualAudioDriver"`; матчинг `Unitra Speaker`/`Unitra Microphone` не находил реальные endpoints — исправлен на маркер `Unitra Virtual Audio Cable` в render/capture с сохранением легаси-имён.
- **Не проверялось**: сценарий перезагрузки (код 10), реальный конфликт с чужим драйвером `ROOT\VirtualAudioDriver` (проверен unit-тестами классификатора), визуальный интерактивный запуск окна и клики (UI проверен сборкой; CLI-режимы и установка проверены с UAC), установка на ПК без Steam (на этом ПК Steam-драйвер присутствует, но приложение выбрало UnitraMic и не использовало Steam — подтверждено журналом E2E).

## 4. Изменения Windows-приложения (v1.2.0)

- Версия приложения — **1.2.0**, 271 unit-тест (242 прежних + 29 тестов `VirtualMicPairSelectorTests`); Android-приложение остаётся 1.1.0; протокол не менялся, обновлять телефон не требуется.
- `VirtualMicBackend` / `VirtualMicPairSelector`: приоритет пар:
  1. встроенный UnitraMic — render содержит `Unitra Virtual Audio Cable`, capture содержит `Unitra Virtual Audio Cable` (фактические `Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)`); отображаемое имя `MicBridge Virtual Microphone`; также принимаются легаси-имена `Unitra Speaker`/`Unitra Microphone` и алиасы `MicBridge Virtual Speaker`/`MicBridge Virtual Microphone` (обе точки обязательны);
  2. Steam Streaming Microphone; 3. VB-Audio Virtual Cable.
  Снятие Mute/громкость `0 дБ` выполняется для выбранной пары; ошибки громкости не фатальны.
- Панель: в блоке виртуального микрофона показывается `MicBridge Virtual Microphone` и строка `Microphone Array (Unitra Virtual Audio Cable)`, когда используется встроенный драйвер (см. `artifacts/windows/panel_own_mic.png`, `panel_own_mic_connected.png`, `loc_en.png`).
- Если не найдена ни одна пара, ошибка подсказывает установить виртуальный микрофон (`MicBridge.Setup.exe` из архива) или Steam/VB-Cable; тексты локализованы на 13 языков (87 ключей).
- Реальный E2E через UnitraMic (`artifacts/windows/e2e_unitra_result.json`, 15/15): приложение выбрало встроенный `MicBridge Virtual Microphone` (fallback Steam не использовался); запись с `Microphone Array (Unitra Virtual Audio Cable)` во время `AUDIO`: тон 440 Гц — RMS 0,3535, пик 0,5000 (0,5000305), частота 439,7 Гц, амплитуда Гёрцеля 440 Гц = 0,5000; после `STATE 0`/обрыва — тишина (RMS 0,000010); после переподключения тон 660 Гц — RMS 0,3535/пик 0,5000. Громкость/Mute пары после теста: `Mute=False`, `MasterVolumeLevel=0,00 дБ`, `Scalar=1,000`.
- Регрессия v1.2.0: `pcAudio` E2E 25/25 (ACK `version=1.2.0`, `virtualMic=MicBridge Virtual Microphone`), ошибка захвата 6/6, панель 7/7, UI 15/15, локализация 13/13.

## 5. Долгосрочная цель: собственный драйвер MicBridge

- Подготовить собственный WDF/PortCls (или ACX) драйвер `MicBridge Virtual Audio Device` с именами MicBridge и IOCTL-каналом подачи звука.
- Для загрузки на обычных ПК с Secure Boot нужна **аттестационная подпись Microsoft**: EV-сертификат кода + регистрация в Microsoft Partner Center (Hardware Developer) + отправка CAB; до этого собственный драйвер тестируется только в тестовом режиме (Secure Boot выключен, `testsigning on`) на тестовом ПК/ВМ.
- Когда подпись будет получена, заменить встроенный UnitraMic на собственный подписанный пакет, сохранив интерфейс установщика и приоритет устройств. Этот пункт — в `docs/roadmap.md`.
