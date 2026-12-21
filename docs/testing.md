# Сборка и проверка MicBridge

Документ содержит актуальные команды сборки, матрицу проверок и фактические результаты последней проверки (версия **2.1.0**, включая оптимизации плавности видео). Устаревшие результаты удаляются.

## 1. Окружение

- ОС: Windows 11 Enterprise 22000, x64, PowerShell; пользователь — не администратор, установка/настройка драйвера и COM-регистрация камеры выполняются через UAC.
- .NET SDK 8: в `PATH` только SDK 6.0.428; полный .NET 8 SDK 8.0.426 — `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe` (скрипты ищут автоматически; можно задать `DOTNET8_DOTNET`). NuGet/Maven доступны.
- .NET SDK 10: `%USERPROFILE%\dotnet10\dotnet.exe` (скрипт `build-vcam.ps1` также проверяет `DOTNET10_DOTNET` и temp-копию; при необходимости копирует SDK в `%USERPROFILE%\dotnet10`).
- JDK 21: `C:\Android\jdk21`; Android SDK: `C:\Android\Sdk` (platform `android-35`, build-tools `35.0.0`), Gradle 8.9, ADB `C:\adb\adb.exe`. Android-эмулятор в проверках v1.1–v2.1 **не запускался** по просьбе пользователя; реальный телефон тестирует пользователь.
- Аудиоустройства на момент проверки v2.1.0:
  - установлен **MicBridge Virtual Microphone** (UnitraMic v0.1.0): `ROOT\VIRTUALAUDIODRIVER\0000`, служба `VirtualAudioDriver`, OEM-пакет `C:\Windows\INF\oem199.inf`; endpoints `Speakers (Unitra Virtual Audio Cable)` (render) и `Microphone Array (Unitra Virtual Audio Cable)` (capture);
  - **default playback** — `Mi TV (NVIDIA High Definition Audio)` (физическое; guard не даёт ему стать `Speakers (Unitra Virtual Audio Cable)`); **default capture** — `Microphone Array (Unitra Virtual Audio Cable)`;
  - также присутствуют Steam Streaming Microphone/Speakers (только fallback); VB-Cable не установлен.
- Виртуальная камера на момент проверки v2.1.0:
  - `MicBridge.Setup.exe` установил и зарегистрировал `MicBridge.VCam.Source.dll`: файл `%ProgramFiles%\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll` (SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`), ключ `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` (путь к DLL, `ThreadingModel=Both`);
  - доступ к камере Windows включён: `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam = Allow` (при `Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` `E_ACCESSDENIED`).
- Автозапуск: в обычном профиле пользователь включил автозапуск — `%APPDATA%\MicBridge\settings.json` содержит `startWithWindows:true`, значение `MicBridge` в `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` указывает на `dist\windows\MicBridge.exe`. Изолированные CLI-прогоны `--autostart on/off` выполнялись с временным `MICBRIDGE_SETTINGS_DIR` и пользовательский профиль не меняли.

## 2. Сборка

### Media source виртуальной камеры (в 2.1.0 не изменялась)

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1
```

Результат: `dist\vcam\MicBridge.VCam.Source.dll` — **4 344 832 байта**, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`, FileVersion `2.0.0.0`, CLSID `{637020d5-4c0c-458f-a398-da7cfd406771}`. Логи и сводка — `artifacts\vcam\` (`publish.log`, `test-build.log`, `test-rgb32.log`, `test-nv12.log`, `dll-check.txt`, `sha256.txt`, `build-summary.txt`, `build-run.log`). Параметры скрипта: `-SkipTests`, `-SkipPublish`, `-Configuration Release`, `-OutDir <каталог>`.

### Windows-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

Результат: `dist\windows\MicBridge.exe` — self-contained single-file win-x64, **66 347 233 байта**, SHA-256 `E17EA8792D02E7A1E3C136C066F157E1A2F3F1081B1FCAEA249CB9EE7AC42319`, `--version` → `MicBridge 2.1.0`. Параметры: `-SkipTests`, `-SkipPublish`, `-Configuration Release`, `-OutDir <путь>`. Перед публикацией в `dist\windows` запущенный `MicBridge.exe` нужно закрыть (либо собрать в другой `-OutDir`).

### Установщик (виртуальный микрофон + COM камеры + очистка автозапуска)

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

Скрипт до сборки проверяет `dist\vcam\MicBridge.VCam.Source.dll` и её SHA-256, копирует DLL в `installer\MicBridge.Setup\Resources\`, запускает **190 unit-тестов**, публикует в `artifacts\installer\publish\`, проверяет FileVersion `2.1.0.0` и манифест (`requireAdministrator`/`PerMonitorV2`/`supportedOS`) и копирует только `MicBridge.Setup.exe`, не трогая `MicBridge.exe`. Результат: `dist\windows\MicBridge.Setup.exe` — **68 080 168 байт**, SHA-256 `6C3A6F9CF150657010264586F874465BA569F0AAEB5F7F64DB61695A04ACBDB0`, FileVersion `2.1.0.0`.

### Android-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Результат: `dist\android\MicBridge.apk` — debug-сборка 2.1.0 (`versionCode 5`, `versionName 2.1.0`), **19 464 946 байт**, SHA-256 `9C38283333E8EF7391571A69723DD6ABD740C90A7BE8359D7AF5A914D38775D9`.

## 3. Автоматические тесты и стенды

| Что проверяется | Команда | Ожидаемый результат | Фактический результат |
|---|---|---|---|
| Windows: unit-тесты (протокол+`pcAudio`, видео MBV1, JPEG/разделяемая память/декодер, `VideoFramePipeline`/keepalive, `VirtualCameraHost`, `VirtualCameraCoordinator`, `Autostart`, QR, IP, PCM, настройки, локализация 113×13, выбор пары микрофона, `DefaultPlaybackGuard`/селектор, апдейтер), публикация exe | `powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1` | все тесты пройдены | **пройдено**: **471/471**, 0 падений/пропусков (включая `DefaultPlaybackGuardTests` 36, `UpdateTests` 57, `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 7, `VideoFramePipelineTests` 6, `VirtualCameraHostTests` 12, `VirtualCameraCoordinatorTests` 12, `AutostartTests` 10, `LocalizationTests` 82 для 113 ключей ×13); `MicBridge.exe` 66 347 233 байта, хэш совпал; `--version` → `MicBridge 2.1.0` |
| Windows: mock-проверка видеосервера MBV1 и разделяемой памяти | `artifacts\windows\video_harness\bin\Release\net8.0-windows\MicBridge.VideoHarness.exe --host 127.0.0.1 --audio-port 47810 --section "Local\MicBridge.VCAM.Harness.<id>" --out artifacts\windows --result video_server_result.json --log video_server_log.txt --jpeg video_test_frame.jpg --published-png video_server_published.png` (сервер с `MICBRIDGE_VCAM_SECTION=Local\...`) | 9/9 | **пройдено**: 9/9 (`video_server_result.json`): `unsupported_video`, `not_connected`, аудио-ACK `features:["pcAudio","video"]`/`videoPort:47811`, видео-ACK `ok:true` (`mjpeg`, 1280×720), `busy` на второе видео, `PING` после кадра, публикация кадра (`activeSlot=0`, `sequence=20`, `generation=10` с keepalive, `alphaBad=0`, ненулевых байт 921 474, SHA-256 `409ac968…`), аудио живо после видео-`BYE`, `BYE` аудио закрывает видео; статистика сессии `получено 1, декодировано 1, опубликовано 1 (+ keepalive 9), ошибок 0` |
| Windows: расширенная mock-проверка keepalive и 30 fps | тот же `MicBridge.VideoHarness.exe` с `--keepalive-check` (`video_keepalive_result.json`, `video_keepalive_log.txt`) | 14/14 | **пройдено**: 14/14: пауза 1,3 с — heartbeat свежий (62 мс), кадр в слоте побайтово совпал с исходным (`diffBytes=0`, SHA-256 `409ac968…`); новый кадр после паузы опубликован за 16 мс; поток 30 FRAME за 990 мс → опубликовано 30, **30,3 fps**; после `BYE` keepalive остановлен (generation 48→48); статистика `32/32/32 (+ keepalive 16), ошибок 0` |
| Windows: реальный E2E микрофона через UnitraMic | `artifacts\windows\harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe --host 127.0.0.1 --port 47804 --capture "Microphone Array (Unitra Virtual Audio Cable)" --tag unitra --out artifacts\windows` | 15/15 | **пройдено**: 15/15 (`version=2.1.0`, `virtualMic=MicBridge Virtual Microphone`, тон 440 Гц RMS 0,3536/пик 0,5000, Гёрцель 440≈0,5001, тишина RMS 0,000010, после переподключения 660 Гц; `e2e_unitra_result.json`) |
| Windows: E2E `pcAudio` (позитивный, env-override) и ошибка захвата | `MicBridge.PcAudioHarness.exe --mode main --host 127.0.0.1 --port 47803 --device "Steam Streaming Microphone" --out artifacts\windows`; `--mode error ...` | 25/25 и 6/6 | **пройдено**: 25/25 (300 кадров, интервал 20,00 мс, RMS 0,3536/пик 0,5000, ACK `version=2.1.0`), 6/6 (`pc_audio_result.json`, `pc_audio_error_result.json`) |
| Windows: реальная проверка обновлений | `dist\windows\MicBridge.exe --check-updates` | запрос к GitHub API, корректный вердикт | **пройдено**: `MicBridge 2.1.0: Установлена последняя версия` (`artifacts/windows/update_check_real.txt`; последний опубликованный релиз v2.0.0 старше); фактическая загрузка/замена exe на новом релизе не выполнялась |
| Windows: CLI автозапуска | `MicBridge.exe --autostart-status`, `--autostart on`, `--autostart off` с изолированным `MICBRIDGE_SETTINGS_DIR` | статус disabled; on создаёт HKCU Run и `startWithWindows:true`; off удаляет и `false` | **пройдено** (`artifacts/vcam/live_result.json`, `artifacts/windows/autostart_status_cli.txt`): `Autostart: disabled`, `Command: (none)`; on → `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\MicBridge = "C:\fun\btmic\dist\windows\MicBridge.exe"`, `startWithWindows:true`; off → значение удалено, `startWithWindows:false`; изолированный прогон пользовательские настройки не менял (в профиле пользователя автозапуск включён отдельно) |
| Windows: живой жизненный цикл камеры и keepalive | `artifacts\vcam\live_result.json`: mock-клиент `vidsend` (аудио 47830 + видео 47831) + WinRT перечисление и `MediaCapture`; пауза 2000 мс в потоке 30 fps; `MicBridge.exe --vcam-status` | 0 камер до подключения; 1 после подключения и кадр; 0 после отключения; при паузе кадр живой; `Available` | **пройдено**: до подключения WinRT video devices = 0 / `MediaFrameSourceGroup` = 0; после подключения 1 устройство `MicBridge Virtual Camera (Windows Virtual Camera)`, кадр дошёл до `MediaCapture` (`live21_frame.png`, 1280×720, SHA-256 `8E51EB16…`); при паузе 2000 мс во время потока 30 fps кадр остался живым (`live21b_pause.png`, SHA-256 `8E51EB16…`, не заглушка), keepalive 9 публикаций; после отключения 0 устройств; `--vcam-status` → `Available, 0x00000000` (exit 0), после выхода камера удалена |
| Media source: unit-тесты разделяемой памяти + COM smoke без регистрации (RGB32/NV12) | `powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1` | `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32/NV12 | **пройдено** (`test-rgb32.log`, `test-nv12.log`, `build-summary.txt`); DLL не изменялась в 2.1.0; зависит только от системных библиотек, абсолютных путей нет (`dll-check.txt`) |
| Установщик: unit-тесты (ресурсы/SHA-256, подпись, CLI, локализация, статус/конфликт, guard, 22 теста камеры, 6 очистки автозапуска, 32 ожидания исчезновения endpoints/repair path, версия 2.1.0) | `powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1` | 190/190 | **пройдено**: 190/190, 0 падений; `MicBridge.Setup.exe` 68 080 168 байт, хэш совпал |
| Установщик: живой цикл удаления/установки с UAC (2.1.0) | `--uninstall --silent`, сразу `--install --silent`, `--status --json` (`artifacts/vcam/install_cycle_21b.log`, `i21b_*.out.txt`) | 0/0/0; автозапуск очищен и не пересоздан; DLL/CLSID восстановлены; `deviceProblem:0`, `Installed`; default playback физический | **пройдено**: uninstall exit 0, значение `MicBridge` в HKCU Run удалено, DLL/CLSID удалены; сразу install exit 0, DLL/CLSID восстановлены, автозапуск не пересоздан; status exit 0, `installed:true`, `deviceInstanceId:"ROOT\\VIRTUALAUDIODRIVER\\0000"`, `deviceProblem:0`, endpoints оба `true`, `virtualCameraStatus:"Installed"`, `virtualCameraWarning:null`; default playback `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); E2E после переустановки 15/15 (`e2e_unitra_2.1.0_result.json`) |
| Установщик: живой guard default playback | default принудительно `Speakers (Unitra Virtual Audio Cable)`; установка/повторный запуск; проверить default | код 0, default снова физический | **пройдено** (в живом цикле 2.1.0 default восстановлен на `Mi TV`, guard verified; отдельная проверка v1.3.0 — все роли `hr=0`) |
| Android: unit-тесты (протокол, видео MBV1/codec 30 fps, YUV→NV21, `convertRotated`, `Nv21Rotator`, `FrameSizing`, QR, локализация, «Звук ПК», апдейтер) | `scripts\build-android.ps1 -WithTests` | 141/141 | **пройдено**: **141/141** (`ProtocolTest` 26, `QrParserTest` 17, `LocalizationTest` 15, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19, `VideoProtocolTest` 14, `VideoStateTest` 6, `YuvConverterTest` 5, `YuvConverterRotatedTest` 6, `Nv21RotatorTest` 10, `FrameSizingTest` 7), 0 падений; APK 2.1.0 |
| Android: полнота локализации | `scripts\verify-android-localization.ps1` | `RESULT: OK` | **пройдено**: 174 ключа × 14 файлов, 32 `.kt` без кириллицы, 0 неиспользуемых (`artifacts/android/localization-verify.txt`) |

## 4. Матрица ручной/интеграционной проверки

### 4.1. Windows

Подготовка: `MicBridge.Setup.exe` 2.1.0 → UAC → «Установить»; при необходимости разрешить доступ к камере в Windows; запустить `MicBridge.exe --show`; разрешить частные сети. В панели — `MicBridge Virtual Microphone` / `Microphone Array (Unitra Virtual Audio Cable)`, строка «Виртуальная камера» (до подключения — «Ожидание телефона», камеры в системе нет), строка «Запуск с Windows», IP `192.168.1.35` (или актуальный), порт `47800`.

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| W1 | Запуск в трее | Запустить `MicBridge.exe` без аргументов | Нет главного окна; иконка в трее; порты 47800/47801 слушаются; камера в системе отсутствует |
| W2 | Панель | Клик по иконке или `--show` | Статус, сервер, «Звук на телефон», микрофон, «Виртуальная камера», «Запуск с Windows», «Обновления», QR, «Выход» |
| W3 | Сервер вкл/выкл | Переключатель «Сервер» дважды | Порт перестаёт/начинает слушаться; видео-порт следует за аудиопортом |
| W4 | QR-код | Декодировать QR со скриншота | `micbridge://connect?ip=<IP>&port=<порт>&v=1` |
| W5 | Микрофон через свой драйвер | TCP-клиент: `HELLO` → `STATE 1` → `AUDIO` 440 Гц → `STATE 0` → `BYE`; запись с `Microphone Array (Unitra Virtual Audio Cable)` | В журнале выбран `MicBridge Virtual Microphone`; тон ~0,5; после `STATE 0` тишина |
| W6 | Занятый слот | Второй клиент шлёт `HELLO` | `busy`, первая сессия жива |
| W7 | Heartbeat | Простой > 6 с | `PING` каждые 2 с; без `PONG` закрытие через ~6 с |
| W8 | Повторное подключение | После `BYE` подключиться снова | Тон 660 Гц проходит, затем тишина |
| W9 | Потеря связи | Резко закрыть сокет | Слот свободен, в виртуальном микрофоне тишина; камера удалена |
| W10 | Выход | «Выход» в панели | Процесс завершён, порты свободны, камера исчезла из списка устройств |
| W11 | Ошибка аудиобэкенда | `MICBRIDGE_SIMULATE_NO_MIC=1` | Сервер не стартует, ошибка с подсказкой установить `MicBridge.Setup.exe`/Steam/VB-Cable |
| W12 | Fallback без своего драйвера | ПК без UnitraMic, но со Steam/VB-Cable | Выбирается Steam или VB-Cable (unit-тесты; вживую проверен Steam-fallback) |
| W13 | «Звук на телефон» из панели/с телефона | Тумблер в панели, `SPEAKER 1/0` | `SPEAKER_STATUS`, `PC_AUDIO` только при `enabled:true`, синхронизация |
| W14 | Ошибка захвата звука ПК | Нет устройства воспроизведения/сбой loopback | `pc_audio_unavailable`, режим выключен |
| W15 | **Эхо: микрофон + «Звук ПК»** | Включить микрофон и «Звук ПК»; говорить в телефон; слушать телефон | Голос не возвращается на телефон; default playback в Windows — физическое устройство |
| W16 | Установка микрофона и камеры | `MicBridge.Setup.exe` → UAC → «Установить» | Устройства Unitra появились, статус «Установлен»; `--status --json` → `installed:true`, `deviceProblem:0`, `virtualCameraStatus:"Installed"`; default playback не Unitra |
| W17 | Удаление/повторная установка | `--uninstall --silent`, сразу `--install --silent` | 0 и 0; устройства/пакет, DLL камеры, ключ CLSID и значение автозапуска удалены и восстановлены; default playback физический; автозапуск не пересоздан |
| W18 | Конфликт HWID | Чужой драйвер на `ROOT\VirtualAudioDriver` | Код 20, ничего не меняется (unit-тесты; вживую не воспроизводилось) |
| W19 | Проверка обновлений | Кнопка «Проверить обновления» / `--check-updates` | При наличии новой версии — «Доступно обновление vX.Y.Z»; при актуальной — «Установлена последняя версия»; при ошибке сети — сообщение |
| W20 | Установка обновления Windows | На релизе новее 2.1.0 нажать «Установить» | Загрузка с прогрессом, SHA-256 совпадает, приложение закрывается, helper заменяет exe/Setup, запускается новая версия; при недоступной записи — ошибка и «Открыть релиз» |
| W21 | Обновление 2.0.0 → 2.1.0 / 1.3.0 → 2.1.0 | Обновить 2.0.0 до 2.1.0 (камера уже зарегистрирована); при 1.3.0 один раз запустить `MicBridge.Setup.exe` 2.0.0+ (UAC) | exe/Setup заменены; после Setup камера зарегистрирована; `--vcam-status` → `Available` |
| W22 | Статус и перечисление камеры | `MicBridge.exe --vcam-status`; `Windows Camera`/Zoom/Discord/OBS/браузер | `Available, 0x00000000`; до подключения телефона камеры нет; при подключённом `MicBridge.exe` и телефоне `MicBridge Virtual Camera` в списке устройств |
| W23 | Жизненный цикл камеры | Запустить `MicBridge.exe` без телефона; подключить телефон; отключить | До подключения и после отключения камеры нет; при подключённом телефоне камера видна и показывает заглушку `Waiting for phone...` |
| W24 | Видео с телефона и плавность 30 fps | Android 2.1.0: «Камера» → «Включить камеру»; открыть `MicBridge Virtual Camera` на ПК | В панели «Видео с телефона»; в приложении ПК — плавное изображение ~30 fps; при паузе потока (после первого кадра) заглушка не мигает; после выключения/ухода с экрана/фона — заглушка |
| W25 | Доступ к камере запрещён | Windows: Настройки → Конфиденциальность → Камера → запретить доступ | при подключении телефона — «Недоступна», `E_ACCESSDENIED`; аудио и «Звук ПК» работают; после разрешения — камера доступна |
| W26 | Видео без аудиосессии/второй клиент | Видео-подключение без аудио; второй видео-клиент | `not_connected` / `busy`; аудио не затронуто |
| W27 | Автозапуск из панели и CLI | Тумблер «Запуск с Windows»; `--autostart-status`/`--autostart on|off`; перезаход в Windows | Тумблер сохраняет `startWithWindows`, создаёт/удаляет значение `MicBridge` в HKCU Run; `--autostart-status` показывает enabled/disabled и команду; после входа в Windows `MicBridge.exe` запускается (не проверялось вживую) |
| W28 | Очистка автозапуска при удалении | Включить автозапуск, затем `--uninstall --silent` | Значение `MicBridge` в HKCU Run удалено, код возврата не изменился |

### 4.2. Android (реальный телефон; эмулятор не используется)

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| A1 | Установка и запуск | Установить APK 2.1.0 | Экран подключения, версия 2.1.0, нет краша |
| A2 | Валидация полей | Пустой IP, порт `0`/`99999` | Понятная ошибка |
| A3 | Разрешения | Отказ в `RECORD_AUDIO` / `CAMERA` / `POST_NOTIFICATIONS` | Сообщения; отказ в уведомлениях не блокирует подключение; отказ в камере — камера не запускается |
| A4 | Ошибка подключения | Неверный порт/IP | Сообщение через ~5 с, без краша |
| A5 | Сканер QR | Навести на QR из панели Windows | IP/порт подставлены |
| A6 | Парсинг QR | Unit-тесты | Корректные строки дают IP/порт |
| A7 | Подключение к Windows 2.1.0 | LAN-IP/порт или QR | «Подключено», имя ПК, статус в Windows; `HELLO_ACK` с `features:["pcAudio","video"]` и `videoPort` |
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
| A29 | Ориентация и ручной поворот | Включить камеру в портрете; нажимать кнопку поворота | Кадр в приложении ПК ориентирован правильно; кнопка меняет угол 0→90→180→270→0 с подписью; на 90/270 размеры 720×1280/1280×720 и Windows масштабирует |
| A30 | Переключение камер | Нажать кнопку переключения при активной и выключенной камере; переоткрыть экран | Фронтальная по умолчанию; переключение на основную и обратно без разрыва MBV1/аудио; при отсутствии камеры — «Камера недоступна на этом устройстве», можно переключиться обратно |
| A31 | Передача видео в Windows и частота | При включённой камере открыть `MicBridge Virtual Camera` на ПК (телефон подключён) | Изображение выбранной камеры в приложении ПК, целевая частота ~30 fps, плавно; при паузе потока на ПК не мигает заглушка; при отключении телефона камера на ПК исчезает; после выключения — заглушка/удаление |
| A32 | Остановка камеры | «Выключить камеру» / «Назад» / `onStop` / обрыв | Камера и видео остановлены (`BYE`/закрытие), аудио и «Звук ПК» продолжают работать; на экране «Камера» — «Камера выключена» |

## 5. Известные ограничения проверок

- **Android-устройство**: эмулятор не запускался; на реальном телефоне в v1.1–v2.1 не проверялись `AudioTrack`, foreground service/уведомление, три страницы, PTT-защита, обмен `pcAudio`, экран «Камера» (CameraX, ориентация/`rotationDegrees`, ручной поворот 0–270°, переключение фронтальная/основная, однопроходная конвертация YUV→NV21 с поворотом, JPEG q65, фактическая частота 30 fps, MBV1 по Wi-Fi, сквозная передача в `MicBridge Virtual Camera`, остановка в фоне), а также апдейтер (реальный запрос к GitHub, скачивание, SHA-256 mismatch, системный установщик, «неизвестные источники», карточка обновлений в 13 языках). Проверены только компиляция, 141 unit-тест, полнота/плейсхолдеры 174 ключей × 14 файлов и наличие разрешений/сервиса/провайдера/строк в APK. Реальный телефон после оптимизации 30 fps тестирует пользователь.
- **Windows-самообновление**: проверены 57 unit-тестов с подменённым HTTP (заголовки, digest/`SHA256SUMS.txt`, download, SHA-256 mismatch, forbidden URL, helper-скрипт) и реальный `--check-updates`; фактическая замена exe/Setup через helper на новом GitHub-релизе, включая живое обновление 2.0.0 → 2.1.0, не выполнялась (последний опубликованный релиз на момент проверки — v2.0.0 старше 2.1.0).
- **Установщик**: живой цикл 2.1.0 `--uninstall --silent` → сразу `--install --silent` → `--status --json` выполнен с UAC (код 0/0/0, автозапуск очищен и не пересоздан, DLL/CLSID восстановлены, `deviceProblem:0`, `Installed`, default playback `Mi TV`, E2E 15/15); сценарий перезагрузки (код 10), реальный конфликт HWID с чужим драйвером, реальный repair проблемного девайса (проверен unit-тестами `DeviceRepairPolicyTests`) и визуальные клики в окне не проверялись.
- **Виртуальная камера и плавность Windows**: живой жизненный цикл и keepalive 2.1.0 проверены на Windows 11 Enterprise 22000 x64 через mock-клиент `vidsend` (поток 30 fps с паузой 2000 мс) и WinRT `MediaCapture` (`artifacts/vcam/live_result.json`, `live21b_pause.png`: кадр во время паузы живой, keepalive 9 публикаций); реальный Android-телефон не участвовал. Mock-harness keepalive 14/14 подтвердил 30 fps (30/30 публикаций, 30,3 fps), сохранение кадра и остановку после `BYE`; unit-тесты `JpegAndSharedFrameTests` 7 и `VideoFramePipelineTests` 6 покрывают декодер (~3,6 мс 1280×720 и ~6,5 мс 720×1280), alpha/letterbox, keepalive только после первого кадра, остановку и статистику. Windows 10 (камера недоступна, аудио работает), другие сборки Windows 11 и ручные GUI-проверки не выполнялись. DirectShow-захват (`ffmpeg -f dshow`) не поддерживается — используется Media Foundation/WinRT.
- **Автозапуск**: живой CLI-цикл выполнен с изолированными настройками; в обычном профиле пользователь включил автозапуск (`startWithWindows:true`, значение `MicBridge` в HKCU Run указывает на `dist\windows\MicBridge.exe`). Реальный запуск `MicBridge.exe` после выхода/входа в Windows и клик по тумблеру «Запуск с Windows» в панели (GUI) не проверялись.
- **Панель/локализация 2.1.0**: GUI-автоматизация запрещена; скриншоты `panel*.png`, `pc_audio_panel_*.png`, `loc_*.png` и UI-сценарии (15/15), панель 7/7, локализация 13/13 относятся к v2.0.0 (до добавления строки «Запуск с Windows»). Новая строка «Запуск с Windows» и расчётная высота ~979,3 логических px визуально не проверялись; полнота 113 ключей ×13 проверена unit-тестами.
- **Защита от цифрового эха**: прогон no-feedback 8/8 в трёх сценариях выполнен на v1.3.0; в v2.0.0/v2.1.0 код `DefaultPlaybackGuard`/`PcAudioCapture` не менялся, повторный прогон на v2.1.0 не выполнялся. Ветка «физических кандидатов нет» и ошибки `SetDefaultEndpoint` вживую не воспроизводились.
- **Драйвер**: сторонний подписанный UnitraMic v0.1.0 (MIT); endpoints в Windows называются `Unitra Virtual Audio Cable`. Собственный драйвер MicBridge — план (аттестационная подпись Microsoft).
- **ПК без Steam**: не проверялся отдельно; на тестовом ПК Steam-драйверы присутствуют, но приложение выбирает UnitraMic (подтверждено журналом).
- **Звук ПК**: позитивный E2E — на виртуальном устройстве через `MICBRIDGE_PC_AUDIO_DEVICE`; no-feedback — на реальном default-пути (физический `Mi TV`). Ветка не-48 кГц/многоканальных форматов в E2E не проверялась.
- VB-Cable, физическое отключение аудиоустройств, ручной клик по иконке трея — не проверялись; изменение Mute/громкости затрагивает пару виртуального микрофона.

## 6. Фактические результаты последней проверки (v2.1.0)

### Windows-приложение 2.1.0

- Сборка: `scripts\build-windows.ps1` — **успешно**, **471/471** unit-тестов (включая `DefaultPlaybackGuardTests` 36, `UpdateTests` 57, `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 7, `VideoFramePipelineTests` 6, `VirtualCameraHostTests` 12, `VirtualCameraCoordinatorTests` 12, `AutostartTests` 10, `LocalizationTests` 82 для 113 ключей ×13), 0 падений/пропусков; exe `dist\windows\MicBridge.exe` — 66 347 233 байта, SHA-256 `E17EA8792D02E7A1E3C136C066F157E1A2F3F1081B1FCAEA249CB9EE7AC42319`; `--version` → `MicBridge 2.1.0`; `--check-updates` → `MicBridge 2.1.0: Установлена последняя версия`; `--autostart-status` → `Autostart: disabled`, `Command: (none)`, exit 0. Выводы: `artifacts/windows/build_output.txt`, `unit_tests_output.txt`, `version_release.txt`, `update_check_real.txt`, `autostart_status_cli.txt`.
- **Видео, mock-клиент MBV1 и shared memory (9/9, `video_server_result.json`, `video_server_log.txt`, `video_test_frame.jpg`, `video_server_published.png`, `video_server_app_log.txt`)** — 47810/47811, `MICBRIDGE_VCAM_SECTION=Local\MicBridge.VCAM.Harness.<id>`: `unsupported_video`, `not_connected`, аудио-ACK `features:["pcAudio","video"]`, `videoPort:47811`, видео-ACK `ok:true`, `busy`, `PING` после кадра, публикация кадра (`activeSlot=0`, `sequence=20`, `generation=10`, `alphaBad=0`, ненулевых байт 921 474, SHA-256 `409ac968…`), аудиосессия жива после видео-`BYE`, `BYE` аудио закрывает видео; статистика `получено 1, декодировано 1, опубликовано 1 (+ keepalive 9), ошибок 0`. Декодер — GDI+ (`System.Drawing`), публикация BGRA32 1280×720.
- **Keepalive/30 fps mock (14/14, `video_keepalive_result.json`, `video_keepalive_log.txt`, `video_keepalive_app_log.txt`)** — `--keepalive-check`: пауза 1,3 с — generation 10→17, sequence 20→34, heartbeatAge 62 мс; содержимое слота побайтово совпало с исходным (`diffBytes=0`, SHA-256 `409ac968…`); новый кадр после паузы опубликован за 16 мс (`B=254,G=0,R=0,A=255`); 30 FRAME за 990 мс → опубликовано 30 (30,3 fps, потерь нет); после `BYE` keepalive остановлен (generation 48→48); статистика `32/32/32 (+ keepalive 16), ошибок 0`.
- **Реальный E2E через встроенный UnitraMic (15/15, `e2e_unitra_result.json`)** — порт 47804, v2.1.0: `HELLO_ACK ok=True, version=2.1.0, virtualMic="MicBridge Virtual Microphone"`; выбран `MicBridge Virtual Microphone`, `Mute=False, MasterVolumeLevel=0,00 дБ, Scalar=1,000`; тон 440 Гц — RMS 0,3536, пик 0,5000, Гёрцель 440≈0,5001; после `STATE 0`/обрыва тишина (RMS 0,000010); после переподключения тон 660 Гц.
- **pcAudio E2E (25/25, `pc_audio_result.json`)** — порт 47803, `MICBRIDGE_PC_AUDIO_DEVICE=Steam Streaming Microphone`: ACK `version:"2.1.0", features:["pcAudio"], virtualMic:"MicBridge Virtual Microphone"`; 300 кадров `PC_AUDIO` по 1920 байт, интервал 20,00 мс; тон 440 Гц — RMS 0,3536, пик 0,5000, Гёрцель 440=0,5000; `PING`/`PONG`, `SPEAKER 1/0`, старый клиент без `features`, `unsupported_feature`, `bad_hello`, `protocol_error`.
- **pcAudio: ошибка захвата (6/6, `pc_audio_error_result.json`)**: `SPEAKER_STATUS {"enabled":false,"error":"pc_audio_unavailable",...}`, 0 кадров `PC_AUDIO`.
- **Автозапуск (живой CLI, `artifacts/vcam/live_result.json`)**: изолированный цикл: `--autostart-status` → disabled; `--autostart on` → HKCU Run `MicBridge = "C:\fun\btmic\dist\windows\MicBridge.exe"`, `startWithWindows:true`; `--autostart off` → значение удалено, `startWithWindows:false`. В профиле пользователя автозапуск включён (`startWithWindows:true`, значение Run указывает на `dist\windows\MicBridge.exe`).
- **Панель, UI-сценарии и локализация**: артефакты `pc_audio_panel_result.json` (7/7), `ui_scenarios.json` (15/15), `loc_screenshots.json` (13/13), `panel*.png`, `loc_*.png` относятся к v2.0.0 (до добавления строки «Запуск с Windows»); в v2.1.0 не перегенерированы (GUI-автоматизация запрещена). Полнота 113 ключей ×13 и перевод `autostart.title` проверены unit-тестами (`LocalizationTests` 82).

### Media source 2.0.0.0 (без изменений)

- Сборка: `scripts\build-vcam.ps1` — **успешно**; `dist\vcam\MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`, FileVersion `2.0.0.0`; тесты `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32 (`test-rgb32.log`) и NV12 (`test-nv12.log`).

### Установщик 2.1.0

- Сборка: **190/190** unit-тестов (включая 22 теста виртуальной камеры, 6 тестов очистки автозапуска `AutoStartCleanupTests`, 32 теста `UninstallSettleTests` и `DeviceRepairPolicyTests`), `dist\windows\MicBridge.Setup.exe` — 68 080 168 байт, SHA-256 `6C3A6F9CF150657010264586F874465BA569F0AAEB5F7F64DB61695A04ACBDB0`, FileVersion `2.1.0.0`, манифест `requireAdministrator`/`PerMonitorV2`/`supportedOS`.
- Живой цикл 2.1.0 с UAC (`artifacts/vcam/install_cycle_21b.log`, `i21b_*.out.txt`): `--uninstall --silent` → exit 0, значение `MicBridge` в HKCU Run удалено, DLL камеры и ключ CLSID удалены; сразу `--install --silent` → exit 0, DLL/CLSID восстановлены, автозапуск не пересоздан; `--status --json` → exit 0, `installed:true`, `deviceInstanceId:"ROOT\\VIRTUALAUDIODRIVER\\0000"`, `deviceProblem:0`, endpoints оба `true`, `virtualCameraStatus:"Installed"`, `virtualCameraWarning:null`; default playback восстановлен на `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); аудио E2E после переустановки 15/15 (`e2e_unitra_2.1.0_result.json`).

### Живая виртуальная камера и keepalive (Windows 11 Enterprise 22000 x64, `artifacts/vcam/live_result.json`)

- До подключения телефона: WinRT `DeviceInformation` video devices = 0, `MediaFrameSourceGroup` = 0 (камера не создаётся при старте приложения).
- После подключения mock-клиента (`vidsend`, аудио 47830 + видео 47831, MBV1 FRAME с тестовым JPEG 1280×720): WinRT video devices = 1, `MediaFrameSourceGroup` = 1, имя `MicBridge Virtual Camera (Windows Virtual Camera)`; кадр дошёл до WinRT `MediaCapture` (`live21_frame.png`, 1280×720, SHA-256 `8E51EB16…`).
- **Keepalive в паузе:** при паузе 2000 мс в mock-потоке 30 fps кадр на камере остался живым (`live21b_pause.png`, SHA-256 `8E51EB16…`, не заглушка), в журнале — keepalive 9 публикаций, мигания заглушки нет (`live21b_sender.log`).
- После отключения телефона: WinRT video devices = 0, `MediaFrameSourceGroup` = 0. `MicBridge.exe --vcam-status` → `Available, 0x00000000` (exit 0), после выхода камера удалена.
- Условие: `ConsentStore\webcam = Allow`; при `Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` (`E_ACCESSDENIED`). `ffmpeg -list_devices true -f dshow` может перечислять устройство, но DirectShow-захват не поддерживается (Media Foundation/WinRT).

### Android 2.1.0

- Сборка: **141/141** unit-тест (`ProtocolTest` 26, `QrParserTest` 17, `LocalizationTest` 15, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19, `VideoProtocolTest` 14, `VideoStateTest` 6, `YuvConverterTest` 5, `YuvConverterRotatedTest` 6, `Nv21RotatorTest` 10, `FrameSizingTest` 7), 0 падений; APK 19 464 946 байт, SHA-256 `9C38283333E8EF7391571A69723DD6ABD740C90A7BE8359D7AF5A914D38775D9`; `aapt2` подтверждает versionCode 5/versionName 2.1.0, `CAMERA`, `REQUEST_INSTALL_PACKAGES`, `FileProvider`/`file_paths`.
- Локализация: **174 ключа × 14 файлов**, `verify-android-localization.ps1` — `RESULT: OK`, 32 `.kt` без кириллицы, 0 неиспользуемых.
- Цель плавности: `VIDEO_FPS = 30` (HELLO/ACK `fps=30`), throttle `FRAME_INTERVAL_NS = 33_000_000L`, однопроходная `YuvConverter.convertRotated`, переиспользование буферов, JPEG q65. На реальном устройстве/эмуляторе не проверялось (пользователь тестирует на телефоне).

### Релиз v2.1.0

- `MicBridge.exe` — 66 347 233 байта, SHA-256 `e17ea8792d02e7a1e3c136c066f157e1a2f3f1081b1fcaea249cb9ee7ac42319` (версия 2.1.0);
- `MicBridge.Setup.exe` — 68 080 168 байт, SHA-256 `6c3a6f9cf150657010264586f874465ba569f0aaeb5f7f64db61695a04acbdb0` (версия 2.1.0);
- `MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536c0b8b495a5a349f32cd09f3ec9fe26da2f8f8bbcc65a3248a19ce636fee89` (2.0.0.0, встраивается в `MicBridge.Setup.exe`, отдельным ассетом не публикуется);
- `MicBridge-2.1.0-android.apk` — 19 464 946 байт, SHA-256 `9c38283333e8ef7391571a69723dd6abd740c90a7be8359d7af5a914d38775d9`;
- `MicBridge-2.1.0-windows-x64.zip` и `SHA256SUMS.txt` формируются при публикации релиза.

### Итог

- Готово к использованию: `MicBridge.exe` 2.1.0 + `MicBridge.Setup.exe` 2.1.0 (установщик применён на тестовом ПК: UnitraMic и media source камеры установлены/зарегистрированы), `MicBridge-2.1.0-android.apk`.
- Подтверждено на живой системе: звук через UnitraMic, отсутствие цифрового эха (по коду v1.3.0 и guard в установщике), видео-протокол MBV1 → GDI+ → shared memory, жизненный цикл камеры «только при подключённом телефоне» (0 → 1 → кадр → 0), живой keepalive при паузе 2 с (кадр не сменяется заглушкой), `--vcam-status`, CLI автозапуска on/off, цикл удаления/установки 2.1.0 с очисткой автозапуска и восстановлением default playback, регрессия и локализация.
- Требует проверки пользователем: Android 2.1.0 на реальном телефоне (камера, поворот/переключение камер, фактическая частота 30 fps, видео, фон, обновление APK), живое самообновление Windows 2.0.0 → 2.1.0, визуальная панель 2.1.0, автозапуск после входа в Windows, ручные GUI-проверки, Windows 10/другие сборки Windows 11.
