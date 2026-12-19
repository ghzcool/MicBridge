# Сборка и проверка MicBridge

Документ содержит актуальные команды сборки, матрицу проверок и фактические результаты последней проверки (Windows **1.2.0**, Android **1.1.0**). Устаревшие результаты удаляются.

## 1. Окружение

- ОС: Windows 11 Enterprise 22000, x64, PowerShell; пользователь — не администратор, установка драйвера выполнялась через UAC-повышение.
- .NET SDK 8: в `PATH` только SDK 6.0.428; полный .NET 8 SDK 8.0.426 — `%USERPROFILE%\Solasta2RU\tools\dotnet8\dotnet.exe` (скрипты ищут его автоматически; можно задать `DOTNET8_DOTNET`). Кэш NuGet и сеть NuGet/Maven доступны.
- JDK 21: `C:\Android\jdk21`; Android SDK: `C:\Android\Sdk` (платформа `android-35`, build-tools `35.0.0`), Gradle 8.9, ADB `C:\adb\adb.exe`. Android-эмулятор в проверках v1.1/v1.2 **не запускался** по просьбе пользователя.
- Виртуальные аудиоустройства на момент проверки v1.2.0:
  - установлен встроенный драйвер **MicBridge Virtual Microphone** (UnitraMic v0.1.0): устройство `ROOT\VIRTUALAUDIODRIVER\0000`, служба `VirtualAudioDriver`, OEM-пакет `C:\Windows\INF\oem199.inf`; фактические endpoints — `Speakers (Unitra Virtual Audio Cable)` (render) и `Microphone Array (Unitra Virtual Audio Cable)` (capture);
  - также присутствуют `Steam Streaming Microphone`/`Steam Streaming Speakers` (используются только как fallback, если драйвер MicBridge не установлен);
  - VB-Audio Virtual Cable не установлен; устройство воспроизведения по умолчанию — `Mi TV (NVIDIA High Definition Audio)`.

## 2. Сборка

### Windows-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

Результат: `dist\windows\MicBridge.exe` — self-contained single-file win-x64, **66 283 092 байта**, SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8`, `--version` → `MicBridge 1.2.0`. Скрипт запускает unit-тесты, затем публикацию; параметры `-SkipTests`, `-SkipPublish`, `-Configuration Release`. Перед пересборкой запущенный `MicBridge.exe` нужно закрыть.

### Установщик виртуального микрофона

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

Результат: `dist\windows\MicBridge.Setup.exe` — self-contained single-file win-x64, **66 214 588 байт**, SHA-256 `E6A30708F7C582B98FACA0D8753064677D109B01FD2C30FDEAA7FA127C139EEE`, FileVersion `1.2.0.0`, манифест `requireAdministrator`/`PerMonitorV2`/`supportedOS`. Скрипт запускает 80 unit-тестов, публикует в `artifacts\installer\publish\` и копирует только `MicBridge.Setup.exe`, не трогая `MicBridge.exe`. Параметры: `-SkipTests`, `-SkipPublish`, `-Configuration Release`.

### Android-приложение

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Результат: `dist\android\MicBridge.apk` — debug-сборка 1.1.0 (`versionCode 2`), **19 132 984 байта**, SHA-256 `70932CF2530C24E2AB28BD0074C7E582D78C84A6A1ED9F77FE085D6749CEF342` (в v1.2.0 не пересобиралась). Ручная сборка: `gradle -p android testDebugUnitTest` / `assembleDebug` с `JAVA_HOME=C:\Android\jdk21`, `ANDROID_HOME=C:\Android\Sdk`.

## 3. Автоматические тесты и стенды

| Что проверяется | Команда | Ожидаемый результат | Фактический результат |
|---|---|---|---|
| Windows: unit-тесты (протокол+`pcAudio`, QR, IP, PCM, настройки, локализация 87×13, выбор пары виртуального микрофона), публикация exe | `powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1` | все тесты пройдены, exe опубликован | **пройдено**: 271/271 (242 прежних + 29 `VirtualMicPairSelectorTests`), 0 падений; повторено агентом и оркестратором (сборка); `MicBridge.exe` 66 283 092 байта |
| Установщик: unit-тесты (ресурсы/SHA-256, `WinVerifyTrust`, CLI, локализация, классификатор статуса/конфликта/легаси-имён, smoke `GetStatus`), публикация exe | `powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1` | все тесты пройдены, exe опубликован | **пройдено**: 80/80, 0 падений; повторено оркестратором; `MicBridge.Setup.exe` 66 214 588 байт |
| Windows: реальный E2E микрофона через встроенный UnitraMic | `MicBridge.exe` + `artifacts\windows\harness` (TCP-клиент шлёт `AUDIO`; запись с `Microphone Array (Unitra Virtual Audio Cable)`) | тон 440/660 Гц проходит, после `STATE 0` тишина, выбран UnitraMic | **пройдено**: 15/15 (`e2e_unitra_result.json`, `e2e_unitra_log.txt`, `e2e_unitra_capture.wav`, `e2e_unitra_server_log.txt`) |
| Windows: E2E `pcAudio` (тон 440 Гц в `Speakers (Steam Streaming Microphone)` → `PC_AUDIO`), ошибка захвата | `artifacts\windows\pc_audio_harness\bin\Release\net8.0-windows\MicBridge.PcAudioHarness.exe --host 127.0.0.1 --port <port> --out artifacts\windows` (и `--mode error` для сервера с `MICBRIDGE_PC_AUDIO_DEVICE=__nonexistent__`) | 25/25 и 6/6 | **пройдено**: 25/25 (`pc_audio_result.json`, ACK `version=1.2.0`, `virtualMic=MicBridge Virtual Microphone`, 297 кадров, тон RMS 0,3536/пик 0,5000/частота 440,2 Гц), 6/6 (`pc_audio_error_result.json`) |
| Windows: сценарий панели «Звук на телефон» | `powershell -ExecutionPolicy Bypass -File artifacts\windows\pc_audio_panel_scenario.ps1` | 7/7 | **пройдено**: 7/7 (`pc_audio_panel_result.json`) |
| Windows: регрессия микрофонного E2E (Steam fallback) и UI-сценариев | harness + `artifacts\windows\ui_scenarios.ps1` | 15/15 и 15/15 | **пройдено** (`e2e_result.json` 15/15, `ui_scenarios.json` 15/15) |
| Windows: локализация 13 языков (панель, ошибки, подсказки) | `powershell -ExecutionPolicy Bypass -File artifacts\windows\loc_screenshots.ps1`; `python artifacts\windows\loc_server_messages.py` | 13/13 | **пройдено**: `loc_screenshots.json` 13/13, `loc_<код>.png`, `loc_en.png` с «MicBridge Virtual Microphone» и `Microphone Array (Unitra Virtual Audio Cable)` |
| Windows: журнал STATE | `python artifacts\windows\mic_state_probe.py` | записи переходов | **пройдено** (`mic_state_log.txt`) |
| Android: unit-тесты протокола, QR, локализации, машины состояний «Звука ПК» | `scripts\build-android.ps1 -WithTests` | 71/71 | **пройдено**: 71/71 (0 падений; сборка в v1.2.0 не менялась) |
| Android: полнота локализации | `powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1` | `RESULT: OK` | **пройдено**: 127 ключей × 14 файлов, `artifacts/android/localization-verify.txt` |

### Живая проверка установщика (выполнена оркестратором с UAC)

```powershell
# --status --json → 0; --install --silent (уже установлен) → 0; --uninstall --silent → 0;
# --status --json (после удаления) → 1; --install --silent → 0; --status --json → 0
```

| Шаг | Код | Фактический результат |
|---|---:|---|
| `--status --json` (установлен) | 0 | `installed:true`, `devicePresent:true`, `deviceIsUnitra:true`, `deviceStarted:true`, `endpoints{unitraSpeaker:true, unitraMicrophone:true}`, `unitraOemInfs:["C:\\Windows\\INF\\oem199.inf"]`, `resourcesValid:true`, `signatureValid:true`, `conflict:false` |
| `--install --silent` (уже установлен) | 0 | «Виртуальный микрофон MicBridge уже установлен. Перезапустите MicBridge, если он уже запущен.» |
| `--uninstall --silent` | 0 | устройство `ROOT\VIRTUALAUDIODRIVER\0000` и `oem199.inf` удалены, endpoints исчезли; запись службы `VirtualAudioDriver` может остаться до перезагрузки (не ошибка) |
| `--status --json` (после удаления) | 1 | `installed:false`, `devicePresent:false`, `endpoints` оба `false`, `unitraOemInfs:[]` (код 1 по таблице — «не установлен») |
| `--install --silent` (после удаления) | 0 | пакет `oem199.inf` и устройство созданы заново, endpoints появились за ~1 с |
| `--status --json` (после переустановки) | 0 | `installed:true`, endpoints `true`, устройство запущено, `signatureValid:true` |

Журнал: `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log`. Подробности CLI/кодов — в `docs/virtual-microphone.md` и `installer/README.md`.

## 4. Матрица ручной/интеграционной проверки

### 4.1. Windows

Подготовка: один раз установить виртуальный микрофон (`MicBridge.Setup.exe` → UAC), затем запустить `dist\windows\MicBridge.exe --show`; при запросе брандмауэра разрешить частные сети. В панели должен быть выбран IP `192.168.1.35` (или актуальный LAN-IP), порт `47800`, строка «Виртуальный микрофон» — `MicBridge Virtual Microphone` / `Microphone Array (Unitra Virtual Audio Cable)`.

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| W1 | Запуск в трее | Запустить `MicBridge.exe` без аргументов | Нет главного окна; в трее иконка; порт слушается |
| W2 | Всплывающее меню | Клик по иконке или `--show` | Панель со статусом, переключателем сервера, «Звук на телефон», данными подключения, QR, «Выход» |
| W3 | Сервер вкл/выкл | Переключатель «Сервер» дважды | Порт перестаёт/начинает слушаться |
| W4 | QR-код | Декодировать QR со скриншота | `micbridge://connect?ip=<IP>&port=<порт>&v=1` |
| W5 | Микрофон через свой драйвер | TCP-клиент: `HELLO` → `HELLO_ACK ok:true` → `STATE 1` → `AUDIO` тона 440 Гц → `STATE 0` → `BYE`; запись с `Microphone Array (Unitra Virtual Audio Cable)` | В журнале выбран `MicBridge Virtual Microphone` (UnitraMic), не Steam; тон с амплитудой ~0,5; после `STATE 0`/обрыва тишина |
| W6 | Занятый слот | Второй клиент шлёт `HELLO` | `HELLO_ACK ok:false, error:"busy"`, первая сессия жива |
| W7 | Heartbeat | Простой > 6 с | `PING` каждые 2 с; без `PONG` закрытие через ~6 с |
| W8 | Повторное подключение | После `BYE` подключиться снова | Тон 660 Гц проходит, после выключения тишина |
| W9 | Потеря связи | Резко закрыть сокет | Слот свободен, в виртуальном микрофоне тишина |
| W10 | Выход | «Выход» в панели | Процесс завершён, порт свободен |
| W11 | Ошибка аудиобэкенда | `MICBRIDGE_SIMULATE_NO_MIC=1` | Сервер не стартует, ошибка с подсказкой установить `MicBridge.Setup.exe` / Steam / VB-Cable |
| W12 | Fallback без своего драйвера | ПК без установленного UnitraMic, но со Steam | Выбирается `Steam Streaming Microphone`; при наличии VB-Cable без Steam/Unitra — `VB-Audio Virtual Cable` (unit-тесты) |
| W13 | «Звук на телефон» из панели/с телефона | Тумблер в панели, `SPEAKER 1/0` от клиента | `SPEAKER_STATUS`, `PC_AUDIO` только при `enabled:true`; тумблер и телефон синхронизированы |
| W14 | Ошибка захвата звука ПК | Нет устройства воспроизведения/сбой loopback | `pc_audio_unavailable`, режим выключен, приложение живо |
| W15 | Установка виртуального микрофона | `MicBridge.Setup.exe` → UAC → «Установить» | Устройства `Speakers (Unitra Virtual Audio Cable)` и `Microphone Array (Unitra Virtual Audio Cable)` появились; статус «Установлен» |
| W16 | Удаление/повторная установка | `--uninstall --silent` (или кнопка «Удалить»), затем `--install --silent` | Удаление → 0, устройства и пакет исчезли; повторная установка → 0, звук снова проходит |
| W17 | Конфликт HWID | На ПК уже стоит чужой драйвер с `ROOT\VirtualAudioDriver` | Установщик возвращает 20 и ничего не меняет (unit-тесты классификатора; вживую не воспроизводилось) |

### 4.2. Android (реальный телефон; эмулятор не используется)

| № | Проверка | Как проверить | Критерий |
|---:|---|---|---|
| A1 | Установка и запуск | `adb install -r` или вручную | Экран подключения, версия 1.1.0, нет краша |
| A2 | Валидация полей | Пустой IP, порт `0`/`99999` | Понятная ошибка, подключение не стартует |
| A3 | Разрешения | Отказ в `RECORD_AUDIO` / `CAMERA` / `POST_NOTIFICATIONS` | Микрофон/камера — сообщение; отказ в уведомлениях не блокирует подключение |
| A4 | Ошибка подключения | Неверный порт/недоступный IP | Сообщение через ~5 с, без краша |
| A5 | Сканер QR | Навести камеру на QR из панели Windows | IP/порт подставляются в поля |
| A6 | Парсинг QR | Unit-тесты `QrParserTest` | Корректные строки дают IP/порт |
| A7 | Подключение к Windows 1.2.0 | LAN-IP/порт вручную или QR | Экран «Подключено», имя ПК в шапке, в Windows статус «Подключён» |
| A8 | Три страницы и свайп | Свайп влево/вправо или вкладки | «Push-to-talk», «Микрофон», «Звук ПК»; 3 точки; без вертикального скролла |
| A9 | Push-to-talk | Удерживать кнопку, слегка двигая пальцем | Микрофон не выключается, страница не перелистывается; в Windows `STATE 1`/`AUDIO`, после отпускания `STATE 0` и тишина |
| A10 | Микрофон-переключатель | Нажать кнопку на странице «Микрофон» дважды | `STATE 1` без удержания, затем `STATE 0` |
| A11 | Сброс микрофона при смене страницы | Включить микрофон и свайпнуть | Микрофон выключается (`STATE 0`) |
| A12 | Отключение | «Отключиться», «Назад» или действие в уведомлении | `STATE 0`/`SPEAKER 0` при необходимости, `BYE`; возврат на экран подключения |
| A13 | Обрыв со стороны сервера | Остановить сервер/закрыть Windows-приложение | Возврат на экран подключения с сообщением, звук остановлен |
| A14 | Фон/экран | Свернуть приложение, открыть другое, выключить экран при активной сессии | Сессия и микрофон продолжают работать; уведомление «Подключено: <ПК>»; при возврате — экран «Подключено» |
| A15 | Уведомление | Нажать «Отключиться» в уведомлении | Сессия завершена, сервис остановлен, уведомление исчезло |
| A16 | «Звук ПК» с телефона | Страница «Звук ПК» → большая кнопка | `SPEAKER 1` → статус → звук ПК играет; повторное нажатие выключает |
| A17 | «Звук ПК» из панели Windows | Включить тумблер «Звук на телефон» | Телефон начинает воспроизводить звук, кнопка/чип обновляются |
| A18 | Независимость режимов | Включить «Звук ПК», перелистнуть на «Микрофон»/«Push-to-talk» | Звук ПК продолжает играть, чип в шапке виден; микрофон выключен при смене страницы |
| A19 | Ошибка звука ПК | Сервер с недоступным устройством захвата | Кнопка возвращается в «выкл», локализованная ошибка, приложение живо |
| A20 | Старый Windows-сервер | Сервер без `pcAudio` | Страница «Звук ПК» показывает «не поддерживается» |
| A21 | Свайп задачи из недавних | Убрать приложение из недавних | Сервис и сессия продолжают работать до отключения/ошибки |
| A22 | Локализованные экраны | Язык системы поддерживаемый/неподдерживаемый | Язык системы либо английский; тексты не обрезаны; `zh-Hant` → английский |
| A23 | Связка с Windows 1.2.0 | Позвонить/записать голос в Discord/OBS через Windows 1.2.0 с установленным MicBridge Virtual Microphone | Голос с телефона слышен в `Microphone Array (Unitra Virtual Audio Cable)`; Steam не нужен (проверить на ПК без Steam, если доступен) |

## 5. Известные ограничения проверок

- **Android-устройство**: эмулятор не запускался; на реальном телефоне в v1.1/v1.2 не проверялись `AudioTrack`, foreground service/уведомление, три страницы, PTT-защита, обмен `pcAudio` с Windows 1.2.0. Ранее Android 1.0.0 подключался к Windows 1.1.0 — совместимость подтверждена журналом.
- **Установщик**: реальная установка, удаление и повторная установка выполнены с UAC; сценарий перезагрузки (код 10), реальный конфликт HWID и визуальные клики в окне не проверялись вживую (логика покрыта unit-тестами, CLI проверен).
- **Драйвер**: используется подписанный сторонний драйвер UnitraMic v0.1.0 (MIT); endpoints в Windows называются `Unitra Virtual Audio Cable`, а не MicBridge. Собственный драйвер MicBridge с аттестационной подписью Microsoft — план (`docs/roadmap.md`).
- **ПК без Steam**: приложение выбирает UnitraMic и не обращается к Steam (подтверждено журналом), но на тестовом ПК Steam-драйвер физически присутствует; чистота на ПК без Steam не проверялась.
- **Звук ПК**: E2E выполнен на виртуальном устройстве `Steam Streaming Microphone` (через `MICBRIDGE_PC_AUDIO_DEVICE`), ветка устройства по умолчанию и не-48 кГц/многоканальные форматы в E2E не проверялись.
- VB-Audio Virtual Cable, физическое отключение аудиоустройств, ручной клик по иконке трея — не проверялись; изменение Mute/громкости затрагивает пару виртуального микрофона (для Unitra после теста `Mute=False`, 0,00 дБ).

## 6. Фактические результаты последней проверки (Windows 1.2.0 / Android 1.1.0)

### Windows 1.2.0

- Сборка: `scripts\build-windows.ps1` — **успешно**, **271/271** unit-тест (0 падений/пропусков; 242 прежних + 29 `VirtualMicPairSelectorTests`), exe `dist\windows\MicBridge.exe` — 66 283 092 байта, SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8`; повторная сборка дала тот же хэш.
- Реальный E2E через UnitraMic (`e2e_unitra_result.json` — **15/15**): в журнале выбран встроенный `MicBridge Virtual Microphone` (`Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)`), fallback Steam не выбирался; тон 440 Гц — 125 кадров за 2375 мс, устойчивое окно 67 680 отсчётов: **RMS 0,3535, пик 0,5000 (0,5000305), частота 439,7 Гц, Гёрцель 440 Гц = 0,5000**; после `STATE 0`/обрыва — тишина (RMS 0,000010, пик 0,000031); после переподключения тон 660 Гц RMS 0,3535/пик 0,5000; Mute/громкость пары до и после: `Mute=False`, 0,00 дБ, Scalar 1,000; скриншоты панели `panel_own_mic.png`, `panel_own_mic_connected.png`, `loc_en.png`.
- Регрессия: `pcAudio` E2E **25/25** (`pc_audio_result.json`: ACK `version=1.2.0`, `virtualMic=MicBridge Virtual Microphone`, 297 кадров, тон RMS 0,3536/пик 0,5000/440,2 Гц), ошибка захвата **6/6**, панель **7/7**, микрофонный Steam-fallback **15/15**, UI **15/15**, локализация **13/13** (`loc_<код>.png`, 87 ключей × 13 языков).
- Установщик 1.2.0: `scripts\build-installer.ps1` — **успешно**, **80/80** тестов, exe 66 214 588 байт, SHA-256 `E6A30708F7C582B98FACA0D8753064677D109B01FD2C30FDEAA7FA127C139EEE`; живая проверка с UAC: `--status --json` → 0 (`installed:true`, endpoints `true`), повторный `--install --silent` → 0, `--uninstall --silent` → 0 (устройство, endpoints и `oem199.inf` удалены; запись службы может остаться до перезагрузки), `--status --json` после удаления → 1 (`installed:false`), `--install --silent` → 0 (endpoints появились за ~1 с), итоговый `--status --json` → 0 (`installed:true`).
- Найденные и исправленные в процессе ошибки: `SetupDiCreateDeviceInfo` с `DICD_GENERATE_ID` требует `DeviceName = "VirtualAudioDriver"` без `ROOT\` (иначе `0xE0000205`); фактические имена endpoints — `Unitra Virtual Audio Cable`, а не `Unitra Speaker`/`Unitra Microphone`; удаление не должно считать ошибкой остаточную запись службы до перезагрузки.
- Релиз v1.2.0: `MicBridge-1.2.0-windows-x64.zip` — 121 337 479 байт, SHA-256 `40e15a9931c03fa432faad49c17e38e706616892efc86f1012557ae977cbbd3c`; `MicBridge-1.1.0-android.apk` — 19 132 984 байта, SHA-256 `70932cf2530c24e2ab28bd0074c7e582d78c84a6a1ed9f77fe085d6749cef342`; внутри ZIP: `MicBridge.exe` (66 283 092 байта, SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8`) и `MicBridge.Setup.exe` (66 214 588 байт, SHA-256 `E6A30708F7C582B98FACA0D8753064677D109B01FD2C30FDEAA7FA127C139EEE`).

### Android 1.1.0

- Сборка: без изменений в v1.2.0; **71/71** unit-тест (`ProtocolTest` 25, `QrParserTest` 17, `LocalizationTest` 13, `PcSpeakerStateTest` 16), APK 19 132 984 байта, SHA-256 `70932CF2530C24E2AB28BD0074C7E582D78C84A6A1ED9F77FE085D6749CEF342`.
- Локализация: **127 ключей × 14 файлов**, `verify-android-localization.ps1` — `RESULT: OK`.
- На реальном устройстве/эмуляторе функции v1.1 (звук ПК, фоновая служба, три страницы, PTT-защита) не проверялись — см. раздел 5.

### Итог

- Готово к использованию: `MicBridge.Setup.exe` (установить один раз) + `MicBridge.exe` 1.2.0; для телефона — `MicBridge.apk` 1.1.0 (обновлять телефон не требуется).
- Подтверждено на живой системе: установка/удаление/повторная установка драйвера, выбор приложением встроенного `MicBridge Virtual Microphone`, прохождение звука с телефона (эмуляция TCP-клиентом) в `Microphone Array (Unitra Virtual Audio Cable)`, обратный звук ПК, регрессия и локализация.
- Требует проверки пользователем: реальный телефон с Android 1.1.0 ↔ Windows 1.2.0 (A1–A23), особенно «Звук ПК», фоновый режим/уведомление, удержание PTT; желательно — на ПК без Steam.
