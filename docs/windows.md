# Windows-приложение MicBridge

## 1. Расположение и артефакты

- Решение: `windows/MicBridge.sln` (проекты `MicBridge.Windows`, `MicBridge.Tests`).
- Исходники приложения: `windows/MicBridge.Windows/` (`MicBridge.Windows.csproj`, `AssemblyName = MicBridge`).
- Готовая сборка: `dist/windows/MicBridge.exe` — self-contained single-file win-x64 (сжатый, ~63,2 МБ), других файлов рядом не требуется.
- Скрипт сборки: `scripts/build-windows.ps1` (unit-тесты + публикация).
- Unit-тесты: `windows/MicBridge.Tests/` (xUnit: протокол, HELLO, QR, выбор IP, настройки, журнал, PCM-конвертер, локализация — выбор языка, полнота 13 словарей, плейсхолдеры, форматирование).
- Артефакты проверок: `artifacts/windows/` (скриншоты панели, в т. ч. на всех 13 языках, лог/результат E2E, WAV-запись с виртуального микрофона, harness и вспомогательные скрипты; см. раздел 12).

### Структура проекта `windows/MicBridge.Windows/`

| Путь | Назначение |
|---|---|
| `Program.cs` | точка входа: аргументы, `Mutex` одного экземпляра, именованное событие показа панели, запуск `ApplicationContext` |
| `Core/AppInfo.cs` | имя, версия, границы порта |
| `Core/Protocol/FrameCodec.cs` | заголовок/кадр протокола v1: кодирование, проверка magic/version/type/length, точное асинхронное чтение кадра |
| `Core/Protocol/ProtocolMessages.cs` | разбор `HELLO` (`HelloParser`), сборка JSON `HELLO_ACK`/`ERROR` |
| `Core/QrPayload.cs` | формирование и разбор строки `micbridge://connect?ip=...&port=...&v=1` |
| `Core/Localization/L.cs`, `Loc.cs` | локализация: константы ключей `L.*`, выбор языка (`MICBRIDGE_LANG` → системная культура → `en`), `T`/`TFor` с форматированием и fallback |
| `Core/Localization/Strings.En.cs` … `Strings.Id.cs` | 13 встроенных словарей (`FrozenDictionary`), по одному файлу на язык (`En`, `Ru`, `Es`, `Pt`, `De`, `Fr`, `It`, `Tr`, `Zh`, `Ja`, `Ko`, `Hi`, `Id`) |
| `Core/NetworkAddresses.cs` | перечисление IPv4-адресов, фильтрация виртуальных адаптеров, выбор лучшего/сохранённого адреса |
| `Core/AppSettings.cs` | `AppSettings`, `SettingsStore` (`%APPDATA%\MicBridge\settings.json`) |
| `Core/AppLog.cs` | журнал `%LOCALAPPDATA%\MicBridge\logs\micbridge.log` с ротацией (1 МБ, один файл `.old`) |
| `Core/Audio/PcmConverter.cs` | PCM16LE моно → float stereo, пик сигнала, генерация тестового тона |
| `Core/Audio/VirtualMicBackend.cs` | поиск пары Steam Streaming Microphone / VB-Audio Virtual Cable, снятие Mute и 0 дБ, `BufferedWaveProvider` + `WasapiOut` |
| `Core/Server/MicServer.cs` | TCP-сервер: приём подключений, `HELLO`, один активный клиент, `PING`, таймауты, событие-сессии |
| `UI/Theme.cs`, `UI/PopupPanel.cs` | тёмная тема и всплывающая панель (кастомная отрисовка, GDI+) |
| `UI/ToggleSwitch.cs`, `UI/PillButton.cs`, `UI/IpSelector.cs` | переключатель, кнопка, выпадающий список IP (тёмное всплывающее окно без активации) |
| `UI/QrCodeRenderer.cs`, `UI/TrayIconFactory.cs` | QR через `PngByteQRCode`; программная отрисовка иконки трея |
| `UI/TrayApplicationContext.cs` | связка UI/сервер/бэкенд/настройки, операции запуска-остановки-перезапуска, watchdog бэкенда, выход |

## 2. Технологический стек

- .NET 8, `net8.0-windows`, WinForms (`UseWindowsForms=true`, `UseWPF=false`), C# 12, `Nullable=enable`, DPI-awareness `PerMonitorV2` (`app.manifest` + `Application.SetHighDpiMode`).
- NuGet: `NAudio 2.2.1`, `QRCoder 1.6.0` (генерация PNG через `PngByteQRCode`, без зависимости QRCoder от System.Drawing), `System.Text.Json` (в составе runtime).
- Тесты: `Microsoft.NET.Test.Sdk 17.11.1`, `xunit 2.9.2`, `xunit.runner.visualstudio 2.8.2`.
- Трей: `NotifyIcon`; иконка рисуется программно (скруглённый синий квадрат с микрофоном и цветной точкой состояния), `Bitmap.GetHicon()` → `Icon.Clone()` → `DestroyIcon`. Иконка пересоздаётся при смене состояния.
- Один экземпляр: именованный `Mutex` `Local\MicBridge.Windows.SingleInstance`; второй запуск завершается сразу (код 0). Если второй запуск с `--show`, он сигналит именованному событию `Local\MicBridge.Windows.ShowPanel`, и работающий экземпляр показывает панель.

## 3. Точка входа и режимы запуска

- Обычный запуск: без главного окна, иконка в трее, сервер стартует автоматически (если аудиобэкенд доступен).
- `--show` (или `--show-panel`): после старта цикла сообщений открыть панель; для уже работающего экземпляра — показать его панель.
- `--version`: вывести `MicBridge 1.0.0` и завершиться (вывод подключается к консоли родителя через `AttachConsole`).
- `--help`: краткая справка на выбранном языке интерфейса, код возврата 0 (вывод в UTF-8, `Console.OutputEncoding`).
- `MICBRIDGE_LANG=<код>` (переменная окружения): переопределение языка интерфейса (см. раздел 5).
- Диагностический хук `MICBRIDGE_SIMULATE_NO_MIC=1` (переменная окружения): `VirtualMicBackend.Open()` сразу выбрасывает ошибку «виртуальный микрофон не найден» (на языке интерфейса) без обращения к устройствам — используется для проверки сценария W11.

## 4. Всплывающее меню (панель)

- Открывается по клику левой или правой кнопкой по иконке в трее; повторный клик скрывает (учитывается деактивация от того же клика). Клик вне панели, `Esc` (в т. ч. при фокусе в поле порта), сворачивание/деактивация скрывают панель. Alt+F4 панель не закрывает — только скрывает.
- Панель без рамки (`FormBorderStyle.None`), `TopMost`, `ShowInTaskbar=false`, скруглённая область (`Region`), позиционируется в правом нижнем углу рабочей области экрана, где находится курсор (отступ 10 логических px). При изменении высоты (ошибка порта/бэкенда) нижний правый угол удерживается в рабочей области.
- Вывод на передний план: `Show` + `Activate` + `SetForegroundWindow` с `AttachThreadInput` к потоку текущего foreground-окна (работает и при запуске из фонового процесса). При открытии фокус не ставится в поле порта (нет выделения текста).
- Логические размеры 400 px по ширине, масштабирование по `DeviceDpi / 96` (на целевом ПК 175 % → окно 700 px физической ширины); шрифты `Segoe UI` в пунктах масштабируются автоматически. Тёмная палитра: фон `#15171C`, карточки `#1D2027`, акцент `#4C8DFF`, успех `#34D399`, ожидание `#F5B942`, ошибка `#F87171`, выключено `#7C8598`.
- Состав сверху вниз:
  1. **Шапка**: градиентный логотип-микрофон, `MicBridge`, версия `v1.0.0`, цветная точка и подзаголовок статуса: «Ожидание подключения телефона» (жёлтая), «Подключён: <устройство>» (зелёная), «Ошибка запуска сервера» (красная), «Сервер выключен»/«Сервер остановлен» (серая).
  2. **Карточка «Сервер / Телефон / Виртуальный микрофон»**:
     - «Сервер»: переключатель вкл/выкл и строка состояния: «Запущен на 0.0.0.0:<порт>» / «Выключен» / «Остановлен» / текст ошибки запуска (красным, с переносом).
     - «Телефон»: имя устройства (или «Не подключён»), удалённый IP справа; строка микрофона с точкой: «Ожидание телефона» / «Микрофон выключен» / «Микрофон включён» (зелёная); индикатор уровня входящего сигнала (пик со сглаживанием, зелёный → жёлтый при > 0,8 → красный при > 0,95).
     - «Виртуальный микрофон»: при успехе — `Steam Streaming Microphone` (или `VB-Audio Virtual Cable`) и полное имя capture-устройства (`Microphone (Steam Streaming Microphone)`); при ошибке — красный текст причины с подсказкой.
  3. **Карточка «Подключение»**: выпадающий список IP (кастомный `IpSelector`, всплывающее окно `WS_EX_NOACTIVATE` не забирает фокус), поле порта (только цифры, 1024–65535), строка `IP:порт` (жирный 13 pt) и кнопка «Копировать» (после копирования на 1,6 с показывает «Скопировано»).
     - Выбор IP применяется сразу; порт применяется по `Enter`, при потере фокуса, при скрытии панели и перед копированием/выходом. Неверный порт: красная рамка поля и сообщение «Порт должен быть числом от 1024 до 65535» (высота карточки увеличивается), сервер и QR не меняются.
     - Изменение IP или порта сохраняет настройки в `settings.json`, обновляет строку `IP:порт`, QR и перезапускает сервер (остановка → освобождение бэкенда → открытие бэкенда → запуск на новом порту).
  4. **QR-код**: белая скруглённая подложка 228 px, изображение 200 px (`PngByteQRCode`, ECC M, тёмные модули `#0B0D12`, масштаб `NearestNeighbor`), подпись «Наведите камеру в приложении MicBridge». Пока сервер не в состоянии `Listening`, QR затемняется полупрозрачным слоем с плашкой «Сервер выключен» / «Сервер остановлен» / «Сервер не запущен».
  5. **Кнопка «Выход»** на всю ширину карточки (при наведении — красный текст): корректно останавливает сервер, освобождает бэкенд, скрывает и удаляет иконку, завершает процесс.
- Иконка в трее: цвет точки — серый (выключен), жёлтый (ожидание), зелёный (подключён), красный (ошибка). Tooltip: «MicBridge — сервер выключен» / «MicBridge — ожидание клиента» / «MicBridge — подключён: <имя>» / «MicBridge — ошибка» (обрезается до 63 символов).
- Обновления из фоновых потоков доставляются только через `Control.BeginInvoke` на UI-поток; UI-поток не блокируется на вводе-выводе.

## 5. Локализация интерфейса

- Поддерживаемые языки (13 кодов): `en` (English — базовый и fallback), `ru`, `es`, `pt` (Português, Brasil), `de`, `fr`, `it`, `tr`, `zh` (简体中文), `ja`, `ko`, `hi`, `id`. Список кодов — `Loc.SupportedLanguages`; соответствие языков и правила — в `docs/localization.md`. Ручного переключателя языка в интерфейсе нет.
- Словари встроены в приложение: `Core/Localization/L.cs` (ключи `L.*`), `Core/Localization/Loc.cs` (механизм), `Core/Localization/Strings.<Код>.cs` (`Strings.En.cs`, `Strings.Ru.cs`, `Strings.Es.cs`, `Strings.Pt.cs`, `Strings.De.cs`, `Strings.Fr.cs`, `Strings.It.cs`, `Strings.Tr.cs`, `Strings.Zh.cs`, `Strings.Ja.cs`, `Strings.Ko.cs`, `Strings.Hi.cs`, `Strings.Id.cs`). Каждый язык — `FrozenDictionary<string, string>` с одинаковым набором из 76 ключей. Внешних файлов локализации и satellite-сборок нет — `dist/windows/MicBridge.exe` остаётся одним self-contained single-file файлом.
- Выбор языка (`Loc.ResolveLanguage`, вызывается один раз при старте в `Program.Main` через `Loc.Initialize()`, результат — `Loc.CurrentLanguage`):
  1. переменная окружения `MICBRIDGE_LANG`: если непустое значение после `Trim` (регистр не важен) входит в список поддерживаемых кодов (например, `DE`, ` zh `) — берётся оно; пустое/пробельное или неизвестное значение (в том числе региональный код `de-DE`) игнорируется;
  2. иначе `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` (`de-AT` → `de`, `pt-BR`/`pt-PT` → `pt`, `zh-CN`/`zh-TW` → `zh`, `ja-JP` → `ja`, `ko-KR` → `ko`, …); если код поддерживается — используется он;
  3. иначе `en` (например, `uk-UA`, `ar-SA`, инвариантная культура).
  Язык фиксируется на процесс; сменить его можно перезапуском приложения (или переменной `MICBRIDGE_LANG`). `MICBRIDGE_LANG` — диагностическое переопределение для проверок и скриншотов без смены языка ОС.
- Что локализуется (все пользовательские строки проходят через `Loc.T`/`Loc.TFor`): заголовки и статусы панели (шапка, сервер, телефон, микрофон, виртуальный микрофон, ошибки фаз/бэкенда), подписи карточек и полей, кнопки «Копировать»/«Скопировано»/«Выход», сообщение валидации порта, подпись QR, плашки затемнения QR, заглушки пустого списка IP, подсказки трея (`NotifyIcon.Text`), `AccessibleName` элементов управления, сообщения `HELLO_ACK.message`/`ERROR.message` сервера (`busy`, `unsupported_audio`, `virtual_mic_unavailable`, `bad_hello`, `protocol_error`, `timeout`, занятый порт, внутренние ошибки), сообщения разбора QR-строки (`QrPayload.TryParse`) и справка `--help`.
- Не переводятся: `MicBridge`, `MicBridge.exe`, `Steam`, `Steam Streaming Microphone`, `VB-Audio Virtual Cable`, `CABLE Input`, `CABLE Output`, JSON-ключи и коды `error`, `IP:PORT`, номера портов, строка `micbridge://connect?...`, `v1.0.0`. Журнал (`%LOCALAPPDATA%\MicBridge\logs\micbridge.log`) и сообщения запуска в консоль остаются на русском (журнал не является пользовательским интерфейсом).
- Сообщения протокола (`HELLO_ACK.message`, `ERROR.message`) формируются на языке, выбранном в Windows-приложении; коды `error` и структура JSON не меняются (Android показывает свой локализованный текст по известным кодам, `message` использует для неизвестных).
- Вёрстка: ширина панели 400 логических px; длинные ошибки переносятся по словам (`WordBreak`) и увеличивают высоту карточки/панели; подзаголовок шапки и статусы при переполнении обрезаются с многоточием (`EndEllipsis`). Тексты для de/fr/es/pt/id подобраны компактно; проверено скриншотами всех 13 языков и состояния ошибки на de и hi.
- Добавление нового языка: создать `Strings.<Код>.cs` с полным набором ключей `L.*`, зарегистрировать словарь в `Loc.Dictionaries` и код в `Loc.SupportedLanguages`, добавить язык в `docs/localization.md` и в тесты (количество языков/языковые метки), затем `dotnet test` (тесты проверят одинаковый набор ключей, непустые значения, совпадение плейсхолдеров `{0}`/`{1}` и форматирование) и снять скриншот с `MICBRIDGE_LANG=<код>`.

## 6. Сервер

- `TcpListener` на `IPAddress.Any`, порт из настроек, только IPv4. Принятым сокетам выставляется `NoDelay = true`.
- Каждое входящее подключение обрабатывается отдельной задачей; порядок проверки `HELLO`: чтение первого кадра (таймаут 3 с) → magic/version/type/length → JSON и аудиополя → слот (busy) → готовность бэкенда.
- Кадр с неверным magic/версией/неизвестным типом/`Length > 16384` → `ERROR {"error":"protocol_error",...}` и закрытие. Первый кадр не `HELLO` → `ERROR protocol_error`; некорректный JSON/типы/отсутствие аудиополей → `ERROR bad_hello`; целые аудиополя не равны 48000/1/16/960 → `HELLO_ACK ok:false, error:"unsupported_audio"`; занятый слот → `HELLO_ACK ok:false, error:"busy"`; бэкенд недоступен → `HELLO_ACK ok:false, error:"virtual_mic_unavailable"`. Тексты `message` — на языке интерфейса Windows-приложения (см. раздел 5; JSON UTF-8 без BOM, кириллица не экранируется); коды `error` не переводятся.
- Успешный `HELLO_ACK` (`ok:true`, `server`, `version`, `name = Environment.MachineName`, `virtualMic`, аудиополя) отправляется с `Seq = 0`. Далее `PING` каждые 2 с (первый через 2 с) с собственным счётчиком сервера начиная с 0; `ERROR`/`BYE` берут следующий номер. `PONG` от клиента принимается с пустым payload (любой `Seq`), продлевает активность.
- Таймаут неактивности 6 с: если за 6 с не пришло ни одного корректного кадра, сервер отправляет `ERROR {"error":"timeout"}` (с таймаутом отправки 1,5 с) и закрывает соединение.
- `AUDIO`: payload ровно 1920 байт (иначе `ERROR protocol_error`); при выключенном микрофоне отбрасывается, при включённом передаётся в бэкенд и обновляет уровень (события уровня — не чаще 20 раз в секунду). `STATE`: payload ровно 1 байт `0x00`/`0x01` (иначе `ERROR protocol_error`). `STATE 0` всегда очищает буфер; `STATE 1` очищает буфер только при переходе из выключенного состояния (повторный `STATE 1` буфер не сбрасывает). `BYE` закрывает сессию без ответа. Кадры `PING`/`HELLO`/`HELLO_ACK`/`ERROR` от клиента — `protocol_error`; `PONG` с непустым payload — `protocol_error`.
- Слот освобождается сразу после закрытия сокета (в т. ч. при обрыве связи и при остановке сервера). При завершении сессии буфер бэкенда очищается, UI получает события «клиент отключён», «микрофон выключен», уровень 0.
- Запись кадров — под `SemaphoreSlim` с переиспользуемым буфером 12 + 16384 байт; чтение — точное (`ReadExactlyAsync`) с отдельным на кадр таймаутом 6 с. Отдельного `BYE` при остановке сервера клиенту не отправляется: сервер закрывает сокет (клиент Android обнаруживает разрыв/таймаут чтения).
- Остановка сервера (`StopAsync`): отмена `CancellationTokenSource`, остановка слушателя, закрытие активного сокета (`Shutdown`/`Close`), ожидание цикла приёма и обработчиков (не более 3 с), затем событие `Stopped`. Запуск и остановка сериализованы `SemaphoreSlim` в `TrayApplicationContext`, поэтому переключения IP/порта/сервера не создают гонок.
- События сервера: `PhaseChanged(Stopped|Listening|Error, error)`, `ClientChanged(ClientInfo?)`, `MicActiveChanged(bool)`, `LevelChanged(float)`. Ошибка привязки порта (`AddressAlreadyInUse`) приходит как `Error` с локализованным текстом (`server.bindInUse` / `server.bindFailed`, например «Не удалось запустить сервер на порту 47800: порт 47800 уже используется другой программой»).

## 7. Аудиобэкенд виртуального микрофона

### 7.1. Поиск пары устройств

NAudio `MMDeviceEnumerator`, только `DeviceState.Active`:
1. **Steam Streaming Microphone**: render `FriendlyName` содержит `Steam Streaming Microphone` (предпочтение имени, начинающемуся с `Speakers (`), capture — содержит `Steam Streaming Microphone` (предпочтение `Microphone (`). Отображаемое имя — `Steam Streaming Microphone`.
2. **VB-Audio Virtual Cable** (резерв): render содержит `CABLE Input`, capture содержит `CABLE Output`. Отображаемое имя — `VB-Audio Virtual Cable`.
3. Если пары нет — `VirtualMicUnavailableException` с текстом: «Виртуальный микрофон не найден. Установите Steam (компонент Steam Streaming Microphone) или VB-Audio Virtual Cable и перезапустите MicBridge.» Сервер не стартует, панель показывает ошибку с подсказкой, приложение продолжает работать.

### 7.2. Подготовка пары

- Для capture и render: `AudioEndpointVolume.Mute = false`, затем `MasterVolumeLevel = 0f` (дБ). Если установка `MasterVolumeLevel = 0f` невозможна — предупреждение в журнал и попытка `MasterVolumeLevelScalar = 1f`. Ошибки доступа к громкости не фатальны (журнал `WARN`). Фактические значения после установки пишутся в журнал (`INFO`).
- Другие аудиоустройства не изменяются, устройство по умолчанию не меняется, `IPolicyConfig`/`SetDeviceFormat` не используются. Mute/громкость пары при выходе не восстанавливаются (иначе виртуальный микрофон перестал бы работать для других приложений).

### 7.3. WASAPI-рендер и конвертация

- Формат: `WaveFormat.CreateIeeeFloatWaveFormat(48000, 2)`.
- `BufferedWaveProvider`: `BufferDuration = 300 мс`, `ReadFully = true`, `DiscardOnBufferOverflow = true`.
- `new WasapiOut(renderDevice, AudioClientShareMode.Shared, false, 100)` → `Init(buffered)` → `Play()`.
- `FeedAudio(ReadOnlySpan<byte>)`: 960 сэмплов PCM16LE → `sample / 32768f` в L и R (переиспользуемый буфер 7680 байт, без аллокаций на кадр) → `buffered.AddSamples`.
- `ClearBuffer()` — `buffered.ClearBuffer()` под внутренним lock; вызывается на `STATE 0`, при `STATE 1` из выключенного состояния, при отключении клиента, старте сессии и остановке сервера.
- `IsHealthy` = WASAPI-вывод в состоянии `Playing`. Watchdog в UI-потоке (таймер 2 с): если сервер слушает, а бэкенд не `Playing` — переинициализация: освобождение старого бэкенда, до 3 попыток `Open()` с интервалом 2 с; при успехе новый бэкенд подставляется серверу (новые сессии используют его), при неудаче сервер останавливается и панель показывает ошибку. Текущая активная сессия при переинициализации остаётся без звука до переподключения.
- Остановка/выход: `Stop()`, `Dispose()`, освобождение устройств и перечислителя.
- Совместимость: `VirtualMicBackend.Open()` синхронно вызывается в UI-потоке при старте/включении сервера/смене порта (занимает ~0,2–0,5 с).

## 8. Настройки и журнал

- `%APPDATA%\MicBridge\settings.json`: `{ "port": 47800, "preferredIp": "192.168.1.35" }`. Запись атомарная (`.tmp` → `File.Move(overwrite)`), кодировка UTF-8 без BOM. Чтение устойчиво к отсутствию/битому JSON/неверным типам: каждое поле проверяется отдельно (`port` — целое 1024–65535, иначе 47800; `preferredIp` — корректный IPv4, иначе `null`), имена полей регистронезависимы.
- `%LOCALAPPDATA%\MicBridge\logs\micbridge.log`: UTF-8 с BOM, строки `yyyy-MM-dd HH:mm:ss.fff [INFO|WARN|ERROR] сообщение` (переводы строк внутри сообщения заменяются на ` | `). При превышении 1 МБ файл переименовывается в `micbridge.log.old` (старый `.old` удаляется). Пишутся запуск/выход, аргументы, найденные IP, подготовка аудиоустройств, запуск/остановка сервера, смена параметров подключения, подключение/отключение клиента с причиной, ошибки протокола, busy, таймауты, ошибки бэкенда и копирования. Аудиокадры не логируются.

## 9. Выбор IP-адресов

- `NetworkInterface.GetAllNetworkInterfaces()`: `OperationalStatus.Up`, исключаются типы `Loopback` и `Tunnel`, адреса IPv4, исключаются `127.*`, `169.254.*`, `0.*`, `>= 224.*`.
- Адаптер помечается виртуальным, если имя или описание содержит (без учёта регистра): `vEthernet`, `Hyper-V`, `VMware`, `VirtualBox`, `Tailscale`, `ZeroTier`, `WSL`, `Docker`, `Loopback`, `TAP`, `Tun`, `VPN`, `Bluetooth`, `Virtual Desktop`, `Oculus`, `Npcap`.
- Виртуальные адаптеры отбрасываются; если после фильтрации список пуст — возвращаются все найденные адреса (включая виртуальные). Дубликаты адресов схлопываются.
- Сортировка: наличие IPv4-шлюза (+4), частный адрес 10/8, 172.16–31/12, 192.168/16 (+2), `192.168.*` (+1), затем по метрике интерфейса и адресу.
- Сохранённый `preferredIp` используется, если он есть среди найденных адресов; иначе выбирается первый (лучший). Выбранный IP влияет только на отображаемую строку и QR; сервер слушает `0.0.0.0`.
- На целевом ПК находится один адрес: `192.168.1.35` (Ethernet 2); VMware, Tailscale, Bluetooth и link-local адреса отфильтрованы.

## 10. Сборка и публикация

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

- Скрипт ищет .NET SDK 8: `DOTNET8_DOTNET` → `dotnet` из `PATH` (если есть SDK 8.x) → `C:\Program Files\dotnet\dotnet.exe` → `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe`. В окружении этого ПК в `PATH` стоит только SDK 6.0.428, а полный .NET 8 SDK (8.0.426) лежит в `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe` (рантайм 8.0.3 также установлен в `C:\Program Files\dotnet`).
- Параметры скрипта: `-Configuration Release` (по умолчанию), `-SkipTests`, `-SkipPublish`.
- Шаги: `dotnet test windows\MicBridge.Tests\MicBridge.Tests.csproj -c Release` → `dotnet publish windows\MicBridge.Windows\MicBridge.Windows.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist\windows` → проверка наличия `dist\windows\MicBridge.exe`.
- Ручная сборка тестов: `dotnet test windows\MicBridge.Tests\MicBridge.Tests.csproj -c Release` (или `windows\MicBridge.sln`).
- Приложение нельзя пересобрать/перепубликовать, пока запущен `dist\windows\MicBridge.exe` (файл занят) — сначала нажать «Выход» или завершить процесс.

## 11. Проверки

Команды (подробная матрица — в `docs/testing.md`):

```powershell
# unit-тесты (196 тестов: 154 прежних + 42 на локализацию)
dotnet test windows\MicBridge.Tests\MicBridge.Tests.csproj -c Release

# скриншот панели (запущенный MicBridge; -ShowFirst показывает панель через второй экземпляр --show)
powershell -ExecutionPolicy Bypass -File artifacts\windows\capture_panel.ps1 -OutFile artifacts\windows\panel.png -ShowFirst

# E2E: протокол + тон 440/660 Гц в виртуальном микрофоне (приложение запущено, порт 47800)
artifacts\windows\harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe --host 127.0.0.1 --port 47800 --out artifacts\windows

# UI-сценарии (переключатель сервера, ввод порта, копирование, Esc/клик вне, один экземпляр, выход)
powershell -ExecutionPolicy Bypass -File artifacts\windows\ui_scenarios.ps1

# локализация: скриншоты панели на всех 13 языках через MICBRIDGE_LANG (запуск → снимок → «Выход»)
powershell -ExecutionPolicy Bypass -File artifacts\windows\loc_screenshots.ps1

# локализация: сообщения сервера ERROR/HELLO_ACK (приложение запущено с MICBRIDGE_LANG=de, порт 47800)
python artifacts\windows\loc_server_messages.py 47800 artifacts\windows\loc_server_messages_de.txt

# локализация: справка --help (UTF-8) с выбранным языком
$env:MICBRIDGE_LANG='de'; dist\windows\MicBridge.exe --help > artifacts\windows\loc_help_de.txt
```

Результаты последней проверки (артефакты — в `artifacts/windows/`):

- **Сборка и unit-тесты**: `dotnet test` — 196 из 196 пройдено (154 прежних + 42 новых: выбор языка/fallback/`MICBRIDGE_LANG`, полнота 13 словарей по 76 ключей, плейсхолдеры `{0}`/`{1}`, форматирование, сохранение технических имён); публикация — `dist\windows\MicBridge.exe` (66 264 466 байт, один файл), запускается, `--version`/`--help` возвращают код 0. Вывод сборки — `build_output.txt`.
- **Локализация (13 языков)**: `loc_screenshots.ps1` — 13 из 13 языков (`en`, `ru`, `es`, `pt`, `de`, `fr`, `it`, `tr`, `zh`, `ja`, `ko`, `hi`, `id`): для каждого приложение запускалось с `MICBRIDGE_LANG=<код>`, слушало порт 47800, снят скриншот `loc_<код>.png` (панель 400×748 логических px, все строки помещаются, обрезаний/переносов с потерей текста нет), выполнен корректный выход кнопкой «Выход» (`loc_screenshots.log`, `loc_screenshots.json` — 13/13 без замечаний). Без `MICBRIDGE_LANG` на русской ОС интерфейс русский (`loc_system_default.png`, QR из неё декодируется в `micbridge://connect?ip=192.168.1.35&port=47800&v=1`). Состояние ошибки «виртуальный микрофон не найден» (`MICBRIDGE_SIMULATE_NO_MIC=1`) проверено на de и hi: длинный текст переносится на 3 строки внутри карточки, панель 700×1336 физических px, всё читаемо — `loc_de_error.png`, `loc_hi_error.png`. Сообщения сервера на `MICBRIDGE_LANG=de` (`loc_server_messages_de.txt`): `unsupported_audio` → «Nur PCM16, 48 kHz, Mono, 960-Sample-Frames werden unterstützt», `bad_hello` → «Ungültiges JSON in HELLO» / «Die HELLO-Audiofelder …», `protocol_error` → «Ungültige Frame-Magic», `busy` → «Es ist bereits ein anderes Telefon mit dem Server verbunden». Справка `--help` на de/ja выводится в UTF-8 без искажений (`loc_help_de.txt`, `loc_help_ja.txt`). На локализованной сборке повторно пройдены E2E harness (15/15) и UI-сценарии (15/15).
- **W1 (трей)**: запуск без аргументов — процесс работает без видимого окна, порт 47800 слушается, иконка в области уведомлений видна (синий микрофон с жёлтой точкой ожидания) — `tray_area.png`.
- **W2 (панель)**: `--show` открывает панель 400×748 логических px (700×1308 физических при 175 %) — `panel.png`, `ui_scenarios.log`.
- **W3 (переключатель сервера)**: выкл — порт 47800 не слушается, статус «Выключен», QR затемнён (`panel_server_off.png`); вкл — порт слушается, статус «Запущен на 0.0.0.0:47800».
- **W4 (QR)**: декодирование `panel.png` через ZXing.Net (`artifacts\windows\qrcheck`) даёт `micbridge://connect?ip=192.168.1.35&port=47800&v=1` (`qr_decode.txt`); после смены порта на 47802 QR в `panel_port_47802.png` декодируется как `...port=47802&v=1`.
- **W5 (рукопожатие и звук)**: harness независимо реализует протокол v1, записывает `Microphone (Steam Streaming Microphone)` через `WasapiCapture` (32-bit float, 48 кГц, 2 канала) в `audio_capture.wav`:
  - `HELLO_ACK`: `ok=true`, `virtualMic=Steam Streaming Microphone`, `name=DESKTOP-IAE9NQK`;
  - тон 440 Гц (125 кадров, амплитуда 0,5): RMS 0,3536, пик 0,5000, частота 440,3 Гц (по переходам через ноль), амплитуда Гёрцеля на 440 Гц 0,5000, на 660 Гц 0,0003, на 1000 Гц 0,0002;
  - после `STATE 0` (включая 25 кадров `AUDIO` с тоном 880 Гц, отправленных в mute) и после обрыва сокета — RMS 0,000000, пик 0,000000;
  - статусы панели при подключённом клиенте и включённом микрофоне — `panel_connected.png` (имя, «Микрофон включён», заполненный индикатор уровня).
  - Итог: 15 из 15 проверок harness пройдено (`e2e_result.json`, `e2e_log.txt`).
- **W6 (busy)**: второй клиент во время активной сессии получает `HELLO_ACK ok:false, error:"busy"`, соединение закрыто; первая сессия продолжает работать.
- **W7 (heartbeat)**: `PING` приходят через 2,00 / 4,00 / 6,00 с после `HELLO_ACK`; при ответах `PONG` сессия живёт (интервал 2,00 с, статус «подключён»); без `PONG` сервер через 6,01 с отправляет `ERROR timeout` и закрывает соединение; подключение без `HELLO` закрывается через 3,01 с; `HELLO` с `sampleRate=44100` → `HELLO_ACK unsupported_audio`; битый JSON → `ERROR bad_hello`; неверный magic → `ERROR protocol_error`.
- **W8 (повторное подключение)**: после обрыва новое `HELLO` → `ok:true`, тон 660 Гц проходит (RMS 0,3536, пик 0,5000, 660,7 Гц, Гёрцель 660 Гц 0,5001), после `STATE 0` — тишина (RMS 0,000000), `BYE` закрывает сессию.
- **W9 (потеря связи)**: резкое закрытие сокета (`LingerState`/RST) — сервер освобождает слот (следующее подключение успешно), буфер очищен (RMS 0,000000 после 0,9 с).
- **W10 (выход)**: клик по «Выход» — процесс завершён, порт свободен, в журнале «MicBridge завершён»; `ui_scenarios.log` — 15 из 15 проверок (включая смену порта 47800→47802→47800 с перезапуском сервера и обновлением QR и `settings.json`, отклонение порта 80 — `panel_port_error.png`, копирование `192.168.1.35:47800` в буфер, выпадающий список IP — `panel_ip_dropdown.png`, скрытие по Esc и по клику вне панели, завершение второго экземпляра).
- **W11 (ошибка бэкенда)**: проверено с `MICBRIDGE_SIMULATE_NO_MIC=1` (реальные устройства не отключались): сервер не стартует (порт 47800 не слушается), процесс жив, в панели красная ошибка «Виртуальный микрофон не найден. Установите Steam (компонент Steam Streaming Microphone) или VB-Audio Virtual Cable и перезапустите MicBridge.», QR затемнён «Сервер не запущен» — `panel_w11_no_mic.png`, `w11_no_mic_log.txt`.

## 12. Артефакты проверок (`artifacts/windows/`)

| Файл/папка | Содержимое |
|---|---|
| `panel.png` | панель в рабочем состоянии (ожидание, порт 47800, QR) |
| `loc_en.png`, `loc_ru.png`, `loc_es.png`, `loc_pt.png`, `loc_de.png`, `loc_fr.png`, `loc_it.png`, `loc_tr.png`, `loc_zh.png`, `loc_ja.png`, `loc_ko.png`, `loc_hi.png`, `loc_id.png` | панель в рабочем состоянии на каждом из 13 языков (`MICBRIDGE_LANG`) |
| `loc_system_default.png` | панель без переопределения языка (системный русский) |
| `loc_de_error.png`, `loc_hi_error.png` | состояние ошибки «виртуальный микрофон не найден» на de и hi (перенос длинного текста) |
| `loc_screenshots.log`, `loc_screenshots.json`, `loc_screenshots_stdout.txt`, `loc_screenshots.ps1` | прогон скриншотов по всем языкам: запуск, снимок, корректный выход, освобождение порта |
| `loc_server_messages.py`, `loc_server_messages_de.txt` | зонд сообщений сервера (`ERROR`/`HELLO_ACK.message`) и результат на немецком |
| `loc_help_de.txt`, `loc_help_ja.txt` | вывод `--help` на de и ja (UTF-8) |
| `panel_connected.png` | панель с подключённым клиентом и включённым микрофоном (шкала уровня) |
| `panel_server_off.png`, `panel_server_on.png` | панель с выключенным сервером (QR затемнён); снимок после повторного включения |
| `panel_port_error.png` | ошибка валидации порта (`80`) |
| `panel_port_47802.png` | панель после смены порта на 47802 (QR обновлён) |
| `panel_ip_dropdown.png`, `panel_copied.png` | раскрытый список IP; состояние «Скопировано» |
| `panel_w11_no_mic.png`, `w11_no_mic_log.txt` | сценарий недоступного виртуального микрофона (W11) |
| `tray_area.png` | область уведомлений с иконкой MicBridge (ожидание) |
| `e2e_log.txt`, `e2e_result.json`, `audio_capture.wav` | протокол, измерения и запись E2E-проверки |
| `ui_scenarios.log`, `ui_scenarios.json` | результаты UI-сценариев |
| `qr_decode.txt` | строка, декодированная из `panel.png` |
| `build_output.txt` | вывод `scripts\build-windows.ps1` (unit-тесты + публикация) |
| `unit_tests_output.txt` | вывод контрольного прогона `dotnet test` (196 из 196) |
| `harness/` | исходники и сборка `MicBridge.AudioHarness` (независимый TCP-клиент + захват виртуального микрофона) |
| `qrcheck/` | утилита декодирования QR со скриншота (ZXing.Net) |
| `capture_panel.ps1`, `capture_tray.ps1`, `ui_scenarios.ps1`, `ui_exit.ps1`, `loc_screenshots.ps1` | вспомогательные скрипты проверки и снимков |

## 13. Ограничения и особенности

- Проверка W11 выполнена через диагностический хук `MICBRIDGE_SIMULATE_NO_MIC=1`; физическое отключение/блокировка устройств Steam Streaming Microphone не выполнялась. Логика реального отказа `MMDeviceEnumerator`/`WasapiOut` покрыта той же веткой обработки исключений.
- Резервная пара VB-Audio Virtual Cable в коде поддержана, но на целевом ПК драйвер не установлен и вживую не проверялась.
- Восстановление бэкенда при пропаже устройства (watchdog) реализовано, но на реальном отключении устройства не воспроизводилось.
- Клик по иконке трея и наведение на неё в автоматических сценариях не эмулировались (иконка в трее подтверждена скриншотом `tray_area.png`, открытие/скрытие панели — через `--show`, Esc, клик вне панели и кнопку «Выход»); путь `NotifyIcon.MouseClick` использует ту же `ShowPanel()`/`HidePanel()`.
- Панель скрывается при любой деактивации окна (в т. ч. если фокус забирает другая программа) — это штатное поведение; на общем рабочем столе с другими активными окнами панель для скриншота показывается повторно через `MicBridge.exe --show`.
- Сжатый single-file exe при первом запуске распаковывает нативные библиотеки во временную папку (запуск занимает ~1–2 с).
- Одновременно поддерживается один клиент; при занятом порте сервер не стартует и показывает ошибку в панели; смена порта выполняется в панели.
- Уведомления balloon при подключении/отключении не показываются.
- Локализация: интерфейс и сообщения протокола следуют языку Windows-приложения (системная UI-культура или `MICBRIDGE_LANG`); отдельного переключателя в панели нет. Журнал и консольный вывод диагностики остаются на русском. `--help`/`--version` используют `AttachConsole` и UTF-8; в устаревшей консоли с растровым шрифтом не-ASCII символы могут отображаться как «?» (в Windows Terminal и при перенаправлении вывода — корректно). Автопереводы не используются; переводы статические, встроенные в exe.
- Без `MICBRIDGE_LANG` язык определяется системной UI-культурой на момент запуска; смена языка ОС подхватывается после перезапуска приложения.
- Сквозной тест с реальным Android-устройством/эмулятором в этот набор проверок не входит (см. `docs/testing.md`).
