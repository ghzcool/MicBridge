# Windows-приложение MicBridge

Версия приложения — **1.2.0** (протокол v1, расширение `pcAudio` для обратной передачи звука с ПК на телефон; приоритет встроенного виртуального микрофона UnitraMic — фактическая пара `Unitra Virtual Audio Cable`).

## 1. Расположение и артефакты

- Решение: `windows/MicBridge.sln` (проекты `MicBridge.Windows`, `MicBridge.Tests`).
- Исходники приложения: `windows/MicBridge.Windows/` (`MicBridge.Windows.csproj`, `AssemblyName = MicBridge`, `Version 1.2.0`).
- Готовая сборка: `dist/windows/MicBridge.exe` — self-contained single-file win-x64, **66 283 092 байта** (63,2 МБ), SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8`; других файлов рядом не требуется.
- Скрипт сборки: `scripts/build-windows.ps1` (unit-тесты + публикация).
- Unit-тесты: `windows/MicBridge.Tests/` (xUnit: протокол, HELLO/features, QR, выбор IP, настройки, журнал, PCM-конвертер, локализация, типы/кадры `pcAudio`, выбор пары виртуального микрофона `VirtualMicPairSelectorTests`).
- Артефакты проверок: `artifacts/windows/` (скриншоты панели и всех 13 локалей, E2E-логи/результаты/WAV для микрофона и `pcAudio`, harness-проекты и вспомогательные скрипты; см. раздел 13).

### Структура проекта `windows/MicBridge.Windows/`

| Путь | Назначение |
|---|---|
| `Program.cs` | точка входа: аргументы, `Mutex` одного экземпляра, именованное событие показа панели, запуск `ApplicationContext`, диагностические env-переменные |
| `Core/AppInfo.cs` | имя, версия (`1.2.0`), границы порта |
| `Core/Protocol/FrameCodec.cs` | заголовок/кадр протокола v1: кодирование, проверка magic/version/type (1–11)/length, точное асинхронное чтение кадра |
| `Core/Protocol/ProtocolMessages.cs` | разбор `HELLO` (`HelloParser`, включая `features`), `ProtocolFeatures` (согласование `pcAudio`), сборка JSON `HELLO_ACK`/`ERROR`/`SPEAKER_STATUS`, `SpeakerCommand.TryParse` |
| `Core/QrPayload.cs` | формирование и разбор строки `micbridge://connect?ip=...&port=...&v=1` |
| `Core/Localization/L.cs`, `Loc.cs` | локализация: константы ключей `L.*`, выбор языка (`MICBRIDGE_LANG` → системная культура → `en`), `T`/`TFor` с форматированием и fallback |
| `Core/Localization/Strings.En.cs` … `Strings.Id.cs` | 13 встроенных словарей (`FrozenDictionary`), по одному файлу на язык (`En`, `Ru`, `Es`, `Pt`, `De`, `Fr`, `It`, `Tr`, `Zh`, `Ja`, `Ko`, `Hi`, `Id`), по 87 ключей |
| `Core/NetworkAddresses.cs` | перечисление IPv4-адресов, фильтрация виртуальных адаптеров, выбор лучшего/сохранённого адреса |
| `Core/AppSettings.cs` | `AppSettings`, `SettingsStore` (`%APPDATA%\MicBridge\settings.json`; диагностическое переопределение каталога — `MICBRIDGE_SETTINGS_DIR`) |
| `Core/AppLog.cs` | журнал `%LOCALAPPDATA%\MicBridge\logs\micbridge.log` с ротацией (1 МБ, один файл `.old`) |
| `Core/Audio/PcmConverter.cs` | PCM16LE моно → float stereo, пик сигнала, генерация тестового тона |
| `Core/Audio/VirtualMicPairSelector.cs` | чистый (без NAudio/железа) выбор пары виртуального микрофона по спискам активных устройств: приоритет MicBridge Virtual Microphone (UnitraMic: render/capture `Unitra Virtual Audio Cable`) → Steam Streaming Microphone → VB-Audio Virtual Cable; дополнительные алиасы `Unitra Speaker`/`Unitra Microphone` и `MicBridge Virtual Speaker`/`MicBridge Virtual Microphone`, границы слов токенов |
| `Core/Audio/VirtualMicBackend.cs` | поиск пары через `VirtualMicPairSelector`, снятие Mute и 0 дБ, `BufferedWaveProvider` + `WasapiOut`, журналирование выбранного бэкенда (UnitraMic) или резерва |
| `Core/Audio/PcAudioCapture.cs` | захват системного звука: выбор render-endpoint, `WasapiLoopbackCapture`, преобразование любого формата в PCM16LE моно 48 кГц, кадр 960 сэмплов, запас 70 мс |
| `Core/Server/MicServer.cs` | TCP-сервер: `HELLO`/`features`, один активный клиент, кадры 1–11, `PING`, таймауты, `pcAudio` (SPEAKER/PC_AUDIO/SPEAKER_STATUS), журналирование STATE |
| `UI/Theme.cs`, `UI/PopupPanel.cs` | тёмная тема и всплывающая панель (кастомная отрисовка, GDI+), строка «Звук на телефон» |
| `UI/ToggleSwitch.cs`, `UI/PillButton.cs`, `UI/IpSelector.cs` | переключатель (в т. ч. неактивный режим `AllowToggle`), кнопка, выпадающий список IP |
| `UI/QrCodeRenderer.cs`, `UI/TrayIconFactory.cs` | QR через `PngByteQRCode`; программная отрисовка иконки трея |
| `UI/TrayApplicationContext.cs` | связка UI/сервер/бэкенд/настройки, операции запуска-остановки-перезапуска, `PcAudioState`, watchdog бэкенда, выход |

## 2. Технологический стек

- .NET 8, `net8.0-windows`, WinForms (`UseWindowsForms=true`, `UseWPF=false`), C# 12, `Nullable=enable`, DPI-awareness `PerMonitorV2` (`app.manifest` + `Application.SetHighDpiMode`).
- NuGet: `NAudio 2.2.1` (`WasapiOut`, `WasapiLoopbackCapture`, `BufferedWaveProvider`, `WdlResamplingSampleProvider`, `MMDeviceEnumerator`), `QRCoder 1.6.0` (PNG через `PngByteQRCode`), `System.Text.Json` (в составе runtime).
- Тесты: `Microsoft.NET.Test.Sdk 17.11.1`, `xunit 2.9.2`, `xunit.runner.visualstudio 2.8.2`.
- Трей: `NotifyIcon`; иконка рисуется программно (скруглённый синий квадрат с микрофоном и цветной точкой состояния), `Bitmap.GetHicon()` → `Icon.Clone()` → `DestroyIcon`. Иконка пересоздаётся при смене состояния.
- Один экземпляр: именованный `Mutex` `Local\MicBridge.Windows.SingleInstance`; второй запуск завершается сразу (код 0). Если второй запуск с `--show`, он сигналит именованному событию `Local\MicBridge.Windows.ShowPanel`, и работающий экземпляр показывает панель. Диагностическое переопределение имён — `MICBRIDGE_INSTANCE_SUFFIX` (позволяет параллельно запустить тестовый экземпляр).

## 3. Точка входа и режимы запуска

- Обычный запуск: без главного окна, иконка в трее, сервер стартует автоматически (если аудиобэкенд виртуального микрофона доступен).
- `--show` (или `--show-panel`): после старта цикла сообщений открыть панель; для уже работающего экземпляра — показать его панель.
- `--version`: вывести `MicBridge 1.2.0` и завершиться (вывод подключается к консоли родителя через `AttachConsole`).
- `--help`: краткая справка на выбранном языке интерфейса, код возврата 0 (вывод в UTF-8, `Console.OutputEncoding`).
- Диагностические переменные окружения:
  - `MICBRIDGE_LANG=<код>` — переопределение языка интерфейса (см. раздел 5);
  - `MICBRIDGE_PC_AUDIO_DEVICE=<подстрока FriendlyName>` — выбор render-устройства для захвата `pcAudio` вместо устройства воспроизведения по умолчанию (см. раздел 7); пример для тестов без вывода на физические устройства: `Steam Streaming Microphone` (render-endpoint `Speakers (Steam Streaming Microphone)`) или `Steam Streaming Speakers`;
  - `MICBRIDGE_SIMULATE_NO_MIC=1` — `VirtualMicBackend.Open()` сразу выбрасывает ошибку «виртуальный микрофон не найден» без обращения к устройствам (проверка W11);
  - `MICBRIDGE_SETTINGS_DIR=<каталог>` — каталог `settings.json` вместо `%APPDATA%\MicBridge` (изолированные тестовые запуски);
  - `MICBRIDGE_INSTANCE_SUFFIX=<суффикс>` — суффикс имён `Mutex`/события показа панели (параллельный тестовый экземпляр).

## 4. Всплывающее меню (панель)

- Открывается по клику левой или правой кнопкой по иконке в трее; повторный клик скрывает (учитывается деактивация от того же клика). Клик вне панели, `Esc` (в т. ч. при фокусе в поле порта), сворачивание/деактивация скрывают панель. Alt+F4 панель не закрывает — только скрывает.
- Панель без рамки (`FormBorderStyle.None`), `TopMost`, `ShowInTaskbar=false`, скруглённая область (`Region`), позиционируется в правом нижнем углу рабочей области экрана, где находится курсор (отступ 10 логических px). При изменении высоты (ошибка порта/бэкенда/`pcAudio`) нижний правый угол удерживается в рабочей области.
- Вывод на передний план: `Show` + `Activate` + `SetForegroundWindow` с `AttachThreadInput` к потоку текущего foreground-окна. При открытии фокус не ставится в поле порта (нет выделения текста).
- Логические размеры: ширина 400 px, базовая высота **811 логических px** (на целевом ПК 175 % → окно 700×1420 физических px); при ошибке порта высота растёт на одну строку (700×1448), при ошибке запуска сервера/бэкенда — по числу строк перенесённого текста подсказки (для нового `mic.notFound`: ru/de — 700×1504, hi — 700×1476), при трёхстрочной ошибке `pcAudio` — до 700×1476. Шрифты `Segoe UI` в пунктах масштабируются автоматически. Тёмная палитра: фон `#15171C`, карточки `#1D2027`, акцент `#4C8DFF`, успех `#34D399`, ожидание `#F5B942`, ошибка `#F87171`, выключено `#7C8598`.
- Состав сверху вниз:
  1. **Шапка**: градиентный логотип-микрофон, `MicBridge`, версия `v1.2.0`, цветная точка и подзаголовок статуса: «Ожидание подключения телефона» (жёлтая), «Подключён: <устройство>» (зелёная), «Ошибка запуска сервера» (красная), «Сервер выключен»/«Сервер остановлен» (серая).
  2. **Карточка «Сервер / Телефон / Звук на телефон / Виртуальный микрофон»**:
     - «Сервер»: переключатель вкл/выкл и строка состояния: «Запущен на 0.0.0.0:<порт>» / «Выключен» / «Остановлен» / текст ошибки запуска (красным, с переносом).
     - «Телефон»: имя устройства (или «Не подключён»), удалённый IP справа; строка микрофона с точкой: «Ожидание телефона» / «Микрофон выключен» / «Микрофон включён» (зелёная); индикатор уровня входящего сигнала (пик со сглаживанием, зелёный → жёлтый при > 0,8 → красный при > 0,95).
     - **«Звук на телефон»** (англ. `Phone speaker`): переключатель и статус с цветной точкой: «Подключите телефон» (серый, тумблер неактивен и приглушён), «Недоступно для этого телефона» (клиент подключён, но не согласовал `pcAudio`; тумблер неактивен), «Выключен» (серый, тумблер активен), «Передаётся на телефон» (зелёный, тумблер включён), ошибка захвата — красный текст сообщения (переносится по словам, высота строки растёт), тумблер выключен и активен для повторной попытки.
       - Клик по тумблеру (только при подключённом клиенте с согласованным `pcAudio`) отправляет запрос серверу: запускает/останавливает захват и рассылает телефону `SPEAKER_STATUS`; тумблер синхронизируется с подтверждённым состоянием сервера.
       - Запрос `SPEAKER` от телефона синхронизирует тумблер и статус. При отключении клиента тумблер сбрасывается, захват останавливается.
     - «Виртуальный микрофон»: при успехе — `MicBridge Virtual Microphone` (встроенный драйвер UnitraMic; под ним в карточке реальное полное имя capture-устройства), `Steam Streaming Microphone` или `VB-Audio Virtual Cable` и полное имя capture-устройства; при ошибке — красный текст причины с подсказкой (переносится по словам, высота панели растёт).
  3. **Карточка «Подключение»**: выпадающий список IP (кастомный `IpSelector`, всплывающее окно `WS_EX_NOACTIVATE` не забирает фокус), поле порта (только цифры, 1024–65535), строка `IP:порт` (жирный 13 pt) и кнопка «Копировать» (после копирования на 1,6 с показывает «Скопировано»).
     - Выбор IP применяется сразу; порт применяется по `Enter`, при потере фокуса, при скрытии панели и перед копированием/выходом. Неверный порт: красная рамка поля и сообщение «Порт должен быть числом от 1024 до 65535» (высота карточки увеличивается), сервер и QR не меняются.
     - Изменение IP или порта сохраняет настройки в `settings.json`, обновляет строку `IP:порт`, QR и перезапускает сервер (остановка → освобождение бэкенда → открытие бэкенда → запуск на новом порту).
  4. **QR-код**: белая скруглённая подложка 228 px, изображение 200 px (`PngByteQRCode`, ECC M, тёмные модули `#0B0D12`, масштаб `NearestNeighbor`), подпись «Наведите камеру в приложении MicBridge». Пока сервер не в состоянии `Listening`, QR затемняется полупрозрачным слоем с плашкой «Сервер выключен» / «Сервер остановлен» / «Сервер не запущен».
  5. **Кнопка «Выход»** на всю ширину карточки (при наведении — красный текст): корректно останавливает сервер, освобождает бэкенд и захват `pcAudio`, скрывает и удаляет иконку, завершает процесс.
- Иконка в трее: цвет точки — серый (выключен), жёлтый (ожидание), зелёный (подключён), красный (ошибка). Tooltip: «MicBridge — сервер выключен» / «MicBridge — ожидание клиента» / «MicBridge — подключён: <имя>» / «MicBridge — ошибка» (обрезается до 63 символов).
- Обновления из фоновых потоков доставляются только через `Control.BeginInvoke` на UI-поток; UI-поток не блокируется на вводе-выводе и запуске захвата.

## 5. Локализация интерфейса

- Поддерживаемые языки (13 кодов): `en` (English — базовый и fallback), `ru`, `es`, `pt` (Português, Brasil), `de`, `fr`, `it`, `tr`, `zh` (简体中文), `ja`, `ko`, `hi`, `id`. Список кодов — `Loc.SupportedLanguages`; соответствие языков и правила — в `docs/localization.md`. Ручного переключателя языка в интерфейсе нет.
- Словари встроены в приложение: `Core/Localization/L.cs` (ключи `L.*`), `Loc.cs` (механизм), `Core/Localization/Strings.<Код>.cs` (`En`, `Ru`, `Es`, `Pt`, `De`, `Fr`, `It`, `Tr`, `Zh`, `Ja`, `Ko`, `Hi`, `Id`). Каждый язык — `FrozenDictionary<string, string>` с одинаковым набором из **87 ключей** (включая `pcAudio.*`, `a11y.pcAudioToggle`, `hello.badFeatures`, `server.unsupportedFeature`, `server.badSpeaker`). Внешних файлов локализации и satellite-сборок нет.
- Выбор языка (`Loc.ResolveLanguage`, вызывается один раз при старте в `Program.Main` через `Loc.Initialize()`, результат — `Loc.CurrentLanguage`):
  1. переменная окружения `MICBRIDGE_LANG`: если непустое значение после `Trim` (регистр не важен) входит в список поддерживаемых кодов (например, `DE`, ` zh `) — берётся оно; пустое/пробельное или неизвестное значение (в том числе региональный код `de-DE`) игнорируется;
  2. иначе `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` (`de-AT` → `de`, `pt-BR`/`pt-PT` → `pt`, `zh-CN`/`zh-TW` → `zh`, `ja-JP` → `ja`, …); если код поддерживается — используется он;
  3. иначе `en` (например, `uk-UA`, `ar-SA`, инвариантная культура).
  Язык фиксируется на процесс; сменить его можно перезапуском приложения (или переменной `MICBRIDGE_LANG`).
- Что локализуется: все пользовательские строки панели (включая строку «Звук на телефон» и её статусы/ошибки), подсказки трея, `AccessibleName` элементов управления, сообщения `HELLO_ACK.message`/`ERROR.message` сервера (`busy`, `unsupported_audio`, `virtual_mic_unavailable`, `unsupported_feature`, `bad_hello`, `protocol_error`, `timeout`, занятый порт, внутренние ошибки), сообщения разбора QR-строки и справка `--help`.
- Не переводятся: `MicBridge`, `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge Virtual Microphone`, `Steam`, `Steam Streaming Microphone`, `VB-Audio Virtual Cable`, `CABLE Input`, `CABLE Output`, JSON-ключи и коды `error`, `IP:PORT`, номера портов, `micbridge://connect?...`, `v1.2.0`. Журнал и консольная диагностика остаются на русском.
- Вёрстка: ширина 400 логических px; длинные ошибки переносятся по словам и увеличивают высоту карточки/панели; подзаголовок шапки и статусы при переполнении обрезаются с многоточием. Тексты для de/fr/es/pt/id подобраны компактно; проверено скриншотами всех 13 языков (панель с выбранным `MicBridge Virtual Microphone` и `Microphone Array (Unitra Virtual Audio Cable)`) и состояниями ошибок `mic.notFound` на de и hi (700×1504 и 700×1476, без обрезаний).
- Добавление нового языка: создать `Strings.<Код>.cs` с полным набором ключей `L.*`, зарегистрировать словарь в `Loc.Dictionaries` и код в `Loc.SupportedLanguages`, добавить язык в `docs/localization.md` и тесты, прогнать `dotnet test` (проверяются одинаковый набор ключей, непустые значения, совпадение плейсхолдеров `{0}`/`{1}`, форматирование) и снять скриншот с `MICBRIDGE_LANG=<код>`.

## 6. Сервер

- `TcpListener` на `IPAddress.Any`, порт из настроек, только IPv4. Принятым сокетам выставляется `NoDelay = true`.
- Каждое входящее подключение обрабатывается отдельной задачей; порядок проверки `HELLO`: чтение первого кадра (таймаут 3 с) → magic/version/type (1–11)/length → JSON (`app`/`version`/`device` — строки, аудиополя — целые) и `features` → аудиополя равны 48000/1/16/960 → слот (busy) → готовность бэкенда.
- `features` в `HELLO`: необязательный массив строк. Отсутствие поля равносильно пустому списку; если поле присутствует, но не является массивом строк (строка, число, объект, `null`, массив с нестроковым элементом) → `ERROR bad_hello` (сообщение `hello.badFeatures`). Неизвестные возможности игнорируются. Сервер поддерживает `pcAudio` (`ProtocolFeatures.Negotiate` — пересечение без дублей; сравнение имён регистрозависимое).
- `HELLO_ACK ok:true` (`server`, `version = 1.2.0`, `name`, `virtualMic`, аудиополя) отправляется с `Seq = 0`:
  - если клиент прислал поле `features` — в ACK включается `features` с согласованными возможностями (например, `["pcAudio"]`; для `["futureFeature"]` — пустой массив `[]`);
  - если клиент не присылал `features` (старый клиент) — поля `features` в ACK нет.
- Отказы рукопожатия: `HELLO_ACK ok:false, error:"unsupported_audio"`; `busy`; `virtual_mic_unavailable`; `ERROR bad_hello`; `ERROR protocol_error` (первый кадр не `HELLO`, неверный заголовок). Кадр с неверным magic/версией/неизвестным типом (вне 1–11)/`Length > 16384` → `ERROR {"error":"protocol_error",...}` и закрытие.
- `HELLO_ACK.message`/`ERROR.message` формируются на языке интерфейса Windows-приложения; коды `error` не переводятся.
- Нумерация `Seq` сервера: `HELLO_ACK` — 0; далее единый счётчик для `PING`, `PC_AUDIO`, `SPEAKER_STATUS`, `ERROR`, `BYE`. Номер берётся под тем же `SemaphoreSlim` записи, что и отправка кадра, поэтому порядок `Seq` в сокете строго возрастает (0, 1, 2, …) независимо от того, какой поток шлёт кадр.
- `PING` каждые 2 с (первый через 2 с после `HELLO_ACK`); отправка `PC_AUDIO` не отменяет `PING`. `PONG` от клиента принимается с пустым payload (любой `Seq`) и продлевает активность. Таймаут неактивности 6 с: если за 6 с не пришло ни одного корректного кадра (`AUDIO`, `STATE`, `PONG`, `SPEAKER`) — `ERROR {"error":"timeout"}` и закрытие.
- `AUDIO` (type 3): payload ровно 1920 байт; при выключенном микрофоне отбрасывается, при включённом передаётся в бэкенд и обновляет уровень (события уровня — не чаще 20 раз в секунду). `STATE` (type 4): payload ровно 1 байт `0x00`/`0x01`. `STATE 0` всегда очищает буфер; `STATE 1` очищает буфер только при переходе из выключенного состояния (повторный `STATE 1` буфер не сбрасывает). Неверный payload `AUDIO`/`STATE`/`SPEAKER` → `ERROR protocol_error` и закрытие.
- **Журналирование микрофона** (INFO в `AppLog`): при каждом фактическом изменении состояния — «Микрофон телефона включён (клиент «<имя>»)» на `STATE 1` и «Микрофон телефона выключен (клиент «<имя>»)» на `STATE 0`; повторные `STATE` без изменения состояния не логируются. При отключении клиента/остановке сервера, если микрофон был активен, пишется «Микрофон телефона выключен (клиент «<имя>», сессия завершена)». Это позволяет отличать переключения микрофона от подключений/отключений по журналу.
- **`SPEAKER` (type 9, Android → Windows)**: payload ровно 1 байт `0x00`/`0x01` (`SpeakerCommand.TryParse`). Принимается только при согласованном `pcAudio`; иначе `ERROR {"error":"unsupported_feature", "message":"<локализованный текст>"}` и закрытие. При неверном payload — `ERROR protocol_error` (`server.badSpeaker`) и закрытие. Валидный запрос применяется идемпотентно: повторный запрос того же состояния снова присылает `SPEAKER_STATUS`; запросы от клиента и переключения из панели сериализованы `SemaphoreSlim` на сессии.
- **`SPEAKER_STATUS` (type 11, Windows → Android)**: JSON UTF-8 ≤ 1024 байт: `{"enabled":true}`, `{"enabled":false}`, `{"enabled":false,"error":"pc_audio_unavailable","message":"<локализованный текст>"}`. Длинное сообщение при необходимости укорачивается по символам, чтобы уложиться в 1024 байта (JSON остаётся валидным). Отправляется после каждого запроса `SPEAKER`, после переключения тумблера в панели и при самопроизвольной остановке захвата. `PC_AUDIO`/`SPEAKER_STATUS` отправляются только при согласованном `pcAudio`.
- **Порядок при включении `pcAudio`**: открыть захват (если ошибка — только `SPEAKER_STATUS` с `enabled:false`, `error:"pc_audio_unavailable"`, `message`; без `PC_AUDIO`) → `SPEAKER_STATUS {"enabled":true}` → запуск насоса `PC_AUDIO` (первый кадр сразу после STATUS, далее каждые 20 мс). **При выключении**: отменить и дождаться насоса (прекратить `PC_AUDIO`) → остановить и освободить захват → `SPEAKER_STATUS {"enabled":false}`. После `enabled:false` кадры `PC_AUDIO` не отправляются. При обрыве соединения/остановке сервера захват останавливается, состояние сбрасывается, `SPEAKER_STATUS` не требуется.
- `BYE` (type 8) закрывает сессию без ответа. Кадры `PING`/`HELLO`/`HELLO_ACK`/`ERROR`/`PC_AUDIO`/`SPEAKER_STATUS` от клиента — `ERROR protocol_error` (неожиданный тип). `PONG` с непустым payload — `ERROR protocol_error`.
- Слот освобождается сразу после закрытия сокета (в т. ч. при обрыве и остановке сервера). При завершении сессии: буфер виртуального микрофона очищается, захват `pcAudio` останавливается, UI получает события «клиент отключён», «микрофон выключен», уровень 0, `PcAudioChanged(Negotiated=false, Running=false, Error=null)`.
- Запись кадров — под `SemaphoreSlim` с переиспользуемым буфером 12 + 16384 байт; чтение — точное (`ReadExactlyAsync`) с отдельным на кадр таймаутом 6 с. Отдельного `BYE` при остановке сервера клиенту не отправляется (сервер закрывает сокет).
- Остановка сервера (`StopAsync`): отмена `CancellationTokenSource`, остановка слушателя, закрытие активного сокета, дожидание насоса `PC_AUDIO` и освобождение захвата, ожидание обработчиков (не более 3 с), затем событие `Stopped`. Запуск/остановка/перезапуск сервера сериализованы `SemaphoreSlim` в `TrayApplicationContext`.
- Ошибка привязки порта (`AddressAlreadyInUse`) приходит как `Error` с локализованным текстом (`server.bindInUse` / `server.bindFailed`).
- События сервера: `PhaseChanged(Stopped|Listening|Error, error)`, `ClientChanged(ClientInfo?)`, `MicActiveChanged(bool)`, `LevelChanged(float)`, `PcAudioChanged(PcAudioState(Negotiated, Running, Error))`; метод `RequestPcAudioAsync(bool)` — переключение из панели.

## 7. Звук на телефон (`pcAudio`): захват системного звука и отправка

- Реализация: `Core/Audio/PcAudioCapture.cs` + насос в `ClientSession` (`Core/Server/MicServer.cs`).
- **Источник**: по умолчанию — устройство воспроизведения по умолчанию multimedia-роли (`MMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)`). Диагностическое переопределение `MICBRIDGE_PC_AUDIO_DEVICE=<подстрока>`: выбирается первый активный render-endpoint (`DeviceState.Active`, `DataFlow.Render`), `FriendlyName` которого содержит подстроку без учёта регистра. Если устройство не найдено/недоступно/не запускается — `PcAudioUnavailableException`, сервер отправляет `SPEAKER_STATUS` с `enabled:false, error:"pc_audio_unavailable"` и локализованным сообщением `pcAudio.unavailableMessage`, панель показывает ошибку; приложение продолжает работать.
- **Захват**: NAudio `WasapiLoopbackCapture` на выбранном render-endpoint (WASAPI loopback, shared mode). Поток устройства (в тестах — `48000 Гц / 2 канала / 32 бит IEEE float`) попадает в `BufferedWaveProvider` с форматом устройства: `BufferDuration = 250 мс`, `ReadFully = true`, `DiscardOnBufferOverflow = true`.
- **Преобразование в PCM16LE моно 48 кГц** (pull-цепочка `ISampleProvider`):
  1. `CaptureToFloatProvider` — декодирует сырые байты capture-формата в IEEE float: `IEEE float` 32/64 бит, PCM 8/16/24/32 бит, а также `WaveFormatExtensible` (по `SubFormat`: KSDATAFORMAT_SUBTYPE_IEEE_FLOAT / PCM);
  2. `MonoDownmixSampleProvider` — downmix в моно усреднением всех каналов (при 1 канале — прозрачно); для stereo с одинаковыми L/R амплитуда сохраняется;
  3. `WdlResamplingSampleProvider` в 48 кГц (если частота устройства отличается; при 48 кГц шаг пропускается);
  4. в `TryReadFrame` — клиппинг `[-1, 1]`, округление `round(v * 32768)`, ограничение `short.MinValue..short.MaxValue`, запись little-endian (`BinaryPrimitives.WriteInt16LittleEndian`).
- **Буфер и непрерывность**: чтение из захвата идёт только после накопления запаса **70 мс** (`BufferedBytes >= 70 мс`), пока запас не набран — отдаются нулевые кадры; в процессе звука запас удерживается, при опустошении ниже 5 мс чтение приостанавливается до нового накопления. Это сглаживает неравномерность доставки пакетов loopback (без «дырок»/щелчков внутри тона). При тишине в системе loopback-пакеты не приходят — `TryReadFrame` отдаёт нулевые сэмплы, поэтому поток `PC_AUDIO` непрерывен.
- **Насос отправки**: отдельная задача на сессию; кадр — ровно 960 сэмплов (1920 байт) каждые 20 мс по абсолютному расписанию `Stopwatch` (первый кадр сразу после `SPEAKER_STATUS enabled:true`), с `timeBeginPeriod(1)` на время активности (освобождается при остановке). При отставании более 100 мс долг не накапливается. Отправка идёт через общий write-lock сессии (`SendNextAsync`: Seq + запись под одним lock) и не блокирует приём кадров (PING/PONG/STATE/AUDIO обрабатываются независимо).
- **Ошибки/остановка захвата во время активности**: если `WasapiLoopbackCapture` остановился (`RecordingStopped` с исключением/без запроса) или чтение/отправка завершились ошибкой — насос завершается, захват освобождается, режим выключается, телефону отправляется `SPEAKER_STATUS {"enabled":false,"error":"pc_audio_unavailable","message":...}`, панель показывает ошибку (тумблер выключен). Если сокет уже закрыт — отправка игнорируется, сессия завершается штатно.
- **Освобождение**: при выключении, отключении клиента, остановке сервера и выходе приложения насос отменяется и дожидается (до 1 с), `PcAudioCapture.Dispose()` вызывает `StopRecording`, ждёт `RecordingStopped` (до 2 с), освобождает `WasapiLoopbackCapture`, `MMDevice`, `MMDeviceEnumerator` и буфер. Повторный запуск создаёт новый экземпляр захвата.
- **Громкость устройства**: WASAPI loopback захватывает сигнал с учётом линейного усиления render-endpoint (`10^(MasterVolumeLevel_dB / 20)`). На `Speakers (Steam Streaming Microphone)` громкость 0 дБ (усиление 1,0) — измеренная амплитуда тона 0,5 равна 0,5000; на `Speakers (Steam Streaming Speakers)` при громкости −5,41 дБ (scalar 0,700) захватывается 0,2682 (= 0,5 × 0,5365). Громкость/устройство по умолчанию приложение не меняет.

## 8. Аудиобэкенд виртуального микрофона

### 8.1. Поиск пары устройств

NAudio `MMDeviceEnumerator`, только `DeviceState.Active`: рендер- и capture-устройства перечисляются в `AudioEndpointInfo(id, FriendlyName)` и передаются в чистую функцию `VirtualMicPairSelector.Select(renders, captures)`. Приоритет:
1. **MicBridge Virtual Microphone** (встроенный подписанный драйвер UnitraMic): фактические FriendlyName в MMDevice — render `Speakers (Unitra Virtual Audio Cable)`, capture `Microphone Array (Unitra Virtual Audio Cable)`. В обоих списках ищется token `Unitra Virtual Audio Cable` (списки render/capture разные, поэтому один токен корректен); сравнение без учёта регистра по границам слова (token не должен примыкать к букве/цифре — `Unitra Virtual Audio Cables` или `NotUnitra Virtual Audio Cable` не подходят). Если фактической пары нет, проверяются дополнительные алиасы: прежние имена UnitraMic (`Unitra Speaker` → `Unitra Microphone`) и алиасы переименования (`MicBridge Virtual Speaker` → `MicBridge Virtual Microphone`); в каждом варианте нужны обе точки. При нескольких подходящих устройствах предпочтение отдаётся имени, начинающемуся с `Speakers (` / `Microphone (`. Отображаемое имя — `MicBridge Virtual Microphone`, `CaptureDeviceName` — фактическое имя capture-устройства (`Microphone Array (Unitra Virtual Audio Cable)`). В журнал пишется `Выбран встроенный виртуальный микрофон MicBridge (драйвер UnitraMic: Unitra Virtual Audio Cable)`, затем `Аудиобэкенд запущен: MicBridge Virtual Microphone | вывод: «Speakers (Unitra Virtual Audio Cable)» | захват: «Microphone Array (Unitra Virtual Audio Cable)»`.
2. **Steam Streaming Microphone** (резерв для ПК без драйвера UnitraMic/алиасов): render содержит `Steam Streaming Microphone` (предпочтение `Speakers (`), capture содержит `Steam Streaming Microphone` (предпочтение `Microphone (`). Отображаемое имя — `Steam Streaming Microphone`; в журнал — `Встроенный виртуальный микрофон MicBridge (UnitraMic) не найден — используется резерв Steam Streaming Microphone`.
3. **VB-Audio Virtual Cable** (резерв): render содержит `CABLE Input`, capture содержит `CABLE Output`. Отображаемое имя — `VB-Audio Virtual Cable`; в журнал — `Встроенный микрофон MicBridge и Steam Streaming Microphone не найдены — используется резерв VB-Audio Virtual Cable`.
4. Если полной пары нет (в т. ч. найдена только одна точка пары, смешаны точки разных алиасов или только похожие имена) — `VirtualMicUnavailableException` с локализованным текстом `mic.notFound`: «Виртуальный микрофон не найден. Сначала установите MicBridge Virtual Microphone (MicBridge.Setup.exe из архива MicBridge); Steam Streaming Microphone или VB-Audio Virtual Cable можно использовать как резерв. Затем перезапустите MicBridge.» (аналогично на всех 13 языках; `mic.openFailed` предлагает проверить устройства MicBridge Virtual Microphone либо резервные Steam Streaming Microphone / VB-Audio Virtual Cable). Сервер не стартует, панель показывает ошибку с подсказкой, приложение продолжает работать. Диагностический хук `MICBRIDGE_SIMULATE_NO_MIC=1` по-прежнему имитирует отсутствие пары.
5. Логика выбора покрыта `VirtualMicPairSelectorTests` (29 тестов: фактические имена `Speakers (Unitra Virtual Audio Cable)` / `Microphone Array (Unitra Virtual Audio Cable)`, приоритет UnitraMic над Steam и VB-Cable, приоритет фактической пары над алиасами, старые имена и алиасы переименования, Steam/VB-Cable fallback, неполные и смешанные пары, отсутствие ложных срабатываний на похожих именах, регистр, пустые/null-списки).

### 8.2. Подготовка пары

- Для capture и render любой выбранной пары (MicBridge Virtual Microphone/UnitraMic, Steam Streaming Microphone, VB-Audio Virtual Cable): `AudioEndpointVolume.Mute = false`, затем `MasterVolumeLevel = 0f` (дБ). Если установка `MasterVolumeLevel = 0f` невозможна — предупреждение в журнал и попытка `MasterVolumeLevelScalar = 1f`. Ошибки доступа к громкости не фатальны (журнал `WARN`). Фактические значения после установки пишутся в журнал (`INFO`).
- Другие аудиоустройства не изменяются, устройство по умолчанию не меняется, `IPolicyConfig`/`SetDeviceFormat` не используются. Mute/громкость пары при выходе не восстанавливаются.

### 8.3. WASAPI-рендер и конвертация

- Формат: `WaveFormat.CreateIeeeFloatWaveFormat(48000, 2)`.
- `BufferedWaveProvider`: `BufferDuration = 300 мс`, `ReadFully = true`, `DiscardOnBufferOverflow = true`.
- `new WasapiOut(renderDevice, AudioClientShareMode.Shared, false, 100)` → `Init(buffered)` → `Play()`.
- `FeedAudio(ReadOnlySpan<byte>)`: 960 сэмплов PCM16LE → `sample / 32768f` в L и R (переиспользуемый буфер 7680 байт) → `buffered.AddSamples`.
- `ClearBuffer()` — `buffered.ClearBuffer()` под внутренним lock; вызывается на `STATE 0`, при `STATE 1` из выключенного состояния, при отключении клиента, старте сессии и остановке сервера.
- `IsHealthy` = WASAPI-вывод в состоянии `Playing`. Watchdog в UI-потоке (таймер 2 с): если сервер слушает, а бэкенд не `Playing` — переинициализация: освобождение старого бэкенда, до 3 попыток `Open()` с интервалом 2 с; при успехе новый бэкенд подставляется серверу, при неудаче сервер останавливается и панель показывает ошибку.
- Остановка/выход: `Stop()`, `Dispose()`, освобождение устройств и перечислителя.
- `VirtualMicBackend.Open()` синхронно вызывается в UI-потоке при старте/включении сервера/смене порта (занимает ~0,2–0,5 с).

## 9. Настройки и журнал

- `%APPDATA%\MicBridge\settings.json`: `{ "port": 47800, "preferredIp": "192.168.1.35" }`. Запись атомарная (`.tmp` → `File.Move(overwrite)`), кодировка UTF-8 без BOM. Чтение устойчиво к отсутствию/битому JSON/неверным типам: каждое поле проверяется отдельно (`port` — целое 1024–65535, иначе 47800; `preferredIp` — корректный IPv4, иначе `null`). Диагностическое переопределение каталога — `MICBRIDGE_SETTINGS_DIR` (файл `settings.json` в указанном каталоге; используется для изолированных запусков/тестов).
- `%LOCALAPPDATA%\MicBridge\logs\micbridge.log`: UTF-8 с BOM, строки `yyyy-MM-dd HH:mm:ss.fff [INFO|WARN|ERROR] сообщение` (переводы строк внутри сообщения заменяются на ` | `). При превышении 1 МБ файл переименовывается в `micbridge.log.old`. Пишутся запуск/выход, аргументы, найденные IP, подготовка аудиоустройств, запуск/остановка сервера, смена параметров подключения, подключение/отключение клиента с причиной, **переходы микрофона телефона** (`STATE 1`/`STATE 0` без спама на повторах; выключение при завершении сессии), `SPEAKER`-запросы, включение/выключение и ошибки захвата `pcAudio`, ошибки протокола, busy, таймауты, ошибки бэкенда и копирования. Аудиокадры (`AUDIO`/`PC_AUDIO`) не логируются.

## 10. Выбор IP-адресов

- `NetworkInterface.GetAllNetworkInterfaces()`: `OperationalStatus.Up`, исключаются типы `Loopback` и `Tunnel`, адреса IPv4, исключаются `127.*`, `169.254.*`, `0.*`, `>= 224.*`.
- Адаптер помечается виртуальным, если имя или описание содержит (без учёта регистра): `vEthernet`, `Hyper-V`, `VMware`, `VirtualBox`, `Tailscale`, `ZeroTier`, `WSL`, `Docker`, `Loopback`, `TAP`, `Tun`, `VPN`, `Bluetooth`, `Virtual Desktop`, `Oculus`, `Npcap`.
- Виртуальные адаптеры отбрасываются; если после фильтрации список пуст — возвращаются все найденные адреса. Дубликаты адресов схлопываются.
- Сортировка: наличие IPv4-шлюза (+4), частный адрес 10/8, 172.16–31/12, 192.168/16 (+2), `192.168.*` (+1), затем по метрике интерфейса и адресу.
- Сохранённый `preferredIp` используется, если он есть среди найденных адресов; иначе выбирается первый. Выбранный IP влияет только на отображаемую строку и QR; сервер слушает `0.0.0.0`.
- На целевом ПК находится один адрес: `192.168.1.35` (Ethernet 2); VMware, Tailscale, Bluetooth и link-local адреса отфильтрованы.

## 11. Сборка и публикация

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

- Скрипт ищет .NET SDK 8: `DOTNET8_DOTNET` → `dotnet` из `PATH` (если есть SDK 8.x) → `C:\Program Files\dotnet\dotnet.exe` → `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe`. В окружении этого ПК в `PATH` стоит только SDK 6.0.428, полный .NET 8 SDK (8.0.426) лежит в `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe`.
- Параметры скрипта: `-Configuration Release` (по умолчанию), `-SkipTests`, `-SkipPublish`.
- Шаги: `dotnet test windows\MicBridge.Tests\MicBridge.Tests.csproj -c Release` → `dotnet publish windows\MicBridge.Windows\MicBridge.Windows.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist\windows` → проверка наличия `dist\windows\MicBridge.exe`.
- Результат сборки детерминирован: 66 283 092 байта, SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8` (подтверждено повторной сборкой).
- Приложение нельзя пересобрать/перепубликовать, пока запущен `dist\windows\MicBridge.exe` (файл занят) — сначала нажать «Выход» или завершить процесс.

## 12. Проверки

Команды (подробная матрица — в `docs/testing.md`):

```powershell
# unit-тесты (271 тест, включая VirtualMicPairSelectorTests)
dotnet test windows\MicBridge.Tests\MicBridge.Tests.csproj -c Release

# проверка версии (stdout: MicBridge 1.2.0)
dist\windows\MicBridge.exe --version

# реальный E2E через встроенный драйвер UnitraMic: приложение запущено на изолированном порту
# 47804 с временным MICBRIDGE_SETTINGS_DIR и MICBRIDGE_INSTANCE_SUFFIX
artifacts\windows\harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe --host 127.0.0.1 --port 47804 --capture "Microphone Array (Unitra Virtual Audio Cable)" --tag unitra --out artifacts\windows

# pcAudio E2E: сервер запущен с MICBRIDGE_PC_AUDIO_DEVICE=Steam Streaming Microphone
artifacts\windows\pc_audio_harness\bin\Release\net8.0-windows\MicBridge.PcAudioHarness.exe --mode main --host 127.0.0.1 --port 47800 --device "Steam Streaming Microphone" --out artifacts\windows

# pcAudio: ошибка захвата (сервер запущен с MICBRIDGE_PC_AUDIO_DEVICE=__nonexistent__)
artifacts\windows\pc_audio_harness\bin\Release\net8.0-windows\MicBridge.PcAudioHarness.exe --mode error --host 127.0.0.1 --port 47800 --out artifacts\windows

# pcAudio: сценарий панели (тумблер «Звук на телефон» + SPEAKER от клиента); сам запускает/останавливает приложение
powershell -ExecutionPolicy Bypass -File artifacts\windows\pc_audio_panel_scenario.ps1 -OutDir artifacts\windows -Port 47800 -Device "Steam Streaming Microphone"

# журналирование STATE 1/0 (приложение запущено, порт 47800)
python artifacts\windows\mic_state_probe.py 47800

# регрессия: микрофонный E2E на Steam-fallback (ПК без драйвера UnitraMic), UI-сценарии, локализация 13 языков
artifacts\windows\harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe --host 127.0.0.1 --port 47800 --out artifacts\windows
powershell -ExecutionPolicy Bypass -File artifacts\windows\ui_scenarios.ps1
powershell -ExecutionPolicy Bypass -File artifacts\windows\loc_screenshots.ps1
```

Для изолированного прогона рядом с другим экземпляром используются `MICBRIDGE_SETTINGS_DIR` с `settings.json` на отдельном порту (47803/47804) и `MICBRIDGE_INSTANCE_SUFFIX`; сервер и harness/сценарий получают один и тот же порт. Настройки пользователя (`%APPDATA%\MicBridge\settings.json`) не изменялись.

Результаты последней проверки (артефакты — в `artifacts/windows/`):

- **Сборка и unit-тесты**: `scripts\build-windows.ps1` — успех; `dotnet test` — **271 из 271** (264 прежних + 7 новых в `VirtualMicPairSelectorTests`, всего 29 тестов селектора: 14 фактов + 15 theory-кейсов на фактические имена `Speakers (Unitra Virtual Audio Cable)` / `Microphone Array (Unitra Virtual Audio Cable)`, приоритет UnitraMic → Steam → VB-Cable, приоритет фактической пары над алиасами `Unitra Speaker`/`Unitra Microphone` и `MicBridge Virtual Speaker`/`MicBridge Virtual Microphone`, неполные/смешанные пары, отсутствие ложных срабатываний, регистр, пустые списки). Опубликован `dist\windows\MicBridge.exe` — **66 283 092 байта** (63,2 МБ), SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8` (повторная сборка дала тот же файл и хеш); `--version` → `MicBridge 1.2.0`. Выводы: `build_output.txt`, `unit_tests_output.txt`.
- **Реальный E2E через встроенный драйвер UnitraMic (15/15, `e2e_unitra_result.json`, `e2e_unitra_log.txt`, `e2e_unitra_capture.wav`, `e2e_unitra_server_log.txt`)** — порт 47804, временные настройки, драйвер уже установлен в системе:
  - выбор бэкенда в журнале: `Подготовлено устройство (capture) «Microphone Array (Unitra Virtual Audio Cable)»: Mute=False, MasterVolumeLevel=0,00 дБ, Scalar=1,000`; `Подготовлено устройство (render) «Speakers (Unitra Virtual Audio Cable)»: Mute=False, MasterVolumeLevel=0,00 дБ, Scalar=1,000`; `Выбран встроенный виртуальный микрофон MicBridge (драйвер UnitraMic: Unitra Virtual Audio Cable)`; `Аудиобэкенд запущен: MicBridge Virtual Microphone | вывод: «Speakers (Unitra Virtual Audio Cable)» | захват: «Microphone Array (Unitra Virtual Audio Cable)»`. Fallback на Steam не выбирался.
  - Панель (`panel_own_mic.png` 700×1420 — ожидание; `panel_own_mic_connected.png` 700×1420 — клиент `Unitra-Panel-Test`, «Микрофон включён», индикатор уровня): в карточке «Виртуальный микрофон» отображается **MicBridge Virtual Microphone** и полное имя **Microphone Array (Unitra Virtual Audio Cable)**.
  - `HELLO_ACK ok=True, version=1.2.0, virtualMic="MicBridge Virtual Microphone"`; harness захватывал `Microphone Array (Unitra Virtual Audio Cable)` (формат `32 bit IEEFloat: 48000Hz 2 channels`), состояние capture до старта и после теста — `Mute=False, MasterVolumeLevel=0,00 дБ, Scalar=1,000` (снятие Mute/0 дБ захват не ломает).
  - Тон 440 Гц (125 кадров `AUDIO` за 2375 мс): **RMS 0,3535, пик 0,5000 (0,5000305), частота 439,7 Гц, Гёрцель 440=0,5000 (0,49995)**; 660 Гц = 0,0003, 1000 Гц = 0,0002; устойчивое окно 67 680 отсчётов (1,41 с).
  - После `STATE 0` (включая `AUDIO` в mute) и обрыва сокета — тишина: RMS 0,000010, пик 0,000031 (остаточный шум драйвера/квантования, порог теста RMS < 0,001, пик < 0,005), окна 31 680 и 34 080 отсчётов; всего записано 882 240 отсчётов (18,38 с).
  - Повторное подключение W8: тон 660 Гц — RMS 0,3535, пик 0,5000, частота 660,8 Гц, Гёрцель 660=0,4999, 440=0,0008, 1000=0,0008; после `STATE 0` снова тишина (RMS 0,000010, пик 0,000031). Прочие проверки: `unsupported_audio`, `bad_hello`, `protocol_error`, таймауты 3/6 с, `busy`, heartbeat/PING/PONG, `BYE`.
- **pcAudio E2E (25/25, `pc_audio_result.json`, `pc_audio_log.txt`, `pc_audio_received.wav`)** — порт 47803, временные настройки; сервер с `MICBRIDGE_PC_AUDIO_DEVICE=Steam Streaming Microphone`, harness играет тон 440 Гц (амплитуда 0,5) в `Steam Streaming Microphone`:
  - `HELLO_ACK ok:true, version:"1.2.0", features:["pcAudio"], virtualMic:"MicBridge Virtual Microphone", seq:0`; `SPEAKER 1` → `SPEAKER_STATUS {"enabled":true}` пришёл до первого `PC_AUDIO`; до тона 41 нулевой кадр (пик 0,000000);
  - тон: 106 кадров тона, устойчивое окно 78 720 отсчётов; **RMS 0,3536, пик 0,5000, частота 440,2 Гц, Гёрцель 440=0,5000** (660=0,0003, 1000=0,0002); всего 297 кадров `PC_AUDIO` по 1920 байт; интервал **20,00 мс** (50,00 кадр/с), максимум 21,1 мс, пауз > 50 мс — 0; после тона 63 нулевых кадра (пик 0,000000);
  - `PING` во время потока: 3 шт. с интервалами 2,00/2,01 с, `PONG` отвечал harness; сессия жива > 6 с, закрыта после `BYE`; единый `Seq` сервера 0…304 строго по порядку (`HELLO_ACK=305`);
  - повторный `SPEAKER 1` → снова `{"enabled":true}`, поток продолжается (22 кадра за 0,45 с); `SPEAKER 0` → `{"enabled":false}`, после STATUS false 0 кадров `PC_AUDIO`; повторное включение → 36 кадров за 0,7 с, затем выключение → снова 0;
  - старый клиент без `features`: `HELLO_ACK ok:true, version:"1.2.0"` без поля `features`, за 2,3 с только `PING` (без `PC_AUDIO`/`SPEAKER_STATUS`); `SPEAKER 1` → `ERROR unsupported_feature` и закрытие; `features:["futureFeature"]` → ACK `features:[]`, `SPEAKER` → `unsupported_feature`; `features:"pcAudio"` → `ERROR bad_hello`; `SPEAKER` из 2 байт → `ERROR protocol_error`.
- **pcAudio: ошибка захвата (6/6, `pc_audio_error_result.json`, `pc_audio_error_log.txt`)** — при `MICBRIDGE_PC_AUDIO_DEVICE=__nonexistent__`: `SPEAKER 1` → `SPEAKER_STATUS {"enabled":false,"error":"pc_audio_unavailable","message":"Не удалось запустить захват звука компьютера. Проверьте устройство воспроизведения Windows и повторите попытку."}` (262 байта), 0 кадров `PC_AUDIO`; повторный `SPEAKER 1` → снова ошибка; `SPEAKER 0` → `{"enabled":false}`; `BYE` закрывает сессию; ACK `version:"1.2.0", virtualMic:"MicBridge Virtual Microphone"`.
- **pcAudio: панель Windows (7/7, `pc_audio_panel_result.json`, `pc_audio_panel_scenario.log`, снимки `pc_audio_panel_*.png`)** — порт 47803, временные настройки: клик вкл → `STATUS enabled:true` (PC_AUDIO=0), клик выкл → `STATUS enabled:false` (до выключения 91 кадр, после STATUS 0 кадров); `SPEAKER 1` от клиента → `STATUS enabled:true` (счётчик не изменился), 342 кадра за время phone-on; `SPEAKER 0` → `STATUS enabled:false`, после последнего STATUS 0 кадров; `PING`=11, сессия жива, `BYE`; выход кнопкой — процесс завершён, порт 47803 свободен. Базовая панель 700×1420; снимки `pc_audio_panel_off.png`, `pc_audio_panel_on.png`, `pc_audio_panel_off2.png`, `pc_audio_panel_phone_on.png` обновлены (в карточке виртуального микрофона — `MicBridge Virtual Microphone`).
- **UI-сценарии (15/15, `ui_scenarios.log/json`, снимки `panel*.png`, `qr_decode.txt`)** — порт 47800, пользовательские настройки: панель 700×1420 (400×811 логических px); переключатель сервера выкл/вкл; подключение/отключение клиента (W5 UI); копирование `192.168.1.35:47800`; выпадающий список IP; отклонение порта 80 (высота 700×1448); смена порта 47800→47802→47800 с перезапуском сервера, `settings.json` и QR (`micbridge://connect?ip=192.168.1.35&port=47802&v=1` → обратно); скрытие по Esc и клику вне панели; один экземпляр; выход кнопкой, порт 47800 свободен. QR из `panel.png` декодирован: `micbridge://connect?ip=192.168.1.35&port=47800&v=1`; `panel*.png` теперь показывают выбранный `MicBridge Virtual Microphone`.
- **Локализация (13/13, `loc_screenshots.log/json`, `loc_<код>.png`)** — для каждого языка запуск с `MICBRIDGE_LANG=<код>` на порту 47800, снята панель v1.2.0 с выбранным `MicBridge Virtual Microphone` и `Microphone Array (Unitra Virtual Audio Cable)`, корректный выход и освобождение порта; `loc_system_default.png` (без переменной, системный русский) обновлён. Состояния ошибки `mic.notFound`: `loc_de_error.png` — 700×1504, `loc_hi_error.png` — 700×1476, текст переносится полностью без обрезаний; `panel_w11_no_mic.png` (700×1504) и `w11_no_mic_log.txt` актуальны. `--help` на de/ja — UTF-8 (`loc_help_de.txt`, `loc_help_ja.txt`); сообщения сервера на de — `loc_server_messages_de.txt`.
- **Журналирование микрофона** — `mic_state_log.txt`/`mic_state_probe.py` (записи «Микрофон телефона включён/выключен» без спама на повторах и «сессия завершена» при обрыве); код `MicServer` в v1.2.0 не менялся.

## 13. Артефакты проверок (`artifacts/windows/`)

| Файл/папка | Содержимое |
|---|---|
| `panel_own_mic.png`, `panel_own_mic_connected.png` | панель с выбранным `MicBridge Virtual Microphone` и `Microphone Array (Unitra Virtual Audio Cable)`: ожидание (порт 47804) и подключённый клиент с активным микрофоном |
| `panel.png`, `panel_server_off.png`, `panel_server_on.png`, `panel_connected.png`, `panel_port_error.png`, `panel_port_47802.png`, `panel_ip_dropdown.png`, `panel_copied.png` | панель v1.2.0 из UI-сценариев (порт 47800): ожидание, сервер выкл/вкл, подключённый клиент, ошибка порта, порт 47802, список IP, «Скопировано»; выбран `MicBridge Virtual Microphone` |
| `panel_w11_no_mic.png`, `w11_no_mic_log.txt` | сценарий недоступного виртуального микрофона (W11): новая подсказка `mic.notFound`, панель 700×1504, журнал v1.2.0 |
| `e2e_unitra_result.json`, `e2e_unitra_log.txt`, `e2e_unitra_capture.wav`, `e2e_unitra_server_log.txt` | реальный E2E микрофона через встроенный UnitraMic (15/15, порт 47804): измерения тона/тишины, запись с `Microphone Array (Unitra Virtual Audio Cable)`, журнал выбора `MicBridge Virtual Microphone` |
| `e2e_result.json`, `e2e_log.txt`, `audio_capture.wav` | прежний прогон fallback на `Steam Streaming Microphone` (15/15) на ПК без пары UnitraMic; fallback сохраняется для ПК без драйвера |
| `pc_audio_panel_off.png`, `pc_audio_panel_on.png`, `pc_audio_panel_off2.png`, `pc_audio_panel_phone_on.png` | панель в pcAudio-сценарии v1.2.0: «Выключен» / «Передаётся на телефон» (клик и включение с телефона) / снова выключен |
| `pc_audio_panel_unsupported.png`, `pc_audio_panel_error.png` | «Недоступно для этого телефона» (клиент без pcAudio) и ошибка захвата `pc_audio_unavailable` в панели |
| `pc_audio_result.json`, `pc_audio_log.txt`, `pc_audio_received.wav` | результаты pcAudio E2E v1.2.0 (25 проверок), измерения, принятый поток PC_AUDIO (PCM16 моно 48 кГц) |
| `pc_audio_error_result.json`, `pc_audio_error_log.txt` | сценарий ошибки захвата (`pc_audio_unavailable`, 6/6) |
| `pc_audio_panel_result.json`, `pc_audio_panel_scenario.log`, `pc_audio_panel_client.json`, `pc_audio_panel_client.log` | сценарий панели «Звук на телефон» (7/7) |
| `pc_audio_legacy_panel.json/.log`, `pc_audio_error_panel_client.json/.log` | журналы вспомогательных клиентов для снимков «Недоступно…» и ошибки в панели |
| `mic_state_probe.py`, `mic_state_log.txt` | проверка журналирования `STATE 1/0` (без спама на повторах, выключение при обрыве) |
| `loc_en.png` … `loc_id.png` (13 файлов) | панель ожидания v1.2.0 на каждом из 13 языков (`MICBRIDGE_LANG`), выбран `MicBridge Virtual Microphone` |
| `loc_system_default.png` | панель v1.2.0 без переопределения языка (системный русский) |
| `loc_de_error.png`, `loc_hi_error.png` | состояние ошибки «виртуальный микрофон не найден» с новой подсказкой на de (700×1504) и hi (700×1476) |
| `loc_screenshots.log`, `loc_screenshots.json`, `loc_screenshots.ps1`, `capture_panel.ps1`, `capture_tray.ps1`, `ui_scenarios.ps1`, `ui_exit.ps1`, `pc_audio_panel_scenario.ps1` | вспомогательные скрипты проверки и снимков (с повторами при перехвате фокуса; `loc_screenshots.ps1` отслеживает PID своего экземпляра) |
| `loc_server_messages.py`, `loc_server_messages_de.txt`, `loc_help_de.txt`, `loc_help_ja.txt` | зонд локализованных сообщений сервера и вывод `--help` |
| `tray_area.png` | область уведомлений с иконкой MicBridge |
| `ui_scenarios.log`, `ui_scenarios.json`, `qr_decode.txt` | результаты UI-сценариев v1.2.0 (15/15) и строка QR из `panel.png` |
| `build_output.txt`, `unit_tests_output.txt` | вывод `scripts\build-windows.ps1` и контрольного `dotnet test` (271 из 271) |
| `harness/` | исходники и сборка `MicBridge.AudioHarness` (независимый TCP-клиент + захват виртуального микрофона; `--capture` — имя capture-устройства, `--tag` — префикс имён результатов, например `e2e_unitra_*`) |
| `pc_audio_harness/` | исходники и сборка `MicBridge.PcAudioHarness` (`--mode main/error/panelClient/probe`: независимый TCP-клиент, проигрывание тона в render-устройство, анализ PC_AUDIO; проверка версии ACK 1.2.0) |
| `qrcheck/` | утилита декодирования QR со скриншота (ZXing.Net) |

## 14. Ограничения и особенности

- **Встроенный драйвер UnitraMic** установлен в системе (`ROOT\VIRTUALAUDIODRIVER\0000`, служба `VirtualAudioDriver`); фактические FriendlyName MMDevice — render `Speakers (Unitra Virtual Audio Cable)`, capture `Microphone Array (Unitra Virtual Audio Cable)`. Реальный E2E подтвердил выбор `MicBridge Virtual Microphone` (не Steam), снятие Mute/установку 0 дБ (`Mute=False, MasterVolumeLevel=0,00 дБ, Scalar=1,000` до и после теста) и прохождение звука через драйвер; драйвер в этом цикле не переустанавливался и не удалялся. Алиасы `Unitra Speaker`/`Unitra Microphone`, `MicBridge Virtual Speaker`/`MicBridge Virtual Microphone`, fallback Steam и VB-Audio Virtual Cable проверены unit-тестами; реальный fallback на Steam для ПК без драйвера в этом цикле не перепроверялся (прежний прогон — `e2e_result.json`).
- **pcAudio**: проверено на виртуальных render-endpoint'ах `Speakers (Steam Streaming Microphone)` (основной прогон, громкость 0 дБ → амплитуда 0,5000) и `Speakers (Steam Streaming Speakers)` (отдельный зонд: захват масштабируется линейным усилением endpoint'а по дБ; при −5,41 дБ получено 0,2682). Захват с **системного устройства воспроизведения по умолчанию** (ветка без `MICBRIDGE_PC_AUDIO_DEVICE`) в E2E не запускался, чтобы не выводить тон на физический выход (ТВ/колонки); код использует `GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)`, ошибка недоступного устройства проверена через `__nonexistent__`.
- Конвертер поддерживает форматы float/PCM 8/16/24/32 (в т. ч. `WaveFormatExtensible`), любые частоту и число каналов (downmix усреднением + WDL-ресемплинг), но вживую проверен только на 48 кГц / 2 канала / float32.
- Самопроизвольная остановка `WasapiLoopbackCapture` во время активной передачи обрабатывается (статус с ошибкой, выключение режима), но физическое отключение/смена устройства во время передачи не воспроизводились.
- Сквозная проверка `pcAudio` с реальным Android-клиентом (экран «Динамик ПК», воспроизведение `AudioTrack`) в этот набор не входит — Android-часть реализуется отдельно по `docs/protocol.md`; проверка на реальном телефоне выполняется пользователем.
- Проверка W11 выполнена через `MICBRIDGE_SIMULATE_NO_MIC=1`; физическое отключение/блокировка устройств не выполнялась.
- Резервная пара VB-Audio Virtual Cable в коде поддержана, но на целевом ПК драйвер не установлен и вживую не проверялась.
- Восстановление бэкенда виртуального микрофона при пропаже устройства (watchdog) реализовано, но на реальном отключении устройства не воспроизводилось.
- Клик по иконке трея и наведение на неё в автоматических сценариях не эмулировались (иконка в трее подтверждена скриншотом `tray_area.png`, открытие/скрытие панели — через `--show`, Esc, клик вне панели и кнопку «Выход»).
- Панель скрывается при любой деактивации окна (в т. ч. если фокус забирает другая программа) — это штатное поведение; на общем рабочем столе с другими активными окнами панель для скриншота показывается повторно через `MicBridge.exe --show` (скрипты снимков делают повторы).
- Сжатый single-file exe при первом запуске распаковывает нативные библиотеки во временную папку (запуск занимает ~1–2 с).
- Одновременно поддерживается один клиент; при занятом порте сервер не стартует и показывает ошибку в панели; смена порта выполняется в панели.
- Уведомления balloon при подключении/отключении не показываются.
- Локализация: интерфейс и сообщения протокола следуют языку Windows-приложения (системная UI-культура или `MICBRIDGE_LANG`); отдельного переключателя в панели нет. Журнал и консольная диагностика остаются на русском. `--help`/`--version` используют `AttachConsole` и UTF-8; в устаревшей консоли с растровым шрифтом не-ASCII символы могут отображаться как «?».
- Без `MICBRIDGE_LANG` язык определяется системной UI-культурой на момент запуска; смена языка ОС подхватывается после перезапуска приложения.
