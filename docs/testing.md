# Сборка и проверка MicBridge

Документ содержит актуальные команды сборки, матрицу проверок и фактические результаты последней проверки (версия **1.1.0**). Устаревшие результаты удаляются.

## 1. Окружение

- ОС: Windows, PowerShell.
- .NET SDK 8: в `PATH` стоит только SDK 6.0.428; полный .NET 8 SDK 8.0.426 находится в `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe` (скрипт `scripts\build-windows.ps1` ищет его автоматически; можно задать `DOTNET8_DOTNET`). Кэш NuGet и сеть NuGet/Maven доступны.
- JDK 21: `C:\Android\jdk21`.
- Android SDK: `C:\Android\Sdk` (платформа `android-35`, build-tools `35.0.0`), Gradle 8.9: `C:\Android\gradle-8.9\bin\gradle.bat`, ADB: `C:\adb\adb.exe`.
- Android-эмулятор `wp_test` (x86_64, Android 14) в проверках v1.1 **не запускался** по просьбе пользователя; он не входит в продукт и не нужен для работы.
- Виртуальные аудиоустройства: `Steam Streaming Microphone` (`Speakers (Steam Streaming Microphone)` → `Microphone (Steam Streaming Microphone)`), `Steam Streaming Speakers`. Устройство воспроизведения по умолчанию на ПК — `Mi TV (NVIDIA High Definition Audio)`; для стендового захвата звука ПК использовались виртуальные устройства через `MICBRIDGE_PC_AUDIO_DEVICE`, чтобы не выводить тестовый тон на физический выход.
- VB-Audio Virtual Cable в окружении не установлен.

## 2. Сборка

### Windows

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

Результат: `dist\windows\MicBridge.exe` — self-contained single-file win-x64, **66 280 773 байта**, SHA-256 `07B62282FD1A3F6B4138737EFFC908CBE8A4F5823A721ACE0741383971204DF6`. Скрипт запускает unit-тесты, затем публикацию; параметры `-SkipTests`, `-SkipPublish`, `-Configuration Release`. Перед пересборкой запущенный `MicBridge.exe` нужно закрыть (кнопка «Выход»): если экземпляр уже запущен из `dist\windows`, файл занят.

Ручная сборка (пример с найденным .NET 8 SDK):

```powershell
$dotnet = "$env:USERPROFILE\Solasta2RU\tools\dotnet8\dotnet.exe"
& $dotnet test windows\MicBridge.Tests\MicBridge.Tests.csproj -c Release
& $dotnet publish windows\MicBridge.Windows\MicBridge.Windows.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist\windows
```

### Android

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests
```

Результат: `dist\android\MicBridge.apk` — debug-сборка, **19 132 984 байта**, SHA-256 `70932CF2530C24E2AB28BD0074C7E582D78C84A6A1ED9F77FE085D6749CEF342`, `versionName 1.1.0`, `versionCode 2`, `minSdk 26`, `targetSdk 35`.

Ручная сборка:

```powershell
$env:JAVA_HOME='C:\Android\jdk21'; $env:ANDROID_HOME='C:\Android\Sdk'; $env:ANDROID_SDK_ROOT='C:\Android\Sdk'
& 'C:\Android\gradle-8.9\bin\gradle.bat' -p android testDebugUnitTest --no-daemon
& 'C:\Android\gradle-8.9\bin\gradle.bat' -p android assembleDebug --no-daemon
```

## 3. Автоматические тесты и стенды

| Что проверяется | Команда | Ожидаемый результат | Фактический результат |
|---|---|---|---|
| Windows: unit-тесты протокола (включая `pcAudio`), QR, IP, настроек, PCM, локализации (87 ключей × 13), публикация exe | `powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1` | все тесты пройдены, exe опубликован | **пройдено**: 242/242 (196 прежних + 46 новых: `PcAudioProtocolTests` 34, `LocalizationTests` +12), 0 падений; повторено оркестратором; `MicBridge.exe` 66 280 773 байта |
| Windows: E2E обратного звука | `artifacts\windows\pc_audio_harness\bin\Release\net8.0-windows\MicBridge.PcAudioHarness.exe --host 127.0.0.1 --port 47800 --out artifacts\windows` (сервер запущен с `MICBRIDGE_PC_AUDIO_DEVICE=Steam Streaming Microphone`, в это устройство играет тон 440 Гц) | `allPassed=true` | **пройдено**: 25/25 (`pc_audio_result.json`, `pc_audio_log.txt`, `pc_audio_received.wav`) |
| Windows: ошибка захвата звука ПК | harness с `--mode error` (сервер с `MICBRIDGE_PC_AUDIO_DEVICE=__nonexistent__`) | `SPEAKER_STATUS` с `pc_audio_unavailable`, без `PC_AUDIO` | **пройдено**: 6/6 (`pc_audio_error_result.json`, `pc_audio_error_log.txt`) |
| Windows: сценарий панели «Звук на телефон» | `powershell -ExecutionPolicy Bypass -File artifacts\windows\pc_audio_panel_scenario.ps1` | все проверки панели пройдены | **пройдено**: 7/7 (`pc_audio_panel_result.json`, `pc_audio_panel_scenario.log`, снимки `pc_audio_panel_*.png`) |
| Windows: регрессия микрофона и UI | `artifacts\windows\harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe --host 127.0.0.1 --port 47800 --out artifacts\windows`; `powershell -ExecutionPolicy Bypass -File artifacts\windows\ui_scenarios.ps1` | 15/15 и 15/15 | **пройдено**: `e2e_result.json` 15/15, `ui_scenarios.json` 15/15, QR в `qr_decode.txt` |
| Windows: локализация 13 языков и сообщений сервера | `powershell -ExecutionPolicy Bypass -File artifacts\windows\loc_screenshots.ps1`; `python artifacts\windows\loc_server_messages.py` | 13/13 без обрезаний | **пройдено**: `loc_screenshots.json` 13/13, `loc_<код>.png`, `loc_server_messages_de.txt`, `loc_help_de.txt`, `loc_help_ja.txt` |
| Windows: журнал переключений микрофона | `python artifacts\windows\mic_state_probe.py` | записи «включён/выключен» на `STATE 1/0` | **пройдено**: `mic_state_log.txt` |
| Android: unit-тесты протокола, QR, локализации, машины состояний «Звука ПК» | `scripts\build-android.ps1 -WithTests` | все тесты пройдены | **пройдено**: 71/71 (`ProtocolTest` 25, `QrParserTest` 17, `LocalizationTest` 13, `PcSpeakerStateTest` 16), 0 падений/ошибок |
| Android: полнота локализации | `powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1` | `RESULT: OK` | **пройдено**: 127 ключей × 14 файлов (en-база, 12 переводов, `zh-Hant`→en), 20 `.kt` без кириллицы, 0 неиспользуемых ключей; `artifacts/android/localization-verify.txt` |

## 4. Матрица ручной/интеграционной проверки

### 4.1. Windows

Подготовка: запустить `dist\windows\MicBridge.exe --show`; при запросе брандмауэра разрешить частные сети. Убедиться, что в меню выбран IP `192.168.1.35` (или актуальный LAN-IP), порт `47800`, QR отображается.

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| W1 | Запуск в трее | Запустить `MicBridge.exe` без аргументов | Нет главного окна; в трее иконка; порт слушается |
| W2 | Всплывающее меню | Клик по иконке в трее или `--show` | Панель со статусом, переключателем сервера, строкой «Звук на телефон», IP/портом, копированием, QR, «Выход» |
| W3 | Сервер вкл/выкл | Переключатель «Сервер» дважды | Порт перестаёт/начинает слушаться, статус меняется |
| W4 | QR-код | Декодировать QR со скриншота панели | `micbridge://connect?ip=<IP>&port=<порт>&v=1` |
| W5 | Микрофон: звук | Тестовый клиент: `HELLO` → `HELLO_ACK ok:true` → `STATE 1` → `AUDIO` тона 440 Гц → `STATE 0` → `BYE`; запись с `Microphone (Steam Streaming Microphone)` | Тон с амплитудой 0,5; после `STATE 0`/обрыва тишина |
| W6 | Занятый слот | Второй клиент шлёт `HELLO` | `HELLO_ACK ok:false, error:"busy"`, первая сессия жива |
| W7 | Heartbeat | Простой > 6 с; `PING` каждые 2 с | С `PONG` сессия жива; без `PONG` закрытие через ~6 с |
| W8 | Повторное подключение | После `BYE` подключиться снова | Новое рукопожатие и звук работают |
| W9 | Потеря связи | Резко закрыть сокет | Слот свободен, буфер очищен (тишина) |
| W10 | Выход | «Выход» в панели | Процесс завершён, порт свободен |
| W11 | Ошибка аудиобэкенда | `MICBRIDGE_SIMULATE_NO_MIC=1` (или нет пары устройств) | Сервер не стартует, в панели ошибка с подсказкой, процесс жив |
| W12 | «Звук на телефон» из панели | Подключить клиент с `features:["pcAudio"]`, включить тумблер в панели | Приходит `SPEAKER_STATUS enabled:true`, затем `PC_AUDIO` каждые 20 мс; повторное нажатие → `enabled:false`, кадры прекращаются |
| W13 | «Звук на телефон» с телефона | Клиент шлёт `SPEAKER 1` / `SPEAKER 0` | Тумблер и статус в панели синхронизируются; `PC_AUDIO` идёт только при `enabled:true` |
| W14 | Захват системного звука (реальный) | Запустить без `MICBRIDGE_PC_AUDIO_DEVICE`, включить звук на ПК и «Звук на телефон» | На телефоне слышен системный звук ПК; при тишине — нулевые кадры |
| W15 | Ошибка захвата | Нет устройства воспроизведения или сбой loopback | `SPEAKER_STATUS enabled:false, error:"pc_audio_unavailable"` + сообщение; нет `PC_AUDIO`; режим выключен, приложение живо |
| W16 | Старый клиент | `HELLO` без `features` | `HELLO_ACK` без `features`, кадры 9–11 не приходят; `SPEAKER` → `ERROR unsupported_feature` |

### 4.2. Android (реальный телефон; эмулятор не используется)

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| A1 | Установка и запуск | `adb install -r dist\android\MicBridge.apk` или вручную | Экран подключения, версия 1.1.0, нет краша |
| A2 | Валидация полей | Пустой IP, порт `0`/`99999` | Понятная ошибка, подключение не стартует |
| A3 | Разрешения | Отказ в `RECORD_AUDIO` / `CAMERA` / `POST_NOTIFICATIONS` | Микрофон/камера — сообщение; отказ в уведомлениях не блокирует подключение |
| A4 | Ошибка подключения | Неверный порт/недоступный IP | Сообщение через ~5 с, без краша |
| A5 | Сканер QR | Нажать «Сканировать QR-код», навести на QR из панели Windows | IP/порт подставляются в поля; при отказе в камере — сообщение |
| A6 | Парсинг QR | Unit-тесты `QrParserTest` | Корректные строки дают IP/порт, невалидные отклоняются |
| A7 | Подключение к Windows 1.1.0 | LAN-IP/порт вручную или QR | Экран «Подключено», в шапке имя ПК, в Windows статус «Подключён» |
| A8 | Три страницы и свайп | Свайп влево/вправо или вкладки | Переключаются «Push-to-talk», «Микрофон», «Звук ПК»; индикатор из трёх точек; всё помещается без вертикального скролла |
| A9 | Push-to-talk | Удерживать кнопку, слегка двигая пальцем | Пока палец на кнопке, микрофон не выключается и страница не перелистывается; в Windows идут `STATE 1` и `AUDIO`; после отпускания `STATE 0`, в виртуальном микрофоне тишина |
| A10 | Микрофон-переключатель | Нажать кнопку на странице «Микрофон» дважды | `STATE 1` без удержания, затем `STATE 0` |
| A11 | Сброс микрофона при смене страницы | Включить микрофон и свайпнуть на другую страницу | Микрофон выключается (`STATE 0`) |
| A12 | Отключение | «Отключиться», «Назад» или действие в уведомлении | `STATE 0`/`SPEAKER 0` при необходимости, `BYE`; возврат на экран подключения, IP/порт сохранены; сервер освобождает слот |
| A13 | Обрыв со стороны сервера | Остановить сервер/закрыть Windows-приложение | Возврат на экран подключения с сообщением, без краша; аудио останавливается |
| A14 | Фон/экран | Свернуть приложение, открыть другое, выключить экран при активной сессии | Сессия и микрофон продолжают работать; в уведомлении статус «Подключено: <ПК>»; при возврате — экран «Подключено» с тем же состоянием |
| A15 | Уведомление notice | Потянуть шторку, нажать «Отключиться» | Сессия завершена, сервис остановлен, уведомление исчезло, экран подключения |
| A16 | «Звук ПК» с телефона | Страница «Звук ПК» → большая кнопка | `SPEAKER 1` → `SPEAKER_STATUS enabled:true` → звук ПК воспроизводится; кнопка и чип «Звук ПК вкл» активны; повторное нажатие выключает |
| A17 | «Звук ПК» из панели Windows | Включить тумблер «Звук на телефон» в панели при открытой странице «Звук ПК» | Телефон начинает воспроизводить звук, кнопка/чип обновляются |
| A18 | Независимость режимов | Включить «Звук ПК», перелистнуть на «Микрофон»/«Push-to-talk» | Звук ПК продолжает играть, чип в шапке виден; микрофон выключен при смене страницы; при уходе в фон оба режима продолжаются |
| A19 | Ошибка звука ПК | Сервер с недоступным устройством захвата | Кнопка возвращается в «выкл», показывается локализованная ошибка, приложение живо |
| A20 | Старый Windows-сервер | Подключиться к серверу без `pcAudio` | Страница «Звук ПК» показывает «не поддерживается», кнопка неактивна, краша нет |
| A21 | Свайп задачи из недавних | Убрать приложение из списка недавних | Сервис и сессия продолжают работать (уведомление остаётся) до отключения/ошибки; при повторном открытии — экран «Подключено» |
| A22 | Локализованные экраны | Сменить язык системы на поддерживаемый и на неподдерживаемый | Интерфейс на языке системы, иначе английский; тексты не обрезаны; `zh-Hant` → английский |

## 5. Известные ограничения проверок

- **Android-устройство**: эмулятор в v1.1 не запускался. Не проверялись вживую: воспроизведение `AudioTrack` и маршрутизация/задержка звука ПК, работа foreground service в фоне и при выключенном экране на Android 13/14, уведомление и его действие, отказ `POST_NOTIFICATIONS`, `onTaskRemoved`, три страницы/вкладки в 13 языках, защита PTT от свайпа, реальный обмен `pcAudio` с Windows-сервером.
- **Реальный телефон**: пользователь проверял Android 1.0.0 с Windows 1.1.0 — совместимость подтверждена журналом (подключение, `BYE`, записи «Микрофон телефона включён/выключен»). После установки Android 1.1.0 нужна повторная проверка по матрице 4.2.
- **Захват звука ПК**: стендовая E2E-проверка выполнена на виртуальном устройстве `Steam Streaming Microphone` (через `MICBRIDGE_PC_AUDIO_DEVICE`), чтобы не выводить тон на физический выход; ветка выбора устройства по умолчанию и форматы, отличные от 48 кГц / 2 канала / float32, в E2E не проверялись (преобразование покрыто кодом и unit-тестами).
- **Видео/веб-камера**: не входит в 1.1.0 (план v2).
- **Окружение**: VB-Audio Virtual Cable и физическое отключение аудиоустройств не проверялись; ручной клик по иконке трея автоматизированно не эмулировался (использовались `--show`, второй экземпляр, Esc/клик вне панели, кнопка «Выход»); изменение громкости/Mute виртуального микрофона затрагивает системные настройки `Steam Streaming Microphone`.
- **Ограничения продукта**: нет шифрования/аутентификации; один клиент; «Звук ПК» захватывает устройство по умолчанию; при одновременном микрофоне и звуке ПК возможна акустическая обратная связь (используйте наушники).

## 6. Фактические результаты последней проверки (v1.1.0)

### Windows

- Сборка: `scripts\build-windows.ps1` — **успешно**; **242/242** unit-теста (0 падений/пропусков; 196 прежних + 46 новых: `PcAudioProtocolTests` 34, локализация +12). `dist\windows\MicBridge.exe` — 66 280 773 байта, SHA-256 `07B62282FD1A3F6B4138737EFFC908CBE8A4F5823A721ACE0741383971204DF6`, `--version` → `MicBridge 1.1.0`. Повторено оркестратором. Выводы — `artifacts/windows/build_output.txt`, `unit_tests_output.txt`.
- Локализация Windows: 87 ключей в 13 встроенных словарях (`Strings.{En,Ru,Es,Pt,De,Fr,It,Tr,Zh,Ja,Ko,Hi,Id}.cs`), новые ключи для строки «Звук на телефон», статусов и ошибок захвата. `loc_screenshots.ps1` — **13/13** актуальных снимков панели 700×1420 без обрезаний (`loc_<код>.png`, `loc_screenshots.json`), проверены en/ru/de/fr/hi/id/ja и др.; `loc_server_messages_de.txt` перегенерирован для 1.1.0; `--help` de/ja — UTF-8.
- **E2E `pcAudio` (25/25, `pc_audio_result.json`, `pc_audio_log.txt`, `pc_audio_received.wav`)**:
  - `HELLO_ACK ok=true, version=1.1.0, features=["pcAudio"]`; `SPEAKER 1` → `SPEAKER_STATUS {"enabled":true}` → `PC_AUDIO` (первый `PC_AUDIO` только после статуса); повторный `SPEAKER 1` идемпотентен;
  - захват `Steam Streaming Microphone`, тон 440 Гц (амплитуда 0,5) в устройстве: 298 кадров `PC_AUDIO` ровно по 1920 байт; интервал **20,00 мс**, максимальный 21,2 мс, 0 пауз > 50 мс;
  - тон: **RMS 0,3536, пик 0,5000, частота 439,5 Гц, амплитуда Гёрцеля 440 Гц = 0,5000** (660 Гц = 0,0004, 1000 Гц = 0,0001), 0 выпадений; тишина до/после тона — 40/63 нулевых кадра, пик 0,000000;
  - `SPEAKER 0` → `SPEAKER_STATUS {"enabled":false}`, после статуса `PC_AUDIO` = 0; повторное включение — 36 кадров, затем снова выключение; `PING` 4 шт. (2,00/2,00/2,01 с) при активном потоке; единый `Seq` сервера 0…306;
  - совместимость: старый клиент без `features` → ACK без `features`, кадры только `PING` (5), `SPEAKER` → `ERROR unsupported_feature`; неизвестные `features` → ACK `features:[]`, `SPEAKER` → `unsupported_feature`; кривой тип `features` → `ERROR bad_hello`; кривой `SPEAKER` → `ERROR protocol_error`.
- **Ошибка захвата (6/6, `pc_audio_error_result.json`, `pc_audio_error_log.txt`)**: при `MICBRIDGE_PC_AUDIO_DEVICE=__nonexistent__` — `SPEAKER_STATUS {"enabled":false,"error":"pc_audio_unavailable","message":...}` (262 байта, локализованный текст), `PC_AUDIO` = 0, повтор и `SPEAKER 0` корректны.
- **Панель (7/7, `pc_audio_panel_result.json`, `pc_audio_panel_scenario.log`)**: клик по тумблеру → `enabled:true` и 91 кадр `PC_AUDIO`; повторный клик → `enabled:false`, 0 кадров; `SPEAKER 1/0` от клиента синхронизируют тумблер/статус (343 кадра до выключения, после `enabled:false` — 0); состояние «Недоступно для этого телефона» (`pc_audio_panel_unsupported.png`) и ошибка захвата (`pc_audio_panel_error.png`); выход и освобождение порта. Снимки состояний: `pc_audio_panel_off.png`, `pc_audio_panel_on.png`, `pc_audio_panel_phone_on.png`.
- **Регрессия**: E2E микрофона **15/15** (440 Гц RMS 0,3535/пик 0,5000; 660 Гц RMS 0,3536/пик 0,5000; тишина 0,000000), UI-сценарии **15/15** (новая базовая панель 700×1420, ошибка порта 700×1448, QR `micbridge://connect?ip=192.168.1.35&port=47800&v=1`), W11 обновлён.
- **Журнал микрофона**: `mic_state_probe.py` подтвердил записи «Микрофон телефона включён/выключен (клиент …)» на переходах `STATE 1/0`, без спама на повторных `STATE`, и «сессия завершена» при обрыве/остановке (`mic_state_log.txt`). В реальном журнале при работе с телефоном видны только переходы, инициированные телефонами (старый Android 1.0.0 присылал `STATE 1/0` при нажатиях).

### Android

- Сборка: `scripts\build-android.ps1 -WithTests` — **успешно**; **71/71** unit-тест (`ProtocolTest` 25, `QrParserTest` 17, `LocalizationTest` 13, `PcSpeakerStateTest` 16), 0 падений/ошибок; APK `dist\android\MicBridge.apk` — 19 132 984 байта, SHA-256 `70932CF2530C24E2AB28BD0074C7E582D78C84A6A1ED9F77FE085D6749CEF342`. Повторено оркестратором.
- Локализация Android: **127 ключей × 14 файлов** (en-база, 12 переводов, `zh-Hant`→en); `scripts\verify-android-localization.ps1` — `RESULT: OK`; 20 `.kt` без кириллицы, 127 ссылок `R.string`, 0 неиспользуемых; `aapt2 dump resources` подтверждает локали и сервис; `artifacts/android/localization-verify.txt`.
- Реализовано и покрыто unit-тестами: протокол `pcAudio` (типы 9–11, `features`, размеры payload, ошибки), машина состояний `PcSpeakerMachine` (pending, ответы, таймаут 3 с, включение из панели Windows, ошибка плеера), локализация, протокол/QR прежних версий.
- Не проверялось на устройстве/эмуляторе: всё, перечисленное в разделе 5 (AudioTrack, сервис, уведомление, 3 страницы, PTT-жест, реальный обмен с Windows 1.1.0).

### Итог

- Готовы к установке и проверке: `dist\windows\MicBridge.exe` (1.1.0) и `dist\android\MicBridge.apk` (1.1.0).
- Автоматически/стендово подтверждено: Windows — 242 unit-теста, E2E микрофона 15/15, E2E `pcAudio` 25/25, ошибки 6/6, панель 7/7, UI 15/15, локализация 13/13; Android — 71 unit-тест, локализация 127×14, сборка APK.
- Требует проверки на реальном телефоне: установка Android 1.1.0, сквозная работа с Windows 1.1.0 (A7–A22), особенно фоновая работа/уведомление, удержание PTT, «Звук ПК» и вёрстка трёх страниц.
