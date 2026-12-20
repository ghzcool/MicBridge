# Сборка и проверка MicBridge

Документ содержит актуальные команды сборки, матрицу проверок и фактические результаты последней проверки (версия **2.0.0**). Устаревшие результаты удаляются.

## 1. Окружение

- ОС: Windows 11 Enterprise 22000, x64, PowerShell; пользователь — не администратор, установка/настройка драйвера и COM-регистрация камеры выполняются через UAC.
- .NET SDK 8: в `PATH` только SDK 6.0.428; полный .NET 8 SDK 8.0.426 — `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe` (скрипты ищут автоматически; можно задать `DOTNET8_DOTNET`). NuGet/Maven доступны.
- .NET SDK 10: `%USERPROFILE%\dotnet10\dotnet.exe` (скрипт `build-vcam.ps1` также проверяет `DOTNET10_DOTNET` и temp-копию `artifacts`-окружения; при необходимости копирует SDK в `%USERPROFILE%\dotnet10`).
- JDK 21: `C:\Android\jdk21`; Android SDK: `C:\Android\Sdk` (platform `android-35`, build-tools `35.0.0`), Gradle 8.9, ADB `C:\adb\adb.exe`. Android-эмулятор в проверках v1.1–v2.0 **не запускался** по просьбе пользователя.
- Аудиоустройства на момент проверки v2.0.0:
  - установлен **MicBridge Virtual Microphone** (UnitraMic v0.1.0): `ROOT\VIRTUALAUDIODRIVER\0000`, служба `VirtualAudioDriver`, OEM-пакет `C:\Windows\INF\oem199.inf`; endpoints `Speakers (Unitra Virtual Audio Cable)` (render) и `Microphone Array (Unitra Virtual Audio Cable)` (capture);
  - **default playback** — `Mi TV (NVIDIA High Definition Audio)` (физическое; guard не даёт ему стать `Speakers (Unitra Virtual Audio Cable)`); **default capture** — `Microphone Array (Unitra Virtual Audio Cable)`;
  - также присутствуют Steam Streaming Microphone/Speakers (только fallback); VB-Cable не установлен.
- Виртуальная камера на момент проверки v2.0.0:
  - `MicBridge.Setup.exe` 2.0.0 установил и зарегистрировал `MicBridge.VCam.Source.dll`: файл `%ProgramFiles%\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll` (SHA-256 совпадает с pin), ключ `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` (путь к DLL, `ThreadingModel=Both`);
  - доступ к камере Windows включён: `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam = Allow` (при `Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` `E_ACCESSDENIED` — проверено на эталонном sample; для работы MicBridge доступ должен быть разрешён пользователем в Настройки → Конфиденциальность → Камера).

## 2. Сборка

### Media source виртуальной камеры

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1
```

Скрипт ищет .NET 10 SDK в порядке `DOTNET10_DOTNET` → `%USERPROFILE%\dotnet10\dotnet.exe` → temp-копия; при наличии temp-копии и отсутствии `%USERPROFILE%\dotnet10` копирует SDK туда. Публикация: `dotnet publish vcam\MicBridge.VCam.Source\MicBridge.VCam.Source.csproj -c Release -r win-x64 -p:Platform=x64` (self-contained NativeAOT DLL, `StackTraceSupport=false`, `DebugType=none`). Результат: `dist\vcam\MicBridge.VCam.Source.dll` — **4 344 832 байта**, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`, FileVersion `2.0.0.0`, CLSID `{637020d5-4c0c-458f-a398-da7cfd406771}`. Логи и сводка — `artifacts\vcam\` (`publish.log`, `test-build.log`, `test-rgb32.log`, `test-nv12.log`, `dll-check.txt`, `sha256.txt`, `build-summary.txt`, `build-run.log`). Параметры скрипта: `-SkipTests`, `-SkipPublish`, `-Configuration Release`, `-OutDir <каталог>`.

### Windows-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

Результат: `dist\windows\MicBridge.exe` — self-contained single-file win-x64, **66 339 578 байт**, SHA-256 `3F91CAB3F37BD67E61EC674674537C7DAD6492E008A0EB2D6DB17CB26E21B395`, `--version` → `MicBridge 2.0.0`. Параметры: `-SkipTests`, `-SkipPublish`, `-Configuration Release`, `-OutDir <путь>` (удобно, если `dist\windows\MicBridge.exe` занят запущенным экземпляром). Перед публикацией в `dist\windows` запущенный `MicBridge.exe` нужно закрыть.

### Установщик (виртуальный микрофон + COM камеры)

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

Скрипт до сборки проверяет `dist\vcam\MicBridge.VCam.Source.dll` и её SHA-256 (при отсутствии/несовпадении — ошибка со ссылкой на `scripts\build-vcam.ps1`), копирует DLL в `installer\MicBridge.Setup\Resources\`, запускает 152 unit-теста, публикует в `artifacts\installer\publish\`, проверяет FileVersion `2.0.0.0` и манифест (`requireAdministrator`/`PerMonitorV2`/`supportedOS`) и копирует только `MicBridge.Setup.exe`, не трогая `MicBridge.exe`. Результат: `dist\windows\MicBridge.Setup.exe` — self-contained single-file win-x64, **68 075 135 байт**, SHA-256 `8162728CE36C2B1423303EC109DE03DA518DB8FCDE8456740E662D02F737947D`, FileVersion `2.0.0.0`.

### Android-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Результат: `dist\android\MicBridge.apk` — debug-сборка 2.0.0 (`versionCode 4`, `versionName 2.0.0`), **19 300 330 байт**, SHA-256 `D8162DA2BAC43CF2CF73445AA563922CC09B4E9FE9E6759E2343352209794C72`. Ручная сборка: `gradle -p android testDebugUnitTest` / `assembleDebug` с `JAVA_HOME=C:\Android\jdk21`, `ANDROID_HOME=C:\Android\Sdk`.

## 3. Автоматические тесты и стенды

| Что проверяется | Команда | Ожидаемый результат | Фактический результат |
|---|---|---|---|
| Windows: unit-тесты (протокол+`pcAudio`, видео MBV1, JPEG/разделяемая память, `VirtualCameraHost`, QR, IP, PCM, настройки, локализация 112×13, выбор пары микрофона, `DefaultPlaybackGuard`/селектор, апдейтер), публикация exe | `powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1` | все тесты пройдены | **пройдено**: **431/431** (включая `DefaultPlaybackGuardTests` 36, `UpdateTests` 56, `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 5, `VirtualCameraHostTests` 12, `LocalizationTests` 81 для 112 ключей ×13), 0 падений; `MicBridge.exe` 66 339 578 байт, хэш совпал; `--version` → `MicBridge 2.0.0` |
| Windows: mock-проверка видеосервера MBV1 и разделяемой памяти | `artifacts\windows\video_harness\bin\Release\net8.0-windows\MicBridge.VideoHarness.exe --host 127.0.0.1 --audio-port 47810 --section "Local\MicBridge.VCAM.Harness.<id>" --out artifacts\windows --result video_server_result.json --log video_server_log.txt --jpeg video_test_frame.jpg --published-png video_server_published.png` (сервер с `MICBRIDGE_VCAM_SECTION=Local\...`) | 9/9 | **пройдено**: 9/9 (`video_server_result.json`): `unsupported_video`, `not_connected`, аудио-ACK `features:["pcAudio","video"]`/`videoPort:47811`, видео-ACK `ok:true` (`mjpeg`, 1280×720, 15 fps), `busy` на второе видео, `PING` после кадра, публикация кадра в разделяемую память (`activeSlot=0`, `seq=2`, `alphaBad=0`, ненулевых байт 921 474, SHA-256 `409ac968…`), аудио живо после видео-`BYE`, `BYE` аудио закрывает видео |
| Windows: реальный E2E микрофона через UnitraMic | `artifacts\windows\harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe --host 127.0.0.1 --port 47804 --capture "Microphone Array (Unitra Virtual Audio Cable)" --tag unitra --out artifacts\windows` | 15/15 | **пройдено**: 15/15 (`version=2.0.0`, `virtualMic=MicBridge Virtual Microphone`, тон 440 Гц RMS 0,3536/пик 0,5000/440,1 Гц, Гёрцель 440=0,5000, тишина RMS 0,000010, после переподключения 660 Гц; `e2e_unitra_result.json`) |
| Windows: E2E `pcAudio` (позитивный, env-override) и ошибка захвата | `MicBridge.PcAudioHarness.exe --mode main --host 127.0.0.1 --port 47803 --device "Steam Streaming Microphone" --out artifacts\windows`; `--mode error ...` | 25/25 и 6/6 | **пройдено**: 25/25 (300 кадров, интервал 20,00 мс, RMS 0,3536/пик 0,5000/440,2 Гц, ACK `version=2.0.0`), 6/6 (`pc_audio_result.json`, `pc_audio_error_result.json`) |
| Windows: панель, UI, локализация | `artifacts\windows\pc_audio_panel_scenario.ps1`, `ui_scenarios.ps1`, `loc_screenshots.ps1` (изолированные порты/настройки) | 7/7, 15/15, 13/13 | **пройдено**: панель 7/7 (700×1635), UI 15/15 (порт 47808, QR декодирован), локализация 13/13 (112 ключей ×13, порт 47809; ошибки de 700×1719 / hi 700×1691 без обрезаний); см. примечание о ручных кликах ниже |
| Windows: реальная проверка обновлений | `dist\windows\MicBridge.exe --check-updates` | запрос к GitHub API, корректный вердикт | **пройдено**: `MicBridge 2.0.0: Установлена последняя версия` (`artifacts/windows/update_check_real.txt`); фактическая загрузка/замена exe на новом релизе не выполнялась (unit-тесты `UpdateTests` 56 покрывают download/SHA-256/mismatch/forbidden URL/скрипт) |
| Windows: статус камеры без регистрации COM | `dist\windows\MicBridge.exe --vcam-status` до запуска Setup 2.0.0 | `NeedsSetup`, код 1 | **пройдено** (этап до живой установки): код 1, `Виртуальная камера: Недоступна (запустите MicBridge.Setup.exe) [NeedsSetup, 0x80040154]` (`vcam_status_unregistered.txt`); после Setup 2.0.0 — `Available, 0x00000000`, код 0 |
| Media source: unit-тесты разделяемой памяти + COM smoke без регистрации (RGB32 и NV12) | `powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1` | `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32/NV12 | **пройдено**: обоих форматов (`test-rgb32.log`, `test-nv12.log`, `build-summary.txt`); DLL зависит только от системных библиотек, абсолютных путей нет (`dll-check.txt`) |
| Установщик: unit-тесты (ресурсы/SHA-256, подпись, CLI, локализация, статус/конфликт, guard default playback, 22 теста виртуальной камеры, версия 2.0.0) | `powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1` | 152/152 | **пройдено**: 152/152, 0 падений; `MicBridge.Setup.exe` 68 075 135 байт |
| Установщик: живая установка/удаление/переустановка с UAC (драйвер + камера + guard) | `MicBridge.Setup.exe --install --silent`, `--status --json`, `--uninstall --silent`, повторный `--install --silent` | коды 0/1 по таблице; DLL и CLSID установлены/удалены; default playback физический | **пройдено** (`artifacts/vcam/install_cycle.log`, `status1.out.txt`, `status_after_uninstall.out.txt`, `install2.out.txt`, `status2.out.txt`): установка 2.0.0 → 0, DLL в `%ProgramFiles%\MicBridge\VirtualCamera\` с SHA-256 pin, ключ CLSID с путём и `ThreadingModel=Both`; `--uninstall --silent` → 0, DLL и ключ удалены, `--status --json` → 1, `installed:false`, `virtualCameraStatus:"NotFound"`; повторный `--install --silent` → 0, DLL/CLSID восстановлены, `--status --json` → 0, `installed:true`, `virtualCameraStatus:"Installed"`, endpoints активны, default playback `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); аудио E2E после переустановки 15/15 (`e2e_unitra_after_reinstall_result.json`) |
| Установщик: живой guard default playback | default принудительно `Speakers (Unitra Virtual Audio Cable)`; `MicBridge.Setup.exe --install --silent`; проверить default | код 0, default снова физический | **пройдено**: exit 0; в журнале `Default playback guard: ... decision=SwitchToPhysical, target='Mi TV (NVIDIA High Definition Audio)'`; все роли `hr=0`; default `Mi TV`, `verified=True` |
| Живая виртуальная камера (Windows 11 22000 x64) | `MicBridge.exe --vcam-status`; перечисление WinRT/MF; headless `MediaCapture` + `MediaFrameReader`; mock-клиент `vidsend`; `artifacts\vcam\live_result.json` | `Available`; 1 устройство; заглушка → кадр → заглушка | **пройдено**: `Available, 0x00000000` (exit 0); WinRT `MediaFrameSourceGroup` 1, `MFEnumDeviceSources` 1, имя `MicBridge Virtual Camera (Windows Virtual Camera)`; `ffmpeg -list_devices true -f dshow` перечисляет, но DirectShow-захват не поддерживается; `live_placeholder.png` (1280×720, SHA-256 `0B8AABD8…`), с mock-клиентом `live_frame.png` (`8E51EB16…`), после `BYE`/таймаута `live_after.png` совпадает с заглушкой; после выхода `MicBridge.exe` камера исчезает |
| Android: unit-тесты (протокол, видео MBV1, YUV→NV21, QR, локализация, «Звук ПК», апдейтер) | `scripts\build-android.ps1 -WithTests` | 117/117 | **пройдено**: 117/117 (`ProtocolTest` 26, `QrParserTest` 17, `LocalizationTest` 15, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19, `VideoProtocolTest` 14, `VideoStateTest` 6, `YuvConverterTest` 4), 0 падений; APK 2.0.0 |
| Android: полнота локализации | `scripts\verify-android-localization.ps1` | `RESULT: OK` | **пройдено**: 171 ключ × 14 файлов, 30 `.kt` без кириллицы, 0 неиспользуемых (`artifacts/android/localization-verify.txt`) |

## 4. Матрица ручной/интеграционной проверки

### 4.1. Windows

Подготовка: `MicBridge.Setup.exe` 2.0.0 → UAC → «Установить»; при необходимости разрешить доступ к камере в Windows; запустить `MicBridge.exe --show`; разрешить частные сети. В панели — `MicBridge Virtual Microphone` / `Microphone Array (Unitra Virtual Audio Cable)`, строка «Виртуальная камера», IP `192.168.1.35` (или актуальный), порт `47800`.

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| W1 | Запуск в трее | Запустить `MicBridge.exe` без аргументов | Нет главного окна; иконка в трее; порты 47800/47801 слушаются |
| W2 | Панель | Клик по иконке или `--show` | Статус, сервер, «Звук на телефон», микрофон, «Виртуальная камера», «Обновления», QR, «Выход» |
| W3 | Сервер вкл/выкл | Переключатель «Сервер» дважды | Порт перестаёт/начинает слушаться; видео-порт следует за аудиопортом |
| W4 | QR-код | Декодировать QR со скриншота | `micbridge://connect?ip=<IP>&port=<порт>&v=1` |
| W5 | Микрофон через свой драйвер | TCP-клиент: `HELLO` → `STATE 1` → `AUDIO` 440 Гц → `STATE 0` → `BYE`; запись с `Microphone Array (Unitra Virtual Audio Cable)` | В журнале выбран `MicBridge Virtual Microphone`; тон ~0,5; после `STATE 0` тишина |
| W6 | Занятый слот | Второй клиент шлёт `HELLO` | `busy`, первая сессия жива |
| W7 | Heartbeat | Простой > 6 с | `PING` каждые 2 с; без `PONG` закрытие через ~6 с |
| W8 | Повторное подключение | После `BYE` подключиться снова | Тон 660 Гц проходит, затем тишина |
| W9 | Потеря связи | Резко закрыть сокет | Слот свободен, в виртуальном микрофоне тишина |
| W10 | Выход | «Выход» в панели | Процесс завершён, порты свободны, камера исчезла из списка устройств |
| W11 | Ошибка аудиобэкенда | `MICBRIDGE_SIMULATE_NO_MIC=1` | Сервер не стартует, ошибка с подсказкой установить `MicBridge.Setup.exe`/Steam/VB-Cable |
| W12 | Fallback без своего драйвера | ПК без UnitraMic, но со Steam/VB-Cable | Выбирается Steam или VB-Cable (unit-тесты; вживую проверен Steam-fallback) |
| W13 | «Звук на телефон» из панели/с телефона | Тумблер в панели, `SPEAKER 1/0` | `SPEAKER_STATUS`, `PC_AUDIO` только при `enabled:true`, синхронизация |
| W14 | Ошибка захвата звука ПК | Нет устройства воспроизведения/сбой loopback | `pc_audio_unavailable`, режим выключен |
| W15 | **Эхо: микрофон + «Звук ПК»** | Включить телефонный микрофон (PTT/переключатель) и «Звук ПК»; говорить в телефон; слушать телефон | Голос не возвращается на телефон через «Звук ПК»; default playback в Windows — физическое устройство |
| W16 | Установка микрофона и камеры | `MicBridge.Setup.exe` → UAC → «Установить» | Устройства Unitra появились, статус «Установлен»; в `--status --json` `virtualCameraStatus:"Installed"`; default playback не Unitra |
| W17 | Удаление/повторная установка | `--uninstall --silent`, затем `--install --silent` | 0 и 0; устройства/пакет, DLL камеры и ключ CLSID исчезли и появились; default playback физический |
| W18 | Конфликт HWID | Чужой драйвер на `ROOT\VirtualAudioDriver` | Код 20, ничего не меняется (unit-тесты; вживую не воспроизводилось) |
| W19 | Проверка обновлений | Кнопка «Проверить обновления» / `--check-updates` | При наличии новой версии — «Доступно обновление vX.Y.Z»; при актуальной — «Установлена последняя версия»; при ошибке сети — сообщение |
| W20 | Установка обновления Windows | На релизе новее 2.0.0 нажать «Установить» | Загрузка с прогрессом, SHA-256 совпадает, приложение закрывается, helper заменяет exe/Setup, запускается новая версия; при недоступной записи — ошибка и «Открыть релиз» |
| W21 | Обновление 1.3.0 → 2.0.0 | Установить 1.3.0, обновить до 2.0.0, один раз запустить `MicBridge.Setup.exe` 2.0.0 (UAC) | exe/Setup заменены; после Setup камера зарегистрирована; `--vcam-status` → `Available` |
| W22 | Статус и перечисление камеры | `MicBridge.exe --vcam-status`; `Windows Camera`/Zoom/Discord/OBS/браузер | `Available, 0x00000000`; `MicBridge Virtual Camera` в списке устройств, пока запущен `MicBridge.exe` |
| W23 | Заглушка камеры | Запустить `MicBridge.exe` без телефона/видео; открыть камеру в приложении | Тёмный кадр с надписями `MicBridge Virtual Camera` / `Waiting for phone...` |
| W24 | Видео с телефона | Android 2.0.0: «Камера» → «Включить камеру»; открыть `MicBridge Virtual Camera` на ПК | В панели «Видео с телефона»; в приложении ПК — изображение с фронтальной камеры; после выключения/ухода с экрана/фона телефона — заглушка |
| W25 | Доступ к камере запрещён | Windows: Настройки → Конфиденциальность → Камера → запретить доступ | `--vcam-status`/панель — «Недоступна», `E_ACCESSDENIED`; аудио и «Звук ПК» работают; после разрешения — камера доступна |
| W26 | Видео без аудиосессии/второй клиент | Видео-подключение без аудио; второй видео-клиент | `not_connected` / `busy`; аудио не затронуто |

### 4.2. Android (реальный телефон; эмулятор не используется)

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| A1 | Установка и запуск | Установить APK 2.0.0 | Экран подключения, версия 2.0.0, нет краша |
| A2 | Валидация полей | Пустой IP, порт `0`/`99999` | Понятная ошибка |
| A3 | Разрешения | Отказ в `RECORD_AUDIO` / `CAMERA` / `POST_NOTIFICATIONS` | Сообщения; отказ в уведомлениях не блокирует подключение; отказ в камере — камера не запускается |
| A4 | Ошибка подключения | Неверный порт/IP | Сообщение через ~5 с, без краша |
| A5 | Сканер QR | Навести на QR из панели Windows | IP/порт подставлены |
| A6 | Парсинг QR | Unit-тесты | Корректные строки дают IP/порт |
| A7 | Подключение к Windows 2.0.0 | LAN-IP/порт или QR | «Подключено», имя ПК, статус в Windows; `HELLO_ACK` с `features:["pcAudio","video"]` и `videoPort` |
| A8 | Три страницы и свайп | Свайп/вкладки | PTT, Микрофон, Звук ПК; без вертикального скролла |
| A9 | Push-to-talk | Удерживать, слегка двигая пальцем | Микрофон не выключается, страница не листается; `STATE 1`/`AUDIO`; после отпускания `STATE 0`, тишина |
| A10 | Микрофон-переключатель | Два нажатия | `STATE 1`, затем `STATE 0` |
| A11 | Сброс микрофона при смене страницы | Включить и свайпнуть | `STATE 0` |
| A12 | Отключение | «Отключиться»/«Назад»/уведомление | `BYE`, возврат на экран подключения |
| A13 | Обрыв со стороны сервера | Закрыть Windows-приложение | Возврат на экран подключения с сообщением; видео останавливается |
| A14 | Фон/экран | Свернуть/выключить экран при активной сессии | Аудиосессия и микрофон работают, уведомление «Подключено: <ПК>»; камера/видео останавливаются |
| A15 | Уведомление | «Отключиться» в уведомлении | Сессия и сервис остановлены, уведомление исчезло |
| A16 | «Звук ПК» с телефона | Страница «Звук ПК» → кнопка | `SPEAKER 1` → звук ПК играет; повторное нажатие выключает |
| A17 | «Звук ПК» из панели Windows | Тумблер «Звук на телефон» | Телефон играет, кнопка/чип обновляются |
| A18 | Независимость режимов | Включить «Звук ПК», перелистнуть | Звук ПК играет, чип виден; микрофон выключен при смене страницы |
| A19 | Ошибка звука ПК | Сервер с недоступным устройством | Режим выключен, локализованная ошибка |
| A20 | Старый Windows-сервер | Без `pcAudio` | «Не поддерживается», кнопка неактивна |
| A21 | Свайп задачи из недавних | Убрать из недавних | Сервис и аудиосессия живы до отключения/ошибки; камера остановлена при `onStop` |
| A22 | Локализованные экраны | Язык системы | Язык системы/английский; тексты не обрезаны; `zh-Hant` → английский |
| A23 | Голос в Windows-программе | Discord/OBS/Zoom с `Microphone Array (Unitra Virtual Audio Cable)` | Голос с телефона слышен; при включённом «Звуке ПК» эха нет (W15) |
| A24 | Проверка обновлений Android | Кнопка «Проверить обновления» / автопроверка | При актуальной версии — «последняя версия»; при выходе новой — карточка «Доступно обновление vX.Y.Z» |
| A25 | Скачивание и установка APK | Нажать «Скачать и установить» на новом релизе | Прогресс, SHA-256 совпадает, открывается системный установщик; при запрете неизвестных источников — настройка и повтор |
| A26 | Обновление при активной сессии | Выйти на экран подключения, установить обновление | Установка доступна только вне сессии |
| A27 | Кнопка «Камера» | Экран «Подключено» | Активна при согласованном `video`; при старом сервере неактивна с текстом «Камера не поддерживается сервером» |
| A28 | Экран «Камера» и разрешение | Открыть «Камера», разрешить `CAMERA`, нажать «Включить камеру» | Предпросмотр фронтальной камеры, статусы «Подключение…»/«Передача видео на ПК»; при отказе — сообщение, камера не запускается |
| A29 | Передача видео в Windows | При включённой камере открыть `MicBridge Virtual Camera` на ПК | Изображение с фронтальной камеры в приложении ПК ~15 fps; заглушка после выключения |
| A30 | Остановка камеры | «Выключить камеру» / «Назад» / `onStop` / обрыв | Камера и видео остановлены (`BYE`/закрытие), аудио и «Звук ПК» продолжают работать; на экране «Камера» — «Камера выключена» |

## 5. Известные ограничения проверок

- **Android-устройство**: эмулятор не запускался; на реальном телефоне в v1.1–v2.0 не проверялись `AudioTrack`, foreground service/уведомление, три страницы, PTT-защита, обмен `pcAudio`, экран «Камера» (CameraX, YUV→JPEG, MBV1 по Wi-Fi, сквозная передача в `MicBridge Virtual Camera`, остановка в фоне), а также апдейтер (реальный запрос к GitHub, скачивание, SHA-256 mismatch, системный установщик, «неизвестные источники», карточка обновлений в 13 языках). Проверены только компиляция, 117 unit-тестов, полнота/плейсхолдеры 171 ключа × 14 файлов и наличие разрешений/сервиса/провайдера/строк в APK.
- **Windows-самообновление**: проверены 56 unit-тестов с подменённым HTTP (заголовки, digest/`SHA256SUMS.txt`, download, SHA-256 mismatch, forbidden URL, helper-скрипт) и реальный `--check-updates`; фактическая замена exe/Setup через helper на новом GitHub-релизе, включая живое обновление 1.3.0 → 2.0.0 и последующий запуск `MicBridge.Setup.exe` 2.0.0, не выполнялась (последний опубликованный релиз на момент проверки старше 2.0.0).
- **Установщик**: живая установка/удаление/переустановка 2.0.0 с UAC выполнена (аудиодрайвер, COM камеры, guard default playback); сценарий перезагрузки (код 10), реальный конфликт HWID с чужим драйвером и визуальные клики в окне не проверялись вживую.
- **Виртуальная камера**: живой тракт проверен на Windows 11 Enterprise 22000 x64 через mock-клиент `vidsend`; реальный Android-телефон не участвовал. Windows 10 (камера недоступна, аудио работает) и другие сборки Windows 11 не проверялись. Ручные GUI-проверки панели/окон не выполнялись. DirectShow-захват (`ffmpeg -f dshow`) не поддерживается — используется Media Foundation/WinRT.
- **Защита от цифрового эха**: прогон no-feedback 8/8 в трёх сценариях выполнен на v1.3.0; в v2.0.0 код `DefaultPlaybackGuard`/`PcAudioCapture` не менялся, повторный прогон на v2.0.0 не выполнялся. Ветка «физических кандидатов нет» и ошибки `SetDefaultEndpoint` вживую не воспроизводились.
- **Драйвер**: сторонний подписанный UnitraMic v0.1.0 (MIT); endpoints в Windows называются `Unitra Virtual Audio Cable`. Собственный драйвер MicBridge — план (аттестационная подпись Microsoft).
- **ПК без Steam**: не проверялся отдельно; на тестовом ПК Steam-драйверы присутствуют, но приложение выбирает UnitraMic (подтверждено журналом).
- **Звук ПК**: позитивный E2E — на виртуальном устройстве через `MICBRIDGE_PC_AUDIO_DEVICE`; no-feedback — на реальном default-пути (физический `Mi TV`). Ветка не-48 кГц/многоканальных форматов в E2E не проверялась.
- VB-Cable, физическое отключение аудиоустройств, ручной клик по иконке трея — не проверялись; изменение Mute/громкости затрагивает пару виртуального микрофона.

## 6. Фактические результаты последней проверки (v2.0.0)

### Windows-приложение 2.0.0

- Сборка: `scripts\build-windows.ps1` — **успешно**, **431/431** unit-тестов (включая `DefaultPlaybackGuardTests` 36, `UpdateTests` 56, `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 5, `VirtualCameraHostTests` 12, `LocalizationTests` 81 для 112 ключей ×13), 0 падений/пропусков; exe `dist\windows\MicBridge.exe` — 66 339 578 байт, SHA-256 `3F91CAB3F37BD67E61EC674674537C7DAD6492E008A0EB2D6DB17CB26E21B395`; `--version` → `MicBridge 2.0.0`; `--check-updates` → `MicBridge 2.0.0: Установлена последняя версия`. Выводы: `artifacts/windows/build_output.txt`, `unit_tests_output.txt`, `version_release.txt`, `update_check_real.txt`.
- **Видео, mock-клиент MBV1 и shared memory (9/9, `artifacts/windows/video_server_result.json`, `video_server_log.txt`, `video_server_app_log.txt`, `video_test_frame.jpg`, `video_server_published.png`)** — изолированные порты 47810/47811, `MICBRIDGE_VCAM_SECTION=Local\MicBridge.VCAM.Harness.<id>`: `unsupported_video`, `not_connected`, аудио-ACK `features:["pcAudio","video"]`, `videoPort:47811`, видео-ACK `ok:true` (`mjpeg`, 1280×720, 15 fps), `busy`, `PING` после кадра, публикация кадра (`activeSlot=0`, `sequence=2`, `generation=1`, `alphaBad=0`, ненулевых байт 921 474, SHA-256 `409ac968…`), аудиосессия жива после видео-`BYE`, `BYE` аудио закрывает видео. Оба порта прослушивались при старте сервера. Декодер — GDI+ (`System.Drawing`), публикация BGRA32 1280×720.
- **Статус камеры без регистрации COM** (этап до Setup 2.0.0): `--vcam-status` → код 1, `Виртуальная камера: Недоступна (запустите MicBridge.Setup.exe) [NeedsSetup, 0x80040154]` (`vcam_status_unregistered.txt`); в панели — красный статус «Недоступна (запустите MicBridge.Setup.exe)» (`panel_vcam_unavailable.png`). После живой установки Setup 2.0.0 — `Available, 0x00000000`, код 0.
- **Реальный E2E через встроенный UnitraMic (15/15, `e2e_unitra_result.json`)** — порт 47804, v2.0.0: `HELLO_ACK ok=True, version=2.0.0, virtualMic="MicBridge Virtual Microphone"`; выбран `MicBridge Virtual Microphone` (`Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)`), `Mute=False, MasterVolumeLevel=0,00 дБ, Scalar=1,000`; тон 440 Гц — устойчивое окно 68 160 отсчётов: RMS 0,3536, пик 0,5000, частота 440,1 Гц, Гёрцель 440=0,5000; после `STATE 0`/обрыва тишина; после переподключения тон 660 Гц.
- **pcAudio E2E (25/25, `pc_audio_result.json`)** — порт 47803, сервер с `MICBRIDGE_PC_AUDIO_DEVICE=Steam Streaming Microphone`: ACK `version:"2.0.0", features:["pcAudio"], virtualMic:"MicBridge Virtual Microphone"`; 300 кадров `PC_AUDIO` по 1920 байт, интервал 20,00 мс, 50,01 кадр/с, максимум 21,0 мс; тон 440 Гц — RMS 0,3536, пик 0,5000, 440,2 Гц, Гёрцель 440=0,5000; `PING`/`PONG`, `SPEAKER 1/0`, старый клиент без `features`, `unsupported_feature`, `bad_hello`, `protocol_error`.
- **pcAudio: ошибка захвата (6/6, `pc_audio_error_result.json`)**: `SPEAKER_STATUS {"enabled":false,"error":"pc_audio_unavailable",...}`, 0 кадров `PC_AUDIO`; повтор и `SPEAKER 0`/`BYE` корректны.
- **pcAudio: панель Windows (7/7, `pc_audio_panel_result.json`)** — порт 47803, временные настройки: переключения тумблера и `SPEAKER 1/0`, `PING`=12, сессия жива, выход кнопкой, порт свободен; панель 700×1635, ошибка захвата 700×1691.
- **UI-сценарии (15/15, `ui_scenarios.log/json`)** — изолированный порт 47808: панель v2.0.0 700×1635, переключатель сервера, подключение/отключение клиента, копирование, список IP, ошибка порта 700×1663, смена порта и QR, Esc/клик вне панели, один экземпляр, выход кнопкой; QR декодирован (`micbridge://connect?ip=192.168.1.35&port=47808&v=1`).
- **Локализация (13/13, `loc_screenshots.log/json`, `loc_<код>.png`)** — изолированный порт 47809, все 13 языков (`MICBRIDGE_LANG`), панель v2.0.0 700×1635 со строкой «Виртуальная камера» и блоком «Обновления»; ошибки `mic.notFound`: de 700×1719, hi 700×1691.

### Media source 2.0.0.0

- Сборка: `scripts\build-vcam.ps1` — **успешно**; `dist\vcam\MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`, FileVersion `2.0.0.0`; зависит только от системных библиотек, абсолютных путей к профилю/temp/исходникам нет (`artifacts/vcam/dll-check.txt`).
- Тесты: `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32 (`test-rgb32.log`) и NV12 (`test-nv12.log`): экспорты COM, неверный CLSID → ошибка, оба media type, заглушка с рамкой/фоном/текстом, внешний writer (белый/чёрный кадр), смена кадра, таймаут 1 с → заглушка.

### Установщик 2.0.0

- Сборка: **152/152** unit-тестов, `dist\windows\MicBridge.Setup.exe` — 68 075 135 байт, SHA-256 `8162728CE36C2B1423303EC109DE03DA518DB8FCDE8456740E662D02F737947D`, FileVersion `2.0.0.0`, манифест `requireAdministrator`/`PerMonitorV2`/`supportedOS`.
- Живая установка (UAC, Windows 11 22000 x64): `--install --silent` → exit 0; DLL камеры в `%ProgramFiles%\MicBridge\VirtualCamera\` с SHA-256 pin; ключ `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` содержит путь и `ThreadingModel=Both`.
- Живой цикл удаления/переустановки (`artifacts/vcam/install_cycle.log`): `--uninstall --silent` → exit 0, DLL и ключ CLSID удалены, `--status --json` → exit 1, `installed:false`, `virtualCameraStatus:"NotFound"`; `--install --silent` → exit 0, DLL и CLSID восстановлены, `--status --json` → exit 0, `installed:true`, `virtualCameraStatus:"Installed"`, endpoints Unitra активны; default playback восстановлен на `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); аудио E2E после переустановки 15/15 (`e2e_unitra_after_reinstall_result.json`).
- Живой guard default playback: при принудительно выставленном `Speakers (Unitra Virtual Audio Cable)` установка возвращает физическое `Mi TV` для ролей 0/1/2 (`hr=0`, `verified=True`); default capture не меняется.

### Живая виртуальная камера (Windows 11 Enterprise 22000 x64)

- Условие: `ConsentStore\webcam = Allow`; при `Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` (`E_ACCESSDENIED`).
- `MicBridge.exe --vcam-status` → `Available, 0x00000000` (exit 0). Пока `MicBridge.exe` запущен: WinRT `DeviceInformation`/`MediaFrameSourceGroup` — 1 устройство, `MFEnumDeviceSources` — 1, имя `MicBridge Virtual Camera (Windows Virtual Camera)`; `ffmpeg -list_devices true -f dshow` перечисляет устройство, но открыть как DirectShow-источник нельзя (используется Media Foundation/WinRT). После выхода `MicBridge.exe` камера исчезает.
- Headless-захват через WinRT `MediaCapture` + `MediaFrameReader` (RGB32 1280×720): `live_placeholder.png` (1280×720, SHA-256 `0B8AABD8…`), при mock-клиенте `vidsend` (аудио 47800 + видео 47801, MBV1 FRAME с тестовым JPEG 1280×720) `MicBridge.exe` открывает `Global\MicBridge.VCam.Frame` и камера отдаёт тестовый кадр (`live_frame.png`, SHA-256 `8E51EB16…`), после `BYE` и >1 с снова заглушка (`live_after.png` совпадает с `live_placeholder.png`). Итог — `artifacts/vcam/live_result.json`. Полный Windows-тракт (MBV1 → GDI+ JPEG → shared memory → FrameServer media source → MediaCapture) работает.

### Android 2.0.0

- Сборка: **117/117** unit-тестов (`ProtocolTest` 26, `QrParserTest` 17, `LocalizationTest` 15, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19, `VideoProtocolTest` 14, `VideoStateTest` 6, `YuvConverterTest` 4), 0 падений; APK 19 300 330 байт, SHA-256 `D8162DA2BAC43CF2CF73445AA563922CC09B4E9FE9E6759E2343352209794C72`; `aapt2` подтверждает versionCode 4/versionName 2.0.0, `CAMERA`, `REQUEST_INSTALL_PACKAGES`, `FileProvider`/`file_paths`.
- Локализация: **171 ключ × 14 файлов**, `verify-android-localization.ps1` — `RESULT: OK`.
- На реальном устройстве/эмуляторе не проверялось (см. раздел 5).

### Релиз v2.0.0

- `MicBridge.exe` — 66 339 578 байт, SHA-256 `3f91cab3f37bd67e61ec674674537c7dad6492e008a0eb2d6db17cb26e21b395`;
- `MicBridge.Setup.exe` — 68 075 135 байт, SHA-256 `8162728ce36c2b1423303ec109de03da518db8fcd8456740e662d02f737947d`;
- `MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536c0b8b495a5a349f32cd09f3ec9fe26da2f8f8bbcc65a3248a19ce636fee89` (встраивается в `MicBridge.Setup.exe`, отдельным ассетом не публикуется);
- `MicBridge-2.0.0-android.apk` — 19 300 330 байт, SHA-256 `d8162da2bac43cf2cf73445aa563922cc09b4e9fe9e6759e2343352209794c72`;
- `MicBridge-2.0.0-windows-x64.zip` и `SHA256SUMS.txt` формируются при публикации релиза.

### Итог

- Готово к использованию: `MicBridge.exe` 2.0.0 + `MicBridge.Setup.exe` 2.0.0 (установщик применён на тестовом ПК: UnitraMic и media source камеры установлены/зарегистрированы), `MicBridge-2.0.0-android.apk`.
- Подтверждено на живой системе: звук через UnitraMic, отсутствие цифрового эха (по коду v1.3.0 и guard в установщике), видео-протокол MBV1 → GDI+ → shared memory, регистрация media source установщиком, появление `MicBridge Virtual Camera`, заглушка/тестовый кадр/заглушка через WinRT `MediaCapture`, цикл удаления/установки с восстановлением default playback, регрессия и локализация.
- Требует проверки пользователем: Android 2.0.0 на реальном телефоне (камера, видео, передача в `MicBridge Virtual Camera`, фон, обновление APK), живое самообновление Windows 1.3.0 → 2.0.0, ручные GUI-проверки, Windows 10/другие сборки Windows 11.
