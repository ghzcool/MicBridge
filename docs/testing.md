# Сборка и проверка MicBridge

Документ содержит актуальные команды сборки, матрицу проверок и фактические результаты последней проверки (версия **1.3.0**). Устаревшие результаты удаляются.

## 1. Окружение

- ОС: Windows 11 Enterprise 22000, x64, PowerShell; пользователь — не администратор, установка/настройка драйвера выполняются через UAC.
- .NET SDK 8: в `PATH` только SDK 6.0.428; полный .NET 8 SDK 8.0.426 — `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe` (скрипты ищут автоматически; можно задать `DOTNET8_DOTNET`). NuGet/Maven доступны.
- JDK 21: `C:\Android\jdk21`; Android SDK: `C:\Android\Sdk` (platform `android-35`, build-tools `35.0.0`), Gradle 8.9, ADB `C:\adb\adb.exe`. Android-эмулятор в проверках v1.1–v1.3 **не запускался** по просьбе пользователя.
- Аудиоустройства на момент проверки v1.3.0:
  - установлен **MicBridge Virtual Microphone** (UnitraMic v0.1.0): `ROOT\VIRTUALAUDIODRIVER\0000`, служба `VirtualAudioDriver`, OEM-пакет `C:\Windows\INF\oem199.inf`; endpoints `Speakers (Unitra Virtual Audio Cable)` (render) и `Microphone Array (Unitra Virtual Audio Cable)` (capture);
  - **default playback** — `Mi TV (NVIDIA High Definition Audio)` (физическое; guard не даёт ему стать `Speakers (Unitra Virtual Audio Cable)`); **default capture** — `Microphone Array (Unitra Virtual Audio Cable)`;
  - также присутствуют Steam Streaming Microphone/Speakers (только fallback); VB-Cable не установлен.

## 2. Сборка

### Windows-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

Результат: `dist\windows\MicBridge.exe` — self-contained single-file win-x64, **66 313 342 байта**, SHA-256 `CEC29DE671BE7AA08E80FB5BE29120D463ABFECFD017305D809A6A88E153F05C`, `--version` → `MicBridge 1.3.0`. Параметры: `-SkipTests`, `-SkipPublish`, `-Configuration Release`, `-OutDir <путь>` (удобно, если `dist\windows\MicBridge.exe` занят запущенным экземпляром). Перед публикацией в `dist\windows` запущенный `MicBridge.exe` нужно закрыть.

### Установщик виртуального микрофона

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

Результат: `dist\windows\MicBridge.Setup.exe` — self-contained single-file win-x64, **66 220 418 байт**, SHA-256 `70A276C18289C6DEE6B6DC223AB605C46F8FDF04BFDB797480DC88E9F86CB939`, FileVersion `1.3.0.0`, манифест `requireAdministrator`/`PerMonitorV2`/`supportedOS`. Скрипт запускает 130 unit-тестов, публикует в `artifacts\installer\publish\` и копирует только `MicBridge.Setup.exe` (не трогая `MicBridge.exe`).

### Android-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Результат: `dist\android\MicBridge.apk` — debug-сборка 1.3.0 (`versionCode 3`), **19 204 520 байт**, SHA-256 `207C26066F987F36974227530B5F0D9E30E3E07FCCA301B5F5CC73D445F18C56`. Ручная сборка: `gradle -p android testDebugUnitTest` / `assembleDebug` с `JAVA_HOME=C:\Android\jdk21`, `ANDROID_HOME=C:\Android\Sdk`.

## 3. Автоматические тесты и стенды

| Что проверяется | Команда | Ожидаемый результат | Фактический результат |
|---|---|---|---|
| Windows: unit-тесты (протокол+`pcAudio`, QR, IP, PCM, настройки, локализация 103×13, выбор пары микрофона, `DefaultPlaybackGuard`/селектор, апдейтер), публикация exe | `powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1` | все тесты пройдены | **пройдено**: 379/379 (271 прежних + 36 `DefaultPlaybackGuardTests` + 72 `UpdateTests`), 0 падений; повторено оркестратором; `MicBridge.exe` 66 313 342 байта, хэш совпал |
| Windows: реальный no-feedback тест (микрофон + «Звук ПК») | `artifacts\windows` harness (main/forced/startup; сервер без `MICBRIDGE_PC_AUDIO_DEVICE`): клиент шлёт `AUDIO` 440 Гц в UnitraMic и `SPEAKER 1`; принятые `PC_AUDIO` анализируются | в `PC_AUDIO` нет тона 440 Гц; default playback физический | **пройдено**: 8/8 в каждом из 3 сценариев; 125 кадров `AUDIO` 440 Гц → 182 кадра `PC_AUDIO`: пик 0,000000, RMS 0,000000, Гёрцель 440/660/1000 = 0,000000; при принудительном default `Unitra` до `SPEAKER 1` и до старта сервера guard вернул `Mi TV` (журнал), в `PC_AUDIO` нули (`pc_audio_no_feedback_*`) |
| Windows: реальный E2E микрофона через UnitraMic | `MicBridge.exe` + TCP-harness, запись с `Microphone Array (Unitra Virtual Audio Cable)` | 15/15 | **пройдено**: 15/15 (`version=1.3.0`, тон 440 Гц RMS 0,3535/пик 0,5000 (0,5000305)/440,1 Гц, Гёрцель 440=0,5000, тишина RMS 0,000010; `e2e_unitra_result.json`) |
| Windows: E2E `pcAudio` (позитивный, env-override) и ошибка захвата | `artifacts\windows\pc_audio_harness\bin\Release\net8.0-windows\MicBridge.PcAudioHarness.exe --host 127.0.0.1 --port <port> --out artifacts\windows` (и `--mode error`) | 25/25 и 6/6 | **пройдено**: 25/25 (300 кадров, RMS 0,3536/пик 0,5000/440,2 Гц, `Seq` 0…308, ACK `version=1.3.0`), 6/6 (`pc_audio_result.json`, `pc_audio_error_result.json`) |
| Windows: панель, UI, локализация | `artifacts\windows\pc_audio_panel_scenario.ps1`, `ui_scenarios.ps1`, `loc_screenshots.ps1` | 7/7, 15/15, 13/13 | **пройдено**: панель 7/7 (700×1550, ошибка порта 700×1578), UI 15/15 (изолированный порт 47808), локализация 13/13 (103 ключа × 13, порт 47809; ошибки de 700×1634 / hi 700×1606 без обрезаний) |
| Windows: реальная проверка обновлений | `dist\windows\MicBridge.exe --check-updates` | запрос к GitHub API, корректный вердикт | **пройдено**: `MicBridge 1.3.0: Установлена последняя версия` (последний релиз GitHub — v1.2.0 < 1.3.0; `artifacts/windows/update_check_real.txt`). Фактическая загрузка/замена exe на новом релизе — начиная с v1.4.0; unit-тесты с подменённым HTTP (72) покрывают download/SHA-256/mismatch/forbidden URL/скрипт |
| Установщик: unit-тесты (ресурсы/SHA-256, подпись, CLI, локализация, статус/конфликт, guard default playback, версия 1.3.0) | `powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1` | 130/130 | **пройдено**: 130/130, 0 падений; повторено оркестратором; `MicBridge.Setup.exe` 66 220 418 байт |
| Установщик: живой guard default playback (UAC) | временно `SetDefaultEndpoint` → `Speakers (Unitra Virtual Audio Cable)`; `MicBridge.Setup.exe --install --silent`; проверить default | код 0, default снова физический | **пройдено**: exit 0; в журнале `Default playback guard: current='Speakers (Unitra Virtual Audio Cable)' → decision=SwitchToPhysical, target='Mi TV (NVIDIA High Definition Audio)'`; все роли eConsole/eMultimedia/eCommunications `hr=0`; default стал `Mi TV`, `verified=True` |
| Android: unit-тесты (протокол, QR, локализация, «Звук ПК», апдейтер) | `scripts\build-android.ps1 -WithTests` | 91/91 | **пройдено**: 91/91 (`ProtocolTest` 25, `QrParserTest` 17, `LocalizationTest` 14, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19), 0 падений; повторено оркестратором |
| Android: полнота локализации | `scripts\verify-android-localization.ps1` | `RESULT: OK` | **пройдено**: 146 ключей × 14 файлов, 24 `.kt` без кириллицы, 0 неиспользуемых (`artifacts/android/localization-verify.txt`) |

## 4. Матрица ручной/интеграционной проверки

### 4.1. Windows

Подготовка: `MicBridge.Setup.exe` → UAC → «Установить»; запустить `MicBridge.exe --show`; разрешить частные сети. В панели — `MicBridge Virtual Microphone` / `Microphone Array (Unitra Virtual Audio Cable)`, IP `192.168.1.35` (или актуальный), порт `47800`.

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| W1 | Запуск в трее | Запустить `MicBridge.exe` без аргументов | Нет главного окна; иконка в трее; порт слушается |
| W2 | Панель | Клик по иконке или `--show` | Статус, сервер, «Звук на телефон», микрофон, «Обновления», данные подключения, QR, «Выход» |
| W3 | Сервер вкл/выкл | Переключатель «Сервер» дважды | Порт перестаёт/начинает слушаться |
| W4 | QR-код | Декодировать QR со скриншота | `micbridge://connect?ip=<IP>&port=<порт>&v=1` |
| W5 | Микрофон через свой драйвер | TCP-клиент: `HELLO` → `STATE 1` → `AUDIO` 440 Гц → `STATE 0` → `BYE`; запись с `Microphone Array (Unitra Virtual Audio Cable)` | В журнале выбран `MicBridge Virtual Microphone`; тон ~0,5; после `STATE 0` тишина |
| W6 | Занятый слот | Второй клиент шлёт `HELLO` | `busy`, первая сессия жива |
| W7 | Heartbeat | Простой > 6 с | `PING` каждые 2 с; без `PONG` закрытие через ~6 с |
| W8 | Повторное подключение | После `BYE` подключиться снова | Тон 660 Гц проходит, затем тишина |
| W9 | Потеря связи | Резко закрыть сокет | Слот свободен, в виртуальном микрофоне тишина |
| W10 | Выход | «Выход» в панели | Процесс завершён, порт свободен |
| W11 | Ошибка аудиобэкенда | `MICBRIDGE_SIMULATE_NO_MIC=1` | Сервер не стартует, ошибка с подсказкой установить `MicBridge.Setup.exe`/Steam/VB-Cable |
| W12 | Fallback без своего драйвера | ПК без UnitraMic, но со Steam/VB-Cable | Выбирается Steam или VB-Cable (unit-тесты; вживую проверен Steam-fallback) |
| W13 | «Звук на телефон» из панели/с телефона | Тумблер в панели, `SPEAKER 1/0` | `SPEAKER_STATUS`, `PC_AUDIO` только при `enabled:true`, синхронизация |
| W14 | Ошибка захвата звука ПК | Нет устройства воспроизведения/сбой loopback | `pc_audio_unavailable`, режим выключен |
| W15 | **Эхо: микрофон + «Звук ПК»** | Включить телефонный микрофон (PTT/переключатель) и «Звук ПК»; говорить в телефон; слушать телефон | Голос не возвращается на телефон через «Звук ПК»; в `PC_AUDIO` нет тона микрофона; default playback в Windows — физическое устройство |
| W16 | Установка виртуального микрофона | `MicBridge.Setup.exe` → UAC → «Установить» | Устройства Unitra появились, статус «Установлен», default playback не Unitra |
| W17 | Удаление/повторная установка | `--uninstall --silent`, затем `--install --silent` | 0 и 0; устройства/пакет исчезли и появились; default playback физический |
| W18 | Конфликт HWID | Чужой драйвер на `ROOT\VirtualAudioDriver` | Код 20, ничего не меняется (unit-тесты; вживую не воспроизводилось) |
| W19 | Проверка обновлений | Кнопка «Проверить обновления» / `--check-updates` | При наличии новой версии — статус «Доступно обновление vX.Y.Z»; при актуальной — «Установлена последняя версия»; при ошибке сети — сообщение |
| W20 | Установка обновления Windows | На релизе новее 1.3.0 нажать «Установить» | Загрузка с прогрессом, SHA-256 совпадает, приложение закрывается, helper заменяет exe, запускается новая версия; при недоступной записи — ошибка и «Открыть релиз» (проверяется начиная с v1.4.0) |

### 4.2. Android (реальный телефон; эмулятор не используется)

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| A1 | Установка и запуск | Установить APK 1.3.0 | Экран подключения, версия 1.3.0, нет краша |
| A2 | Валидация полей | Пустой IP, порт `0`/`99999` | Понятная ошибка |
| A3 | Разрешения | Отказ в `RECORD_AUDIO` / `CAMERA` / `POST_NOTIFICATIONS` | Сообщения; отказ в уведомлениях не блокирует подключение |
| A4 | Ошибка подключения | Неверный порт/IP | Сообщение через ~5 с, без краша |
| A5 | Сканер QR | Навести на QR из панели Windows | IP/порт подставлены |
| A6 | Парсинг QR | Unit-тесты | Корректные строки дают IP/порт |
| A7 | Подключение к Windows 1.3.0 | LAN-IP/порт или QR | «Подключено», имя ПК, статус в Windows |
| A8 | Три страницы и свайп | Свайп/вкладки | PTT, Микрофон, Звук ПК; без вертикального скролла |
| A9 | Push-to-talk | Удерживать, слегка двигая пальцем | Микрофон не выключается, страница не листается; `STATE 1`/`AUDIO`; после отпускания `STATE 0`, тишина |
| A10 | Микрофон-переключатель | Два нажатия | `STATE 1`, затем `STATE 0` |
| A11 | Сброс микрофона при смене страницы | Включить и свайпнуть | `STATE 0` |
| A12 | Отключение | «Отключиться»/«Назад»/уведомление | `BYE`, возврат на экран подключения |
| A13 | Обрыв со стороны сервера | Закрыть Windows-приложение | Возврат на экран подключения с сообщением |
| A14 | Фон/экран | Свернуть/выключить экран при активной сессии | Сессия и микрофон работают, уведомление «Подключено: <ПК>» |
| A15 | Уведомление | «Отключиться» в уведомлении | Сессия и сервис остановлены, уведомление исчезло |
| A16 | «Звук ПК» с телефона | Страница «Звук ПК» → кнопка | `SPEAKER 1` → звук ПК играет; повторное нажатие выключает |
| A17 | «Звук ПК» из панели Windows | Тумблер «Звук на телефон» | Телефон играет, кнопка/чип обновляются |
| A18 | Независимость режимов | Включить «Звук ПК», перелистнуть | Звук ПК играет, чип виден; микрофон выключен при смене страницы |
| A19 | Ошибка звука ПК | Сервер с недоступным устройством | Режим выключен, локализованная ошибка |
| A20 | Старый Windows-сервер | Без `pcAudio` | «Не поддерживается», кнопка неактивна |
| A21 | Свайп задачи из недавних | Убрать из недавних | Сервис и сессия живы до отключения/ошибки |
| A22 | Локализованные экраны | Язык системы | Язык системы/английский; тексты не обрезаны; `zh-Hant` → английский |
| A23 | Голос в Windows-программе | Discord/OBS/Zoom с `Microphone Array (Unitra Virtual Audio Cable)` | Голос с телефона слышен; при включённом «Звуке ПК» эха нет (W15) |
| A24 | **Проверка обновлений Android** | Кнопка «Проверить обновления» / автопроверка | При актуальной версии — «последняя версия»; при выходе новой — карточка «Доступно обновление vX.Y.Z» |
| A25 | **Скачивание и установка APK** | Нажать «Скачать и установить» на новом релизе | Прогресс, SHA-256 совпадает, открывается системный установщик; при запрете неизвестных источников — открывается настройка, после разрешения установка продолжается |
| A26 | Обновление при активной сессии | Выйти на экран подключения, установить обновление | Установка доступна только вне сессии; после установки приложение 1.3.0+ запускается |

## 5. Известные ограничения проверок

- **Android-устройство**: эмулятор не запускался; на реальном телефоне в 1.1–1.3 не проверялись `AudioTrack`, foreground service/уведомление, три страницы, PTT-защита, обмен `pcAudio` с Windows, а также апдейтер (реальный запрос к GitHub, скачивание, SHA-256 mismatch, системный установщик, «неизвестные источники», карточка обновлений в 13 языках).
- **Windows-самообновление**: проверены 72 unit-теста с подменённым HTTP (заголовки, digest/`SHA256SUMS.txt`, download, SHA-256 mismatch, forbidden URL, helper-скрипт) и реальный `--check-updates`; фактическая замена exe через helper на новом GitHub-релизе будет проверена на v1.4.0+ (текущий последний релиз v1.2.0 старше 1.3.0).
- **Установщик**: живой guard default playback (1.3.0) проверен; полный цикл установка/удаление/переустановка проверялся на 1.2.0 (логика удаления не менялась); сценарий перезагрузки (код 10), реальный конфликт HWID и визуальные клики в окне не проверялись вживую.
- **Драйвер**: сторонний подписанный UnitraMic v0.1.0 (MIT); endpoints в Windows называются `Unitra Virtual Audio Cable`. Собственный драйвер MicBridge — план (аттестационная подпись Microsoft).
- **ПК без Steam**: не проверялся отдельно; на тестовом ПК Steam-драйверы присутствуют, но приложение выбирает UnitraMic (подтверждено журналом).
- **Звук ПК**: позитивный E2E — на виртуальном устройстве через `MICBRIDGE_PC_AUDIO_DEVICE`; no-feedback тесты — на реальном default-пути (физический `Mi TV`). Ветка не-48 кГц/многоканальных форматов в E2E не проверялась.
- VB-Cable, физическое отключение аудиоустройств, ручной клик по иконке трея — не проверялись; изменение Mute/громкости затрагивает пару виртуального микрофона.

## 6. Фактические результаты последней проверки (v1.3.0)

### Windows-приложение 1.3.0

- Сборка: `scripts\build-windows.ps1` — **успешно**, **379/379** unit-тестов (271 прежних + 36 `DefaultPlaybackGuardTests` + 72 `UpdateTests`), 0 падений; exe `dist\windows\MicBridge.exe` — 66 313 342 байта, SHA-256 `CEC29DE671BE7AA08E80FB5BE29120D463ABFECFD017305D809A6A88E153F05C`; повторная сборка оркестратором дала тот же файл и хэш, `--version` → `MicBridge 1.3.0`.
- **No-feedback (8/8 в каждом из трёх сценариев; `pc_audio_no_feedback_*`)**:
  - основной: default playback до/после — `Mi TV (NVIDIA High Definition Audio)`; 125 кадров `AUDIO` с тоном 440 Гц отправлены в UnitraMic при включённом микрофоне и `SPEAKER 1`; принято 182 кадра `PC_AUDIO` — **пик 0,000000, RMS 0,000000, Гёрцель 440/660/1000 = 0,000000**;
  - forced: default принудительно сделан `Speakers (Unitra Virtual Audio Cable)` перед `SPEAKER 1` → guard вернул `Mi TV`, в журнале переключение, в `PC_AUDIO` нули;
  - startup: default принудительно сделан Unitra перед стартом сервера → guard вернул `Mi TV` при старте, в `PC_AUDIO` нули.
- E2E микрофона через UnitraMic **15/15**: `version=1.3.0`, выбран встроенный `MicBridge Virtual Microphone`; тон 440 Гц — RMS 0,3535, пик 0,5000 (0,5000305), частота 440,1 Гц, Гёрцель 440=0,5000; после `STATE 0`/обрыва тишина (RMS 0,000010); после переподключения 660 Гц; `e2e_unitra_result.json`.
- `pcAudio` E2E **25/25**: ACK `version=1.3.0`, 300 кадров, тон RMS 0,3536/пик 0,5000/440,2 Гц, `Seq` 0…308; ошибка захвата **6/6**; панель **7/7** (700×1550); UI **15/15** (порт 47808); локализация **13/13** (103 ключа × 13, порт 47809).
- Обновления: `--check-updates` → «MicBridge 1.3.0: Установлена последняя версия» (GitHub latest v1.2.0); 72 unit-теста апдейтера с подменённым HTTP; фактическая замена exe — начиная с v1.4.0.

### Установщик 1.3.0

- Сборка: **130/130** unit-тестов, exe 66 220 418 байт, SHA-256 `70A276C18289C6DEE6B6DC223AB605C46F8FDF04BFDB797480DC88E9F86CB939`.
- Живой guard default playback (UAC): default принудительно → `Speakers (Unitra Virtual Audio Cable)`; `MicBridge.Setup.exe --install --silent` → код **0**; журнал: `Default playback guard: current='Speakers (Unitra Virtual Audio Cable)' → decision=SwitchToPhysical, target='Mi TV (NVIDIA High Definition Audio)'`, `SetDefaultEndpoint` для ролей 0/1/2 — `hr=0`, итог `verified=True`; default playback стал `Mi TV`, default capture остался `Microphone Array (Unitra Virtual Audio Cable)`.
- Ранее (1.2.0, та же логика установки/удаления): `--status --json` → 0, повторный `--install` → 0, `--uninstall --silent` → 0 (устройство, endpoints, `oem199.inf` удалены; запись службы может остаться до перезагрузки), `--install` после удаления → 0 (endpoints за ~1 с), `--status --json` → 0.

### Android 1.3.0

- Сборка: **91/91** unit-тест (`ProtocolTest` 25, `QrParserTest` 17, `LocalizationTest` 14, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19), 0 падений; APK 19 204 520 байт, SHA-256 `207C26066F987F36974227530B5F0D9E30E3E07FCCA301B5F5CC73D445F18C56`; `aapt2` подтверждает versionCode 3/versionName 1.3.0, `REQUEST_INSTALL_PACKAGES`, `FileProvider`/`file_paths`.
- Локализация: **146 ключей × 14 файлов**, `verify-android-localization.ps1` — `RESULT: OK`.
- На реальном устройстве/эмуляторе не проверялось (см. раздел 5).

### Релиз v1.3.0

- `MicBridge.exe` — 66 313 342 байта, SHA-256 `cec29de671be7aa08e80fb5be29120d463abfecfd017305d809a6a88e153f05c`;
- `MicBridge.Setup.exe` — 66 220 418 байт, SHA-256 `70a276c18289c6dee6b6dc223ab605c46f8fdf04bfdb797480dc88e9f86cb939`;
- `MicBridge-1.3.0-windows-x64.zip` — 121 375 114 байт, SHA-256 `deae7ced1a16a0a377833c718425acb2cc936ae10ccdc2606f069daee837695d`;
- `MicBridge-1.3.0-android.apk` — 19 204 520 байт, SHA-256 `207c26066f987f36974227530b5f0d9e30e3e07fcca301b5f5cc73d445f18c56`;
- `SHA256SUMS.txt` — контрольные суммы всех четырёх ассетов.

### Итог

- Готово к использованию: `MicBridge.exe` 1.3.0 + `MicBridge.Setup.exe` 1.3.0 (установщик уже применён на тестовом ПК, драйвер установлен), `MicBridge-1.3.0-android.apk`.
- Подтверждено на живой системе: отсутствие цифрового эха при одновременном микрофоне и «Звуке ПК», guard default playback в приложении и установщике, звук через UnitraMic, регрессия и локализация; обновления — unit-тесты + реальная проверка API.
- Требует проверки пользователем: Android 1.3.0 на реальном телефоне (обновление из приложения, фон, «Звук ПК» без эха, PTT), а также фактическое самообновление Windows на следующем релизе (v1.4.0+).
