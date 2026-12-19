# Android-приложение MicBridge

## 1. Расположение и артефакты

- Исходники: `android/` (Gradle-проект, один модуль `app`).
- Готовый APK: `dist/android/MicBridge.apk` (debug-сборка `assembleDebug`, debug-подпись, 19 681 246 байт).
- Скрипт сборки: `scripts/build-android.ps1` (флажок `-WithTests` дополнительно запускает unit-тесты; перед сборкой всегда выполняет проверку локализации).
- Проверка локализации: `scripts/verify-android-localization.ps1`; вывод последнего запуска — `artifacts/android/localization-verify.txt`.
- Артефакты проверок: `artifacts/android/` (скриншоты экранов и ошибок, см. раздел 10).
- Имя приложения: **MicBridge**; `applicationId = "com.micbridge.app"`, `namespace = "com.micbridge.app"`, `versionName = "1.0.0"`, `versionCode = 1`.

## 2. Структура проекта

```
android/
  settings.gradle.kts          репозитории google()/mavenCentral(), модуль :app
  build.gradle.kts             плагины AGP 8.7.3, Kotlin 2.0.21, Compose compiler 2.0.21
  gradle.properties            AndroidX, JVM args, отключён configuration cache
  local.properties             sdk.dir=C:\Android\Sdk
  app/build.gradle.kts         конфигурация модуля и зависимости
  app/src/main/AndroidManifest.xml
  app/src/main/java/com/micbridge/app/
    MainActivity.kt            единственная Activity: edge-to-edge, onStop → фон
    MicBridgeViewModel.kt      UiState в StateFlow, уровень в StateFlow, SharedPreferences, UiMessage
    Localization.kt            UiMessage (Res/Raw), маппинг ошибок, кодов сервера и SessionFailure на R.string
    protocol/Protocol.kt       чистый Kotlin: кадры, заголовок, Seq, HELLO JSON, RMS
    protocol/Endpoint.kt       чистый Kotlin: валидация IP/хоста/порта, разбор QR (коды причин без текста)
    protocol/Errors.kt         чистый Kotlin: ProtocolErrorKind, ServerErrorCode, ServerErrorResolver
    session/MicBridgeSession.kt  TCP-сессия, рукопожатие, чтение, AudioRecord, STATE/AUDIO
    session/SessionFailure.kt  структурированные причины закрытия сессии (без пользовательского текста)
    scanner/QrCodeAnalyzer.kt  ImageAnalysis + ZXing (Y-плоскость)
    ui/Theme.kt                тёмная тема Material 3, палитра, типографика
    ui/UiMessageText.kt        @Composable-резолвер UiMessage через stringResource
    ui/ConnectScreen.kt        экран подключения
    ui/ScannerScreen.kt        экран сканера QR (CameraX PreviewView + ImageAnalysis)
    ui/ConnectedScreen.kt      подключённый экран: шапка, вкладки, HorizontalPager, адаптивные страницы
  app/src/main/res/
    values/strings.xml                    английский базовый набор (100 ключей, fallback)
    values-<язык>/strings.xml             полные переводы (12 языков): ru, es, pt, de, fr, it, tr, zh, ja, ko, hi, id
    values-b+zh+Hant/strings.xml          английский fallback для Traditional Chinese (zh-TW/HK/Hant)
    values/colors.xml, values/themes.xml
    drawable/ic_launcher_foreground.xml, mipmap-anydpi-v26/ic_launcher.xml (адаптивная иконка)
  app/src/test/java/com/micbridge/app/
    LocalizationTest.kt        12 тестов: приоритет кодов ошибок, плейсхолдеры, маппинг на R.string
    protocol/ProtocolTest.kt   18 тестов кодека кадров, видов ошибок и HELLO JSON
    protocol/QrParserTest.kt   17 тестов разбора QR и валидации IP/хоста/порта (коды причин)
```

`protocol/Protocol.kt`, `protocol/Endpoint.kt`, `protocol/Errors.kt` и `session/SessionFailure.kt` не импортируют Android-классы и тестируются обычным JUnit на JVM. В основном Kotlin-коде нет пользовательских текстов и кириллицы.

## 3. Окружение и зависимости

- JDK 21: `C:\Android\jdk21` (`JAVA_HOME`); исходники компилируются с `sourceCompatibility/targetCompatibility = 17` и `jvmTarget = 17`.
- Android SDK: `C:\Android\Sdk` (`ANDROID_HOME`/`ANDROID_SDK_ROOT`), платформа `android-35`, build-tools `35.0.0`.
- Gradle 8.9: `C:\Android\gradle-8.9\bin\gradle.bat`; Gradle wrapper в проекте не используется.
- `compileSdk = 35`, `targetSdk = 35`, `minSdk = 26`.
- Плагины: AGP `8.7.3`, Kotlin Android `2.0.21`, Compose compiler `2.0.21`.
- UI: Compose UI/Graphics/Foundation/Tooling `1.7.5`, Material3 `1.3.1`, `material-icons-extended:1.7.5`, Activity Compose `1.9.3`, Lifecycle `2.8.7` (`lifecycle-runtime-ktx`, `lifecycle-runtime-compose`, `lifecycle-viewmodel-compose`), Core KTX `1.13.1`.
- Сканер QR: CameraX `1.4.1` (`camera-core`, `camera-camera2`, `camera-lifecycle`, `camera-view`) + `com.google.zxing:core:3.5.3`.
- Тесты: JUnit `4.13.2` (`testImplementation`).
- Язык интерфейса выбирается по системной локали Android: 13 языков (`en` базовый/fallback, `ru`, `es`, `pt`, `de`, `fr`, `it`, `tr`, `zh`, `ja`, `ko`, `hi`, `id`), см. раздел 6. Тёмная тема, крупные элементы управления.

## 4. Манифест и разрешения

- Разрешения: `INTERNET`, `ACCESS_NETWORK_STATE`, `RECORD_AUDIO`, `CAMERA`.
- `uses-feature`: `android.hardware.camera` (`required="false"`), `android.hardware.camera.autofocus` (`required="false"`), `android.hardware.microphone` (`required="false"`).
- `MainActivity`: `exported="true"`, `screenOrientation="portrait"`, `windowSoftInputMode="adjustResize"`, тёмная тема `android:Theme.Material.NoActionBar` без ActionBar.
- `application`: `allowBackup="false"`, адаптивная иконка; `usesCleartextTraffic` не задаётся (raw TCP).
- `RECORD_AUDIO` запрашивается при нажатии «Подключиться» (после валидации полей); при отказе показывается ресурс `error_mic_permission_denied` (ru: «Нет разрешения на микрофон. Разрешите доступ к микрофону в настройках приложения.»), подключение не запускается.
- `CAMERA` запрашивается при нажатии «Сканировать QR-код»; при отказе показывается ресурс `error_camera_permission_denied` (ru: «Нет разрешения на камеру. Разрешите доступ в настройках или введите IP-адрес и порт вручную.»), сканер не открывается.
- `MainActivity.onCreate` вызывает `enableEdgeToEdge` с тёмными иконками системных баров; экраны используют `safeDrawingPadding()` / `systemBarsPadding()` и `imePadding()`.

## 5. Экраны и навигация

Все пользовательские тексты экранов, статусов, ошибок и `contentDescription` берутся из string resources через `stringResource(...)` / `uiMessageText(UiMessage)` (ключи — в разделе 6; в скобках ниже для примера указаны русские значения).

Состояние верхнего уровня хранится в `MicBridgeViewModel` (`AndroidViewModel`, переживает пересоздание Activity):

- `UiState` (`StateFlow`): `screen: CONNECT | SCANNER | CONNECTED`, `ip`, `port`, `connecting`, `connected`, `serverName`, `virtualMic`, `micActive`, `page`, `statusMessage: UiMessage?`, `statusIsError`, `scannerMessage: UiMessage?`.
- `UiMessage` — `Res(resId, args)` (ресурс с аргументами) или `Raw(text)` (только `message` сервера для неизвестного кода ошибки). Текст ресурса вычисляется при отрисовке, поэтому смена системного языка подхватывается после пересоздания Activity.
- `level: StateFlow<Float>` — отдельный поток уровня сигнала (0..1), чтобы обновления 25 раз/с не перерисовывали весь экран.
- Активная сессия — `MicBridgeSession?` в ViewModel; колбэки сессии сверяют ссылку на сессию, чтобы события старой сессии игнорировались.

### 5.1. Экран подключения (`ConnectScreen`)

- Тёмный градиентный фон, круглая иконка микрофона с градиентом, заголовок `app_name` (`MicBridge`), подзаголовок `connect_subtitle` («Микрофон телефона для вашего ПК»).
- Карточка с полями `connect_ip_label` («IP-адрес компьютера»; подсказка `connect_ip_placeholder` `192.168.1.35`, `KeyboardType.Uri`, `ImeAction.Next`) и `connect_port_label` («Порт»; подсказка `connect_port_placeholder` `47800`, числовая клавиатура, `ImeAction.Done`). Ввод IP фильтруется от пробелов (до 253 символов), порт — только цифры (до 5 символов).
- Основная кнопка `connect_button` («Подключиться», 64 dp): `prepareConnect()` валидирует IP/хост и порт (1–65535); при ошибке показывает красный баннер с локализованным текстом причины (`Localization.validationMessage`) и не запускает подключение. При успехе проверяет `RECORD_AUDIO` (при отсутствии запрашивает разрешение), затем запускает `viewModel.connect()`.
- Во время подключения кнопка неактивна, внутри неё крутится `CircularProgressIndicator` с текстом `connect_button_connecting` («Подключение…»), ниже — `connect_connecting_to` («Подключение к `<ip>`:`<port>`…»); повторные нажатия игнорируются (`connecting`/`session != null`).
- Вторичная кнопка `connect_scan_qr` («Сканировать QR-код», иконка `QrCodeScanner`): запрашивает `CAMERA` и вызывает `openScanner()`.
- Баннер статуса/ошибки: ошибки — `errorContainer` с иконкой `ErrorOutline`, успешные сообщения (например, `status_qr_applied` — «IP и порт подставлены из QR-кода: …») — `secondaryContainer` с иконкой `CheckCircle`.
- Внизу — `connect_footer_hint` («Запустите MicBridge на компьютере и убедитесь, что телефон и ПК в одной сети.»). Экран прокручивается, учитывает IME (`imePadding()`), помещается на небольших экранах.

### 5.2. Экран сканера QR (`ScannerScreen`)

- Полноэкранный `AndroidView` с `PreviewView` (`ImplementationMode.COMPATIBLE`, `FILL_CENTER`); затемнение вокруг квадратной рамки с белой обводкой и синими уголками (`Canvas`).
- Сверху: заголовок `scanner_title` («Сканирование QR-кода»), подсказка `scanner_hint` («Наведите камеру на QR-код в меню Windows»), при неверном формате — красный баннер `state.scannerMessage` (локализованный текст ошибки QR). Снизу — кнопка `scanner_cancel` («Отмена») или `scanner_back_to_manual` («Вернуться к ручному вводу») при ошибке камеры.
- CameraX привязывается в `DisposableEffect` к `LifecycleOwner`: выбирается задняя камера (`DEFAULT_BACK_CAMERA`), при её отсутствии — фронтальная; `Preview` + `ImageAnalysis` (`STRATEGY_KEEP_ONLY_LATEST`, формат `YUV_420_888`, разрешение по умолчанию CameraX). `onDispose`: `analyzer.close()`, `cameraProvider.unbindAll()`, `analysisExecutor.shutdown()`.
- Состояние камеры — `CameraProblem?` (`NotFound` / `OpenFailed(detail)`); любая ошибка инициализации/привязки камеры (включая `CameraIdListIncorrectException`/`No available camera` на AVD без камеры) перехватывается и показывается карточкой: заголовок `scanner_camera_unavailable_title` («Камера недоступна»), причина `scanner_camera_not_found` / `scanner_camera_open_failed` / `scanner_camera_open_failed_detail` и тело `scanner_camera_unavailable_body` («… Вернитесь на экран подключения и введите IP-адрес и порт вручную.»). Приложение не падает, ручной ввод остаётся доступен.
- `QrCodeAnalyzer`: берёт Y-плоскость `ImageProxy` (учитывает `rowStride`), строит `PlanarYUVLuminanceSource` → `HybridBinarizer` → `QRCodeReader` с `TRY_HARDER`, `CHARACTER_SET=UTF-8`, `POSSIBLE_FORMATS=[QR_CODE]`. Декодирование — не чаще раза в 140 мс; одинаковый код не передаётся повторно чаще 1,5 с. Все ошибки декодирования/кадра игнорируются, `image.close()` вызывается в `finally`.
- Результат передаётся в `viewModel.onQrScanned(raw)` на главном потоке: `QrParser.parse` (см. раздел 7.1). При успехе IP и порт сохраняются, подставляются в поля, сканер закрывается, на экране подключения показывается `status_qr_applied`; автоподключение не выполняется. При ошибке показывается сообщение (`Localization.qrErrorMessage(result)`), анализ продолжается (повтор того же неверного кода ограничен 1,5 с).
- Системная кнопка «Назад» (`BackHandler`) и кнопка отмены возвращают на экран подключения.

### 5.3. Подключённый экран (`ConnectedScreen`)

- **Без вертикального скролла**: у обеих страниц pager нет `verticalScroll`; контент центрируется и подстраивается под доступную высоту/ширину через `BoxWithConstraints`.
- Шапка (`surfaceContainer`, скругление 24 dp, вертикальные отступы 10 dp): пульсирующая зелёная точка и `connected_status` («Подключено», `labelLarge`), кнопка `connected_disconnect` («Отключиться», иконка `LinkOff`, `errorContainer`, `maxLines=1`), имя сервера из `HELLO_ACK.name` (крупно, `Ellipsis`; при пустом — `connected_server_fallback` «Сервер MicBridge»), строка с иконкой компьютера: `connected_virtual_mic` («Виртуальный микрофон: `<virtualMic>`») или `<ip>`:`<port>` при пустом `virtualMic`.
- Вкладки-кнопки `tab_push_to_talk` («Push-to-talk») и `tab_microphone` («Микрофон»): `Surface(onClick)` со скруглением 16 dp, иконками `TouchApp`/`Mic`, внутренние отступы 8×10 dp; нажатие вызывает `pagerState.animateScrollToPage(...)`; текст в одну строку (`softWrap=false`, `Ellipsis`), подписи компактные во всех языках.
- `HorizontalPager` на 2 страницы с плавным свайпом влево/вправо (`pageSpacing = 16.dp`, `beyondViewportPageCount = 1`); под ним индикатор страниц (капсулы: активная 28×8 dp, неактивная 8×8 dp), подсказка `connected_swipe_hint` («Свайпните, чтобы сменить режим») и нижние отступы 2–6 dp.
- **Адаптивный размер кнопки** (`MicPageLayout`): внешний контейнер с кольцами — от 120 dp до 248 dp (полный размер 248 dp), внутренняя круглая кнопка — `outer × 200/248` (полный размер 200 dp, т.е. ~190–200 dp; на очень маленьких экранах сжимается пропорционально вместе с иконкой и подписью). `outerSize = (maxHeight − 180dp).coerceIn(120dp, 248dp).coerceAtMost(maxWidth − 8dp)`, где `maxHeight/maxWidth` — доступная область страницы pager. При `maxHeight < 430dp` включается компактный режим: подсказка `bodyMedium` (вместо `bodyLarge`), отступы 6/4 dp (вместо 10/8 dp), индикатор уровня 24 dp (вместо 30 dp), меньшая иконка/шрифт подписи при внутренней кнопке < 168 dp. Заголовок `headlineMedium` — одна строка с `Ellipsis`.
- `snapshotFlow { pagerState.currentPage }.distinctUntilChanged()` вызывает `viewModel.onPageChanged(page)`: при смене страницы, если микрофон был активен, отправляется `STATE 0`, `micActive` сбрасывается; кнопки на обеих страницах показывают исходное состояние.
- **Страница 0 «Push-to-talk»**: заголовок `ptt_title`, пояснение `ptt_hint` («Удерживайте кнопку, чтобы говорить»), круглая кнопка. Неактивна — синий радиальный градиент, иконка `MicNone`, подпись `ptt_button_hold` («УДЕРЖИВАЙТЕ»); активна — красно-розовый градиент, иконка `Mic`, подпись `ptt_button_speaking` («ГОВОРИТЕ…»), пульсирующие кольца (`PulsingRings`, `Canvas`, от радиуса кнопки `200/248` до внешнего края). Жест: `pointerInput` + `detectTapGestures(onPress = { onPress(); tryAwaitRelease(); onRelease() })` — `STATE 1` отправляется при касании, `STATE 0` — при отпускании или отмене жеста (уход пальца, перехват горизонтальным свайпом). Семантика: `Role.Button` и `contentDescription` из `ptt_content_desc_hold` / `ptt_content_desc_speaking`. Под кнопкой — чип состояния (`mic_status_on` / `mic_status_off`) и индикатор уровня.
- **Страница 1 «Микрофон»**: заголовок `toggle_title`, пояснение `toggle_hint` («Нажмите, чтобы включить или выключить микрофон»), такая же круглая кнопка-переключатель (`clickable` без удержания): выключено — синий градиент, `MicOff`, подпись `toggle_button_on` («ВКЛЮЧИТЬ»); включено — зелёный градиент, `Mic`, подпись `toggle_button_off` («ВЫКЛЮЧИТЬ»), пульсирующие кольца. Нажатие вызывает `viewModel.toggleMic()`. Семантика: `Role.Button`, `contentDescription` из `toggle_content_desc_off` / `toggle_content_desc_on`.
- **Индикатор уровня**: 19 вертикальных скруглённых полос (`Canvas`), высота зависит от `level` (RMS активных кадров, отображение в диапазоне −60…0 дБ), плавная анимация 90 мс; при выключенном микрофоне полосы приглушены. Высота 30 dp (24 dp в компактном режиме).
- **Единое состояние микрофона** `state.micActive`: выключается при смене страницы, уходе Activity в фон (`onStop`), нажатии «Отключиться» и при обрыве/ошибке соединения.
- Системная кнопка «Назад» (`BackHandler`) вызывает `viewModel.disconnect()` — отправляет `STATE 0` (если нужно) и `BYE`, возвращает на экран подключения, не закрывая приложение.

## 6. Локализация

### 6.1. Языки и файлы

- Базовый язык и fallback — английский: `android/app/src/main/res/values/strings.xml` (100 ключей).
- Полные переводы (те же 100 ключей, без пустых значений): `values-ru`, `values-es`, `values-pt` (бразильский португальский), `values-de`, `values-fr`, `values-it`, `values-tr`, `values-zh` (упрощённый китайский), `values-ja`, `values-ko`, `values-hi`, `values-id` — в каждом `strings.xml`.
- Traditional Chinese намеренно не переводится на упрощённый: `values-b+zh+Hant/strings.xml` содержит английские строки (fallback) для локалей `zh-TW`/`zh-HK`/`zh-Hant`.
- `app_name` (`MicBridge`), технические значения (`192.168.1.35`, `47800`), название `Push-to-talk` (вкладка/заголовок) и обозначения `IP`, `QR`, `AUDIO`, `Windows`, `MicBridge` в переводах не переводятся; «Push-to-talk» в большинстве языков оставлен как общеупотребительный термин, в `zh`/`ja`/`ko`/`hi` переведён кратко.

### 6.2. Выбор языка и приоритет сообщений

- Язык выбирает сама ОС по системной локали (стандартный механизм ресурсов Android): для поддерживаемого языка берётся `values-<код>`, иначе — базовый английский `values`. `pt-BR`/`pt-PT` → `values-pt`; `zh-CN`/`zh-Hans`/`zh-SG` → `values-zh`; `zh-TW`/`zh-HK`/`zh-Hant` → английский fallback (`values-b+zh+Hant`). Ручного переключателя языка в Android-приложении нет; смена языка системы применяется после пересоздания Activity.
- Все строки экранов/статусов/ошибок/`contentDescription` вынесены в ресурсы; в Kotlin-коде (включая `protocol/`, `session/`, `MicBridgeViewModel`) нет пользовательских литералов и кириллицы. Ошибки и причины передаются как коды (`ValidationReason`, `QrErrorReason`, `ProtocolErrorKind`, `ServerErrorCode`, `SessionFailure`).
- **Приоритет кодов ошибок сервера** (`ServerErrorResolver.resolve(error, message)`): для известных кодов `busy`, `unsupported_audio`, `virtual_mic_unavailable`, `bad_hello`, `protocol_error`, `timeout`, `internal_error` Android всегда показывает собственный локализованный текст ресурса (`error_server_*`), а `message` сервера игнорируется. Если код неизвестен/пуст и `message` непустой — показывается `message` сервера как `UiMessage.Raw`. Если и сообщения нет — fallback `error_server_rejected` (для `HELLO_ACK ok:false`) или `error_server_generic` (для кадра `ERROR`). Это не зависит от языка Windows-приложения.
- Технические сообщения протокола не локализуются: в исходящем кадре `ERROR` клиент отправляет в JSON `message` ASCII-код причины (`bad_magic`, `short_header`, `unknown_type`, `unsupported_version`, `too_large_length`, `length_mismatch`, `payload_too_large`, `bad_audio_size`, `unexpected_frame`), а пользователю показывает ресурс `error_protocol_*`.
- Плейсхолдеры в переводах совпадают с английским оригиналом (`%1$s`, `%2$s`, `%1$d`, `%2$d`); апострофы в XML экранированы как `\'`, `&` — как `&amp;`.

### 6.3. Проверка полноты и добавление языка

```powershell
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Скрипт сравнивает набор ключей `values/strings.xml` с каждым локализованным файлом (включая `values-b+zh+Hant`), падает при отсутствующих/лишних ключах, пустых значениях, несовпадении плейсхолдеров, кириллице в не-русском переводе или базовом английском, отличии `zh-Hant` от английского fallback, кириллице в основных `.kt`, отсутствующих ссылках `R.string.*` и неиспользуемых ключах. `scripts/build-android.ps1` запускает проверку перед сборкой и останавливается при ошибке.

Добавление языка: создать `android/app/src/main/res/values-<код>/strings.xml` с полным набором ключей (100) и теми же плейсхолдерами, выполнить `verify-android-localization.ps1` и `build-android.ps1 -WithTests`.

## 7. Сеть, протокол и аудио

### 7.1. Разбор QR и валидация (`protocol/Endpoint.kt`)

- `EndpointValidator.validatePort`: строка из 1–5 цифр (пробелы по краям обрезаются), значение 1..65535; знаки, буквы и числа длиннее 5 цифр отклоняются (`"0047800"` — невалидно).
- `EndpointValidator.isValidHost`: IPv4 (4 части 0..255, только цифры, длина части 1–3) либо имя хоста по RFC 1123 (метки `[A-Za-z0-9-]`, не начинаются/не заканчиваются дефисом, метка до 63, всего до 253 символов, без пробелов; строка только из цифр и точек должна быть корректным IPv4). Кириллица и подчёркивания отклоняются.
- `EndpointValidator.validate(ip, port)` возвращает `Valid` или `Invalid(reason: ValidationReason)` с кодами `EMPTY_IP`, `INVALID_IP`, `EMPTY_PORT`, `INVALID_PORT`; текст — в `Localization.validationReasonRes` (`validation_*`).
- `QrParser.parse(raw)` (соответствует `docs/protocol.md`, раздел 6):
  - строка обрезается от пробелов и BOM; пустая — `QrErrorReason.EMPTY`;
  - `micbridge://connect?...` (схема и хост `connect` — без учёта регистра, ключи параметров — без учёта регистра, значения URL-декодируются): `v` отсутствует или равен `1`, иначе `UNSUPPORTED_VERSION` (с `detail` — значением версии); `ip` обязателен (`MISSING_HOST`) и валиден (`INVALID_HOST`); `port` при отсутствии/пустом значении — `47800`, иначе 1..65535 (`INVALID_PORT`); лишние параметры игнорируются;
  - упрощённая строка `IP:PORT`: ровно одно двоеточие (`INVALID_HOST_PORT_FORMAT`), хост валиден (`MISSING_HOST`/`INVALID_HOST`), порт обязателен (`MISSING_PORT`) и валиден (`INVALID_PORT`);
  - другие схемы/хосты (`UNSUPPORTED_FORMAT`/`BAD_URI`), IPv6 в скобках, строки без двоеточия (`INVALID_FORMAT`) — ошибки; текст ресурса — `Localization.qrErrorReasonRes` (`qr_error_*`).

### 7.2. Протокол (`protocol/Protocol.kt`, `protocol/Errors.kt`)

- 12-байтовый заголовок: `MB` (`0x4D 0x42`), версия `1`, тип `1..8`, `Seq` uint32 LE, `Length` uint32 LE (максимум 16384), затем payload.
- `encodeFrame`, `parseHeader`, `decodeFrame`, `encodeAudioFrame` (ровно 1920 байт), `encodeStateFrame` (1 байт), `nextSeq` (переполнение по модулю 2^32), `pcm16LeRms`, `buildHelloJson`.
- Ошибки — `ProtocolException(kind: ProtocolErrorKind, value, secondValue)`: `SHORT_HEADER`, `BAD_MAGIC`, `UNSUPPORTED_VERSION`, `UNKNOWN_TYPE`, `PAYLOAD_TOO_LARGE`, `TOO_LARGE_LENGTH`, `LENGTH_MISMATCH`, `BAD_AUDIO_SIZE`; у каждой `kind` есть `wire` (ASCII-код для технического сообщения). В кодеке нет пользовательских строк; `Localization.protocolErrorRes`/`sessionFailureMessage` сопоставляют вид с `error_protocol_*` и подставляют числа.
- `HELLO` JSON: `app: "MicBridge"`, `version: "1.0.0"`, `device: Build.MODEL` (или `"Android"` при пустом), `sampleRate: 48000`, `channels: 1`, `bits: 16`, `frameSamples: 960`; строки экранируются.

### 7.3. Сессия (`session/MicBridgeSession.kt`)

Один экземпляр `MicBridgeSession` на подключение; все потоки — daemon:

- `mb-control` — очередь команд `STATE` (единственная точка отправки `STATE`, никогда не выполняется в UI-потоке);
- `mb-connect` — TCP-подключение, `HELLO`/`HELLO_ACK`, инициализация `AudioRecord`, запуск потоков чтения и захвата;
- `mb-reader` — чтение кадров сервера;
- `mb-capture` — чтение `AudioRecord` и отправка `AUDIO`;
- короткоживущие потоки `mb-disconnect`/`mb-fail` для идемпотентного завершения (`teardownStarted: AtomicBoolean`).

Все причины закрытия передаются как `SessionFailure` (без пользовательского текста), ViewModel переводит их через `Localization.sessionFailureMessage(failure, context)`.

Подключение и рукопожатие:

- `Socket`: `tcpNoDelay = true`, `connect(InetSocketAddress(host, port), 5000)`, `soTimeout = 6000`. `HELLO` отправляется с `Seq = 0`; `txSeq` далее начинается с 1.
- Первый кадр читается синхронно в `mb-connect` (с тем же `soTimeout = 6000`): `HELLO_ACK` с `ok:true` → сохраняются `name` (если пусто — хост) и `virtualMic`; `HELLO_ACK` с `ok:false` → `SessionFailure.ServerRejected(ServerErrorResolver.resolve(error, message), REJECTED)`; `ERROR` → `ServerRejected(..., SERVER_ERROR)`; `BYE` → `ServerClosedDuringHandshake`; неожиданный тип → клиент отправляет `ERROR (protocol_error, unexpected_frame)` и `UnexpectedServerResponse`.
- Ошибки подключения: таймаут → `ConnectTimeout`, отказ → `ConnectionRefused`, нет маршрута → `NoRoute`, неизвестный хост → `UnknownHost(host)`, прочие `SocketException` → `SocketError(detail)`, иначе `ConnectFailed(detail)`. После успешного `HELLO_ACK` рукопожатие считается завершённым (`handshakeDone`), поэтому при ошибке инициализации аудио клиент отправляет `BYE` и `AudioInitFailed`.

Поток чтения:

- `PING` → немедленно `PONG` с тем же `Seq` (без изменения `txSeq`).
- `ERROR` → `ServerRejected(ServerErrorResolver.resolve(error, message), SERVER_ERROR)` и закрытие без ответа.
- `BYE` → `ServerClosed`, закрытие без ответа (показывается как информационный баннер, `isError = false`).
- `EOF`/`IOException` → `ConnectionLost`; `SocketTimeoutException` (6 с без кадров) → `ReadTimeout`.
- Некорректный кадр (`ProtocolException`) → отправляется `ERROR` с JSON `{"error":"protocol_error","message":"<wire-код>"}` (следующий `Seq`), затем `SessionFailure.Protocol(...)` и закрытие.
- Валидные, но не используемые клиентом кадры (`HELLO_ACK`, `AUDIO`, `STATE`, `PONG`) игнорируются.

Запись и `Seq`:

- Единый `writeLock` вокруг `OutputStream.write/flush`; кадр кодируется целиком до записи; после записи — `flush()`.
- `HELLO` — `Seq 0`; далее `txSeq` увеличивается на 1 для каждого `STATE`, `AUDIO`, `ERROR`, `BYE`; `PONG` повторяет `Seq` соответствующего `PING`.
- `setMicActive(active)` вызывается из UI-потока и не выполняет сетевых операций: под `micLock` меняется намерение `micActive`, в очередь `mb-control` ставится команда, слушателю сразу сообщается новое состояние. Команда в `mb-control` под `micLock` отправляет `STATE 1`/`STATE 0` (если состояние на проводе ещё не совпадает) и обновляет `stateOnWire`.
- Поток захвата отправляет `AUDIO` под `micLock` только при `micActive && stateOnWire` — гарантируется порядок: `STATE 1` → кадры `AUDIO` → `STATE 0`; при выключенном микрофоне кадры не отправляются. При ошибке записи — `SendStateFailed` / `SendAudioFailed` и завершение сессии.

Завершение (`teardown(sendBye, failure, isError)`):

- Идемпотентно (CAS). Под `micLock`: если `stateOnWire`, отправляется `STATE 0`; затем при `sendBye && handshakeDone` — `BYE` (пользовательское отключение, уход в фон, ошибка инициализации аудио). При `BYE`/`ERROR`/таймауте/EOF сервера `BYE` не отправляется.
- Закрывается сокет (разблокирует `mb-reader`), вызывается `AudioRecord.stop()` (не из UI-потока), очередь команд очищается и останавливается `mb-control`; `mb-capture` в `finally` вызывает `stop()`/`release()` для `AudioRecord` и освобождает `AcousticEchoCanceler`/`NoiseSuppressor`.
- Слушателю один раз приходит `onClosed(failure, isError)`; ViewModel сбрасывает состояние на `CONNECT`, сохраняя IP/порт, переводит `failure` в локализованный `UiMessage` (или ничего при пользовательском отключении/уходе в фон).

`AudioRecord`:

- `AudioRecord.Builder`: 48000 Гц, моно, PCM16; источник `VOICE_COMMUNICATION`, при неудаче — `MIC`; буфер `max(minBufferSize, 4 × 1920)` байт. Проверяются `state == STATE_INITIALIZED` и `recordingState == RECORDSTATE_RECORDING`; при неудаче — `AudioInitFailed` и возврат на экран подключения.
- При наличии включаются `AcousticEchoCanceler` и `NoiseSuppressor` (ошибки игнорируются).
- Захват читает данные блокирующим `read` в буфер кадра, накапливая ровно 1920 байт (960 сэмплов = 20 мс); при выключенном микрофоне кадр отбрасывается. Ошибки чтения → `MicReadFailed(null)` / `MicReadFailed(code)`.
- Уровень: `Protocol.pcm16LeRms` → `20·log10(rms/32768)`, отображение −60…0 дБ в 0..1; при активном микрофоне слушатель получает значение не чаще раза в 40 мс, при выключении — 0.

### 7.4. Жизненный цикл и фон

- При уходе Activity в фон (`onStop`, если `!isChangingConfigurations`) вызывается `viewModel.onEnterBackground()`: сессия закрывается (`STATE 0` при необходимости, `BYE`), `screen` сбрасывается в `CONNECT`, сообщение об ошибке очищается, IP/порт остаются; при возврате показывается экран подключения. Если в фоне оказался открытый сканер — он закрывается, камера освобождается.
- Повторное подключение создаёт новый сокет, новый `AudioRecord` и новые потоки; `onCleared()` ViewModel также закрывает сессию.

## 8. Сохранение IP и порта

- `SharedPreferences("micbridge_prefs", MODE_PRIVATE)`: `last_ip` (String, по умолчанию `""`), `last_port` (Int, по умолчанию `47800`).
- Запись: при вводе IP (отфильтрованное значение), при вводе корректного порта (1..65535), при успешном подключении и при успешном разборе QR. Чтение — при создании ViewModel; порт ограничивается 1..65535.

## 9. Сборка

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests   # + unit-тесты
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1   # только проверка локализации
```

Скрипт сборки задаёт `JAVA_HOME=C:\Android\jdk21`, `ANDROID_HOME`/`ANDROID_SDK_ROOT=C:\Android\Sdk`, запускает `verify-android-localization.ps1`, при `-WithTests` — `testDebugUnitTest`, затем `assembleDebug` через `C:\Android\gradle-8.9\bin\gradle.bat -p android ... --no-daemon` и копирует `android\app\build\outputs\apk\debug\app-debug.apk` в `dist\android\MicBridge.apk`.

Ручные команды:

```powershell
$env:JAVA_HOME='C:\Android\jdk21'; $env:ANDROID_HOME='C:\Android\Sdk'; $env:ANDROID_SDK_ROOT='C:\Android\Sdk'
& 'C:\Android\gradle-8.9\bin\gradle.bat' -p android testDebugUnitTest --no-daemon
& 'C:\Android\gradle-8.9\bin\gradle.bat' -p android assembleDebug --no-daemon
```

## 10. Фактические результаты проверки

### 10.1. Сборка, unit-тесты и локализация

- `scripts\build-android.ps1 -WithTests` — **успешно**; `dist/android/MicBridge.apk` — 19 681 246 байт (debug).
- `testDebugUnitTest` — **47/47** тестов, 0 ошибок/падений/пропусков: `LocalizationTest` — 12, `ProtocolTest` — 18, `QrParserTest` — 17.
  - `LocalizationTest` проверяет: соответствие 7 известных `wire`-кодов и их case-insensitive разбор; что известный код игнорирует `message` сервера; что неизвестный код использует непустой `message`, а без него — fallback `REJECTED`/`SERVER_ERROR`; уникальность и ненулевость `R.string` для всех кодов сервера/валидации/QR/протокола; подстановку аргументов (`status_qr_applied`, `qr_error_unsupported_version`).
  - `ProtocolTest`/`QrParserTest` дополнительно проверяют `ProtocolErrorKind` (включая `BAD_AUDIO_SIZE` с размерами) и `QrErrorReason`/`ValidationReason`.
- `scripts\verify-android-localization.ps1` — **OK** (вывод — `artifacts/android/localization-verify.txt`): 14 файлов `strings.xml` (`values` + 12 переводов + `values-b+zh+Hant`) по **100 ключей**, наборы ключей и плейсхолдеры совпадают, пустых значений нет, `zh-Hant` совпадает с английским fallback; 14 основных `.kt` без кириллицы; 100 ссылок `R.string.*` разрешены, неиспользуемых ключей 0.
- `aapt2 dump resources dist/android/MicBridge.apk` подтверждает в APK строки `connect_button`: `()` «Connect», `(ru)` «Подключиться», `(de)` «Verbinden», `(es)` «Conectar», `(pt)` «Conectar», `(fr)` «Se connecter», `(it)` «Connetti», `(tr)` «Bağlan», `(zh)` «连接», `(ja)` «接続», `(ko)` «연결», `(hi)` «कनेक्ट करें», `(id)` «Hubungkan», `(b+zh+Hant)` «Connect»; `aapt2 dump configurations` перечисляет конфигурации `ru, es, pt, de, fr, it, tr, zh, ja, ko, hi, id, b+zh+Hant`.
- Проверка выполнена без запуска Android-эмулятора/устройства (по требованию пользователя эмулятор не запускался).

### 10.2. Эмулятор `wp_test` (Android 14, x86_64, headless, `-no-audio`)

Проверки ниже выполнены на предыдущей сборке (до локализации и адаптивного layout ConnectedScreen) с локальным mock TCP-сервером на хосте (`10.0.2.2:47800`); скриншоты — в `artifacts/android/` (01–25). Сетевой/аудио-код при локализации не менялся, кроме текстового представления ошибок и приоритета кодов сервера; результаты относятся к протоколу и базовому UI.

| Проверка | Результат | Артефакт/подтверждение |
|---|---|---|
| Запуск, экран подключения, отсутствие FATAL | пройдено | `01-connect.png`, `25-final-connect-screen.png`; logcat без `FATAL EXCEPTION` |
| Валидация: пустой IP; порт `0` | пройдено | `02-validation-empty-ip.png`, `03-validation-bad-port.png` |
| Отказ в `RECORD_AUDIO` | пройдено | `04-permission-dialog.png`, `05-mic-permission-denied.png` |
| Недоступный сервер `10.0.2.2:47899` | пройдено | `06-connect-refused.png`, приложение не падает |
| Отказ в `CAMERA` | пройдено | `19-camera-permission-denied.png` |
| Сканер QR открывается, камера эмулятора (виртуальная сцена) работает, отмена возвращает на экран подключения | пройдено | `07-camera-permission-dialog.png`, `08-scanner.png` |
| Рукопожатие: `HELLO` (Seq 0, JSON 48000/1/16/960) → `HELLO_ACK ok:true`; шапка с `name` и `virtualMic` | пройдено | `09-connected-ptt.png`; лог mock-сервера |
| `PING` каждые 2 с → `PONG` с тем же `Seq` | пройдено | лог mock-сервера, сессия живёт в простое > 20 с |
| Push-to-talk: удержание → `STATE 1`, `AUDIO` (1920 байт, ~50 кадров/с, Seq подряд), отпускание → `STATE 0` | пройдено | `10-connected-ptt-active.png`, `11-connected-ptt-released.png`; в логе `STATE seq=1 value=1`, `AUDIO seq=2..143`, `STATE seq=144 value=0` |
| Переключатель: нажатие → `STATE 1` + аудио, повторное нажатие → `STATE 0` | пройдено | `12-connected-toggle.png`, `13-connected-toggle-active.png`; лог mock-сервера |
| Смена страницы при активном микрофоне → принудительный `STATE 0`, кнопки сброшены | пройдено | `14-page-switched-mic-off.png`; в логе `STATE ... value=0` через ~0,05 с после свайпа |
| «Отключиться» при активном микрофоне → `STATE 0`, затем `BYE` | пройдено | `15-disconnected.png`; в логе `STATE 0`, `BYE` |
| Системная «Назад» на подключённом экране → отключение и возврат на экран подключения | пройдено | в логе `BYE seq=1`; Activity остаётся на переднем плане |
| Уход в фон (Home) при активном микрофоне → `STATE 0`, `BYE`, при возврате экран подключения | пройдено | в логе `STATE 0`, `BYE seq=96`; после `am start` — экран подключения с сохранёнными полями |
| Обрыв со стороны сервера | пройдено | `16-server-dropped.png` |
| Отказ `HELLO_ACK ok:false` (`busy` с `message`) | пройдено | `17-busy-rejected.png` |
| Отказ `virtual_mic_unavailable` без `message` → локализованный текст | пройдено | `18-virtual-mic-unavailable.png` |
| Молчащий сервер: таймаут рукопожатия 6 с | пройдено | `20-hello-timeout.png` |
| Сервер не шлёт `PING`: `SO_TIMEOUT` 6 с | пройдено | `21-ping-timeout.png` |
| `BYE` от сервера | пройдено | `22-server-bye.png`, ответный `BYE` не отправляется |
| `ERROR` от сервера | пройдено | `23-server-error.png` |
| Некорректный кадр от сервера | пройдено | `24-protocol-error.png`; клиент отправил `ERROR` (type 7, `protocol_error`) и закрылся |
| Сохранение IP/порта после перезапуска/переустановки | пройдено | поля содержат `10.0.2.2` и `47800` |

### 10.3. Ограничения проверок и особенности

- После добавления локализации и адаптивного layout `ConnectedScreen` эмулятор не запускался (по требованию пользователя). Не проверялось визуально: строки всех 13 языков на экранах, отсутствие обрезки/переноса на реальных размерах экрана, отсутствие скролла и попадание контента на маленьких экранах, жесты PTT/свайп после изменения layout. Проверены компиляция, 47 unit-тестов, полнота/плейсхолдеры ресурсов и наличие всех конфигураций в APK; визуальная приёмка — на реальном устройстве.
- Скриншоты 01–25 отражают UI до локализации (русские строки были зашиты в код) и до уменьшения кнопки/удаления скролла на подключённом экране.
- Эмулятор с `-no-audio` даёт тишину: `AudioRecord` инициализируется, но индикатор уровня остаётся в минимуме; реальный звук и RMS проверяются на телефоне.
- Живое распознавание QR камерой на эмуляторе не проверялось (перед виртуальной камерой нет реального QR-кода); разбор строк покрыт unit-тестами, экран сканера и обработка ошибок камеры проверены ранее.
- На Android 12+ системный индикатор использования микрофона горит всё время подключения (включая состояние «Микрофон выключен»): поток захвата непрерывно читает и отбрасывает данные, кадры `AUDIO` не отправляются.
- Приложение работает только на переднем плане (фон/выключенный экран закрывают сессию); фоновый режим — в `docs/roadmap.md`.
- Ориентация зафиксирована портретной; экран подключения прокручивается и учитывает IME, подключённый экран — без вертикального скролла с адаптивной кнопкой.
- Сквозная проверка с Windows-сервером и реальным виртуальным микрофоном выполняется отдельно (на реальном телефоне); mock-сервер после проверки остановлен.

## 11. Критерии готовности

- `assembleDebug` проходит без ошибок; APK лежит в `dist/android/MicBridge.apk` — выполнено.
- APK устанавливается на устройство, приложение запускается, показывает экран подключения — выполнено ранее; после локализации/изменения layout установка и запуск на устройстве не перепроверялись (эмулятор не запускался).
- Ручной ввод IP/порта и разбор строки QR работают; ошибки ввода и подключения показываются понятно — логика покрыта unit-тестами, UI проверялся ранее.
- Подключение по протоколу MicBridge v1 (рукопожатие, `PING`/`PONG`, `STATE`, `AUDIO`, `BYE`, `ERROR`, таймауты) проверено с mock-сервером; с Windows-сервером проверяется на сквозном тесте.
- Push-to-talk активен только при удержании; переключатель работает без удержания; свайп меняет страницы; при смене страницы/уходе в фон микрофон выключается — логика не менялась, проверена ранее; после правки layout — только компиляция (эмулятор не запускался).
- Подключённый экран помещается без вертикального скролла на типичном телефоне: расчёт через `BoxWithConstraints` (кнопка 248→120 dp, компактный режим при высоте < 430 dp); визуальная проверка на устройстве остаётся.
- Обрыв соединения возвращает на экран подключения с сообщением, без падений — проверено ранее.
- Локализация: 13 языков (`en` + 12) + `zh-Hant` fallback, по 100 ключей, одинаковый набор и плейсхолдеры; проверка `verify-android-localization.ps1` проходит; известные коды ошибок сервера показывают локализованный текст Android независимо от `message` сервера.
- `docs/android.md` отражает фактическую реализацию и результаты проверки.
