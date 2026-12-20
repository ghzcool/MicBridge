# Android-приложение MicBridge

## 1. Расположение и артефакты

- Исходники: `android/` (Gradle-проект, один модуль `app`).
- Готовый APK: `dist/android/MicBridge.apk` (debug-сборка `assembleDebug`, debug-подпись, 19 300 330 байт, SHA-256 `D8162DA2BAC43CF2CF73445AA563922CC09B4E9FE9E6759E2343352209794C72`).
- Скрипт сборки: `scripts/build-android.ps1` (флажок `-WithTests` дополнительно запускает unit-тесты; перед сборкой всегда выполняет проверку локализации).
- Проверка локализации: `scripts/verify-android-localization.ps1`; вывод последнего запуска — `artifacts/android/localization-verify.txt`.
- Артефакты проверок: `artifacts/android/` (скриншоты предыдущей проверки на эмуляторе и вывод проверки локализации, см. раздел 12).
- Имя приложения: **MicBridge**; `applicationId = "com.micbridge.app"`, `namespace = "com.micbridge.app"`, `versionName = "2.0.0"`, `versionCode = 4`; версия в `HELLO` — `"2.0.0"`.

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
    MicBridgeApplication.kt    Application: владеет app-scoped MicBridgeController
    MicBridgeController.kt     app-scoped контроллер сессии, состояния, PC-звука, видео/камеры и foreground-сервиса
    MicBridgeService.kt        foreground service (type microphone) с постоянным уведомлением
    MicBridgeViewModel.kt      Activity-фасад над контроллером (делегирует методы и StateFlow)
    UiState.kt                 Screen (CONNECT/SCANNER/CONNECTED/CAMERA), UiState (PcSpeakerState, videoSupported, video)
    MainActivity.kt            единственная Activity: edge-to-edge; onStop останавливает камеру/видео, но не аудиосессию
    Localization.kt            UiMessage (Res/Raw), маппинг ошибок/кодов/PC-звука/видео на R.string
    protocol/Protocol.kt       чистый Kotlin: кадры 1..11, заголовок, Seq, HELLO (features pcAudio+video), videoPort, RMS
    protocol/Endpoint.kt       чистый Kotlin: валидация IP/хоста/порта, разбор QR (коды причин)
    protocol/Errors.kt         ProtocolErrorKind, ServerErrorCode, ServerErrorResolver
    session/MicBridgeSession.kt  TCP-сессия, рукопожатие, чтение, AudioRecord, STATE/AUDIO/SPEAKER
    session/SessionFailure.kt  структурированные причины закрытия сессии (без текста)
    session/PcSpeaker.kt       SpeakerStatus, PcSpeakerError, PcSpeakerState, PcSpeakerMachine
    video/VideoProtocol.kt     чистый Kotlin: MBV1 заголовок 16 байт, типы 1..8, HELLO/ACK/ERROR JSON, FRAME payload, лимиты
    video/VideoState.kt        VideoError, VideoState (Idle/Connecting/Streaming/Error/Unsupported), VideoStateMachine
    video/VideoSession.kt      TCP-клиент MBV1: HELLO/ACK, PING→PONG, очередь последнего JPEG, BYE/ERROR/таймауты
    video/YuvConverter.kt      чистый Kotlin: YUV_420_888 → NV21 с учётом rowStride/pixelStride
    video/VideoFrameAnalyzer.kt  CameraX ImageAnalysis: throttle ~15 fps, NV21 → JPEG q70
    audio/PcAudioPlayer.kt     AudioTrack-плеер PC_AUDIO: очередь, тишина, отдельный поток
    update/UpdateModels.kt     чистый Kotlin: версии, JSON-парсер релиза, выбор ассета, digest/SHA256SUMS, URL, состояния
    update/UpdateCrypto.kt     SHA-256 (байты/файл/поток), чистый Java
    update/UpdateClient.kt     HTTP-клиент GitHub API/загрузки (HttpURLConnection, Dispatchers.IO)
    update/UpdateManager.kt    app-scoped менеджер обновлений: проверка, загрузка, проверка хэша, установка
    scanner/QrCodeAnalyzer.kt  ImageAnalysis + ZXing (Y-плоскость)
    ui/Theme.kt                тёмная тема Material 3, палитра, типографика
    ui/UiMessageText.kt        @Composable-резолвер UiMessage через stringResource
    ui/ConnectScreen.kt        экран подключения (+ POST_NOTIFICATIONS, карточка обновлений)
    ui/ScannerScreen.kt        экран сканера QR (CameraX PreviewView + ImageAnalysis)
    ui/ConnectedScreen.kt      подключённый экран: шапка, 3 вкладки, кнопка «Камера», HorizontalPager, 3 страницы
    ui/CameraScreen.kt         экран камеры: PreviewView, кнопка включения/выключения, статусы, ошибки/повтор, подсказка
  app/src/main/res/
    values/strings.xml                    английский базовый набор (171 ключ, fallback)
    values-<язык>/strings.xml             полные переводы (12 языков): ru, es, pt, de, fr, it, tr, zh, ja, ko, hi, id
    values-b+zh+Hant/strings.xml          английский fallback для Traditional Chinese (zh-TW/HK/Hant)
    xml/file_paths.xml                    FileProvider: cache-path updates (cacheDir/updates/)
    drawable/ic_stat_mic.xml              маленькая иконка уведомления
    drawable/ic_launcher_foreground.xml, mipmap-anydpi-v26/ic_launcher.xml
    values/colors.xml, values/themes.xml
  app/src/test/java/com/micbridge/app/
    LocalizationTest.kt        15 тестов: коды ошибок (9), PC-звук, ошибки обновлений, ошибки видео, плейсхолдеры, R.string
    protocol/ProtocolTest.kt   26 тестов: кадры/типы 1..11, SPEAKER, PC_AUDIO, features, videoPort, HELLO JSON (2.0.0)
    protocol/QrParserTest.kt   17 тестов разбора QR и валидации IP/хоста/порта
    session/PcSpeakerStateTest.kt  16 тестов: pending, статусы, ошибки, таймаут, AudioTrack-ошибка
    update/UpdateModelsTest.kt 19 тестов: semver, JSON релиза, выбор APK/SHA256SUMS, digest/хэши, имена, прогресс, URL, состояния, SHA-256
    video/VideoProtocolTest.kt 14 тестов: заголовок MBV1, типы, лимиты, HELLO/ACK/ERROR JSON, FRAME payload
    video/VideoStateTest.kt    6 тестов: переходы Idle/Connecting/Streaming/Error/Unsupported
    video/YuvConverterTest.kt  4 теста: YUV_420_888 → NV21 (rowStride/pixelStride/чётность)
```

`protocol/Protocol.kt`, `protocol/Endpoint.kt`, `protocol/Errors.kt`, `session/PcSpeaker.kt`, `session/SessionFailure.kt`, `update/UpdateModels.kt`, `update/UpdateCrypto.kt`, `video/VideoProtocol.kt`, `video/VideoState.kt` и `video/YuvConverter.kt` не импортируют Android-классы и тестируются обычным JUnit на JVM. В основном Kotlin-коде нет пользовательских текстов и кириллицы.

## 3. Окружение и зависимости

- JDK 21: `C:\Android\jdk21` (`JAVA_HOME`); исходники компилируются с `sourceCompatibility/targetCompatibility = 17` и `jvmTarget = 17`.
- Android SDK: `C:\Android\Sdk` (`ANDROID_HOME`/`ANDROID_SDK_ROOT`), платформа `android-35`, build-tools `35.0.0`.
- Gradle 8.9: `C:\Android\gradle-8.9\bin\gradle.bat`; Gradle wrapper в проекте не используется.
- `compileSdk = 35`, `targetSdk = 35`, `minSdk = 26`.
- Плагины: AGP `8.7.3`, Kotlin Android `2.0.21`, Compose compiler `2.0.21`.
- UI: Compose UI/Graphics/Foundation/Tooling `1.7.5`, Material3 `1.3.1`, `material-icons-extended:1.7.5`, Activity Compose `1.9.3`, Lifecycle `2.8.7` (`lifecycle-runtime-ktx`, `lifecycle-runtime-compose`, `lifecycle-viewmodel-compose`), Core KTX `1.13.1`.
- Сканер QR и камера: CameraX `1.4.1` (`camera-core`, `camera-camera2`, `camera-lifecycle`, `camera-view`) + `com.google.zxing:core:3.5.3`; CameraX также используется для предпросмотра фронтальной камеры и анализа кадров на экране «Камера».
- Тесты: JUnit `4.13.2` (`testImplementation`).
- Язык интерфейса выбирается по системной локали Android: 13 языков (`en` базовый/fallback, `ru`, `es`, `pt`, `de`, `fr`, `it`, `tr`, `zh`, `ja`, `ko`, `hi`, `id`), см. раздел 8. Тёмная тема, крупные элементы управления.
- Сеть обновлений: стандартные `HttpURLConnection`/`java.net.URL` и `java.security.MessageDigest` (без дополнительных библиотек); JSON релиза разбирается собственным минимальным парсером в `UpdateModels.kt`.

## 4. Манифест и разрешения

- Разрешения: `INTERNET`, `ACCESS_NETWORK_STATE`, `RECORD_AUDIO`, `CAMERA`, `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_MICROPHONE`, `POST_NOTIFICATIONS`, `REQUEST_INSTALL_PACKAGES` (установка скачанного APK обновления).
- `uses-feature`: `android.hardware.camera` (`required="false"`), `android.hardware.camera.autofocus` (`required="false"`), `android.hardware.microphone` (`required="false"`).
- `application`: `android:name=".MicBridgeApplication"`, `allowBackup="false"`, адаптивная иконка; `usesCleartextTraffic` не задаётся (raw TCP).
- `MainActivity`: `exported="true"`, `screenOrientation="portrait"`, `windowSoftInputMode="adjustResize"`, тёмная тема `android:Theme.Material.NoActionBar` без ActionBar.
- `service`: `.MicBridgeService`, `exported="false"`, `foregroundServiceType="microphone"`, `stopWithTask="false"`.
- `provider`: `androidx.core.content.FileProvider`, `authorities="${applicationId}.fileprovider"` (`com.micbridge.app.fileprovider`), `exported="false"`, `grantUriPermissions="true"`, meta-data `android.support.FILE_PROVIDER_PATHS` → `@xml/file_paths` (`<cache-path name="updates" path="updates/"/>`).
- `RECORD_AUDIO` запрашивается при нажатии «Подключиться» (после валидации полей); при отказе показывается ресурс `error_mic_permission_denied` (ru: «Нет разрешения на микрофон. Разрешите доступ к микрофону в настройках приложения.»), подключение не запускается.
- `POST_NOTIFICATIONS` (Android 13+, API 33+): после получения `RECORD_AUDIO` и перед запуском подключения один раз запрашивается разрешение на уведомления (флаг `rememberSaveable`, не чаще раза за экран). Отказ не блокирует подключение: foreground service продолжает работать, уведомление может быть не видно в шторке (ограничение ОС).
- `CAMERA` запрашивается при нажатии «Сканировать QR-код» на экране подключения (при отказе показывается `error_camera_permission_denied`, сканер не открывается), а также при открытии экрана «Камера» и при нажатии «Включить камеру» (при отказе показывается `error_video_permission_denied`, камера не запускается). Новых разрешений в v2.0.0 нет.
- `MainActivity.onCreate` вызывает `enableEdgeToEdge` с тёмными иконками системных баров; экраны используют `safeDrawingPadding()` / `systemBarsPadding()` и `imePadding()`.

## 5. Экраны и навигация

Все пользовательские тексты экранов, статусов, ошибок, уведомлений и `contentDescription` берутся из string resources через `stringResource(...)` / `uiMessageText(UiMessage)` (ключи — в разделе 8; ниже для примера указаны русские значения).

Состояние верхнего уровня принадлежит app-scoped `MicBridgeController` (создаётся `MicBridgeApplication` и живёт всё время жизни процесса):

- `UiState` (`StateFlow`): `screen: CONNECT | SCANNER | CONNECTED | CAMERA`, `ip`, `port`, `connecting`, `connected`, `serverName`, `virtualMic`, `micActive`, `page` (0..2), `statusMessage: UiMessage?`, `statusIsError`, `scannerMessage: UiMessage?`, `speaker: PcSpeakerState`, `videoSupported` (сервер согласовал `video` и валидный `videoPort`), `video: VideoState` (`Idle | Connecting | Streaming | Error | Unsupported`).
- `UiMessage` — `Res(resId, args)` (ресурс с аргументами) или `Raw(text)` (только `message` сервера для неизвестного кода ошибки). Текст ресурса вычисляется при отрисовке.
- `level: StateFlow<Float>` — отдельный поток уровня сигнала (0..1), чтобы обновления 25 раз/с не перерисовывали весь экран.
- `MicBridgeViewModel` — тонкий фасад: получает контроллер из `application as MicBridgeApplication`, делегирует все действия (включая `openCameraScreen`/`closeCameraScreen`/`startCamera`/`stopCamera`/`onAppStopped`/`onVideoFrame`/`onVideoCamera*`) и отдаёт `state`/`level`/`updateState`. Пересоздание Activity не теряет сессию; при возврате в приложение показывается актуальное состояние (обычно «Подключено» с сохранённой страницей pager, либо экран подключения с ошибкой, если сервер оборвал связь).

### 5.1. Экран подключения (`ConnectScreen`)

- Тёмный градиентный фон, круглая иконка микрофона с градиентом, заголовок `app_name` (`MicBridge`), подзаголовок `connect_subtitle` («Микрофон телефона для вашего ПК»).
- Карточка с полями `connect_ip_label` («IP-адрес компьютера»; подсказка `connect_ip_placeholder` `192.168.1.35`, `KeyboardType.Uri`, `ImeAction.Next`) и `connect_port_label` («Порт»; подсказка `connect_port_placeholder` `47800`, числовая клавиатура, `ImeAction.Done`). Ввод IP фильтруется от пробелов (до 253 символов), порт — только цифры (до 5 символов).
- Основная кнопка `connect_button` («Подключиться», 64 dp): `prepareConnect()` валидирует IP/хост и порт (1–65535); при ошибке показывает красный баннер с локализованным текстом причины (`Localization.validationMessage`) и не запускает подключение. При успехе: проверяет `RECORD_AUDIO` (при отсутствии запрашивает разрешение), затем при необходимости `POST_NOTIFICATIONS` (результат не блокирует), затем `controller.connect()`.
- Во время подключения кнопка неактивна, внутри неё крутится `CircularProgressIndicator` с текстом `connect_button_connecting` («Подключение…»), ниже — `connect_connecting_to` («Подключение к `<ip>`:`<port>`…»); повторные нажатия игнорируются (`connecting`/`session != null`).
- Вторичная кнопка `connect_scan_qr` («Сканировать QR-код», иконка `QrCodeScanner`): запрашивает `CAMERA` и вызывает `openScanner()`.
- Баннер статуса/ошибки: ошибки — `errorContainer` с иконкой `ErrorOutline`, успешные сообщения (например, `status_qr_applied` — «IP и порт подставлены из QR-кода: …») — `secondaryContainer` с иконкой `CheckCircle`.
- Внизу — `connect_footer_hint` («Запустите MicBridge на компьютере и убедитесь, что телефон и ПК в одной сети.»). Экран прокручивается, учитывает IME (`imePadding()`), помещается на небольших экранах.
- Ниже подсказки — компактная карточка обновлений `UpdateCard` (см. раздел 7.4): автопроверка запускается один раз при показе экрана (`LaunchedEffect(Unit)` → `onConnectScreenShown()`), `ON_RESUME` вызывает `onConnectScreenResumed()` (повтор установки после возврата из настроек неизвестных источников). Карточка показывает кнопку «Проверить обновления», статус проверки/загрузки/установки, баннер доступного обновления с кнопкой «Скачать и установить» и локализованные ошибки.

### 5.2. Экран сканера QR (`ScannerScreen`)

- Полноэкранный `AndroidView` с `PreviewView` (`ImplementationMode.COMPATIBLE`, `FILL_CENTER`); затемнение вокруг квадратной рамки с белой обводкой и синими уголками (`Canvas`).
- Сверху: заголовок `scanner_title` («Сканирование QR-кода»), подсказка `scanner_hint` («Наведите камеру на QR-код в меню Windows»), при неверном формате — красный баннер `state.scannerMessage` (локализованный текст ошибки QR). Снизу — кнопка `scanner_cancel` («Отмена») или `scanner_back_to_manual` («Вернуться к ручному вводу») при ошибке камеры.
- CameraX привязывается в `DisposableEffect` к `LifecycleOwner`: выбирается задняя камера (`DEFAULT_BACK_CAMERA`), при её отсутствии — фронтальная; `Preview` + `ImageAnalysis` (`STRATEGY_KEEP_ONLY_LATEST`, формат `YUV_420_888`, разрешение по умолчанию CameraX). `onDispose`: `analyzer.close()`, `cameraProvider.unbindAll()`, `analysisExecutor.shutdown()`.
- Состояние камеры — `CameraProblem?` (`NotFound` / `OpenFailed(detail)`); любая ошибка инициализации/привязки камеры перехватывается и показывается карточкой: заголовок `scanner_camera_unavailable_title` («Камера недоступна»), причина `scanner_camera_not_found` / `scanner_camera_open_failed` / `scanner_camera_open_failed_detail` и тело `scanner_camera_unavailable_body`. Приложение не падает, ручной ввод остаётся доступен.
- `QrCodeAnalyzer`: берёт Y-плоскость `ImageProxy` (учитывает `rowStride`), строит `PlanarYUVLuminanceSource` → `HybridBinarizer` → `QRCodeReader` с `TRY_HARDER`, `CHARACTER_SET=UTF-8`, `POSSIBLE_FORMATS=[QR_CODE]`. Декодирование — не чаще раза в 140 мс; одинаковый код не передаётся повторно чаще 1,5 с. Все ошибки декодирования/кадра игнорируются, `image.close()` вызывается в `finally`.
- Результат передаётся в `onQrScanned(raw)` на главном потоке: `QrParser.parse` (см. раздел 9.1). При успехе IP и порт сохраняются, подставляются в поля, сканер закрывается, на экране подключения показывается `status_qr_applied`; автоподключение не выполняется. При ошибке показывается сообщение (`Localization.qrErrorMessage(result)`), анализ продолжается (повтор того же неверного кода ограничен 1,5 с).
- Системная кнопка «Назад» (`BackHandler`) и кнопка отмены возвращают на экран подключения.

### 5.3. Подключённый экран (`ConnectedScreen`)

- **Без вертикального скролла**: у всех трёх страниц pager нет `verticalScroll`; контент центрируется и подстраивается под доступную высоту/ширину через `BoxWithConstraints`.
- Шапка (`surfaceContainer`, скругление 24 dp, вертикальные отступы 10 dp): пульсирующая зелёная точка и `connected_status` («Подключено»), кнопка `connected_disconnect` («Отключиться», иконка `LinkOff`, `errorContainer`, `maxLines=1`), имя сервера из `HELLO_ACK.name` (`Ellipsis`; при пустом — `connected_server_fallback` «Сервер MicBridge»), строка с иконкой компьютера: `connected_virtual_mic` («Виртуальный микрофон: `<virtualMic>`») или `<ip>`:`<port>` (с `weight(1f)` и `Ellipsis`). Если режим «Звук ПК» включён (`state.speaker.enabled`), справа в этой же строке показывается компактный чип `pc_sound_header_on` («Звук ПК вкл») с иконкой динамика; при выключенном режиме чип не отображается, высота шапки не меняется.
- **Три вкладки в одну строку**: `ModeTab` — компактная вертикальная кнопка (иконка 18 dp сверху, подпись `labelMedium` 12 sp снизу, отступы 2×6 dp, скругление 14 dp), три штуки с промежутком 6 dp и `weight(1f)`: `tab_push_to_talk` («Push-to-talk», `TouchApp`), `tab_microphone` («Микрофон», `Mic`), `tab_pc_sound` («Звук ПК», `VolumeUp` в auto-mirrored варианте). Текст в одну строку (`softWrap=false`, `Ellipsis`), подписи короткие во всех 13 языках, так что на узком экране (320–360 dp) три вкладки помещаются без обрезки. Нажатие вызывает `pagerState.animateScrollToPage(0..2)`.
- **Кнопка «Камера»** (`CameraEntry`) — компактная строка под вкладками, над pager: иконка `Videocam` + `camera_title` («Камера») + `ChevronRight`. Если сервер согласовал видео (`state.videoSupported == true`), строка активна и открывает отдельный экран `CameraScreen` (`openCameraScreen()`); иначе строка неактивна (серая, `VideocamOff`) и показывает `camera_unsupported` («Камера не поддерживается сервером»).
- `HorizontalPager` на 3 страницы (`pageSpacing = 16.dp`, `beyondViewportPageCount = 1`), начальная страница — `state.page` (сохраняется при пересоздании Activity). Под ним индикатор из трёх капсул (активная 28×8 dp, остальные 8×8 dp), подсказка `connected_swipe_hint` («Свайпните, чтобы сменить режим») и нижние отступы 2–6 dp.
- **Защита PTT от свайпа**: в `ConnectedScreen` есть `pttHolding`; `PushToTalkPage.onPress` выставляет `pttHolding = true` и `setMicActive(true)`, `onRelease` (после отпускания или отмены жеста) — `pttHolding = false` и `setMicActive(false)`. `HorizontalPager(userScrollEnabled = !pttHolding)` не перехватывает горизонтальный свайп, пока палец удерживает кнопку PTT; вне удержания свайп и вкладки работают как обычно. Микрофон по-прежнему принудительно выключается при смене страницы (`onPageChanged` → `STATE 0`), отключении и обрыве связи; уход в фон (`onStop`) больше не выключает микрофон (см. раздел 6).
- `snapshotFlow { pagerState.currentPage }.distinctUntilChanged()` вызывает `controller.onPageChanged(page)`: при смене страницы, если микрофон был активен, отправляется `STATE 0`, `micActive` сбрасывается. Режим «Звук ПК» от смены страницы не зависит и продолжает работать.
- **Общий адаптивный layout микрофонных страниц** (`MicPageLayout`, страницы 0 и 1): внешний контейнер с кольцами — от 120 dp до 248 dp (полный размер 248 dp), внутренняя круглая кнопка — `outer × 200/248` (200 dp на полном размере). `outerSize = (maxHeight − 180dp).coerceIn(120dp, 248dp).coerceAtMost(maxWidth − 8dp)`. При `maxHeight < 430dp` включается компактный режим: подсказка `bodyMedium`, отступы 6/4 dp, индикатор уровня 24 dp, меньшие иконка/подпись при внутренней кнопке < 168 dp. Заголовок `headlineMedium` — одна строка с `Ellipsis`.
- **Страница 0 «Push-to-talk»**: заголовок `ptt_title`, пояснение `ptt_hint` («Удерживайте кнопку, чтобы говорить»), круглая кнопка: неактивна — синий градиент, `MicNone`, `ptt_button_hold` («УДЕРЖИВАЙТЕ»); активна — красно-розовый градиент, `Mic`, `ptt_button_speaking` («ГОВОРИТЕ…»), пульсирующие кольца. Жест: `pointerInput` + `detectTapGestures(onPress = { onPress(); tryAwaitRelease(); onRelease() })`. Семантика: `Role.Button`, `contentDescription` из `ptt_content_desc_hold` / `ptt_content_desc_speaking`. Под кнопкой — чип состояния (`mic_status_on` / `mic_status_off`) и индикатор уровня.
- **Страница 1 «Микрофон»**: заголовок `toggle_title`, пояснение `toggle_hint`, такая же круглая кнопка-переключатель (`clickable` без удержания): выключено — синий градиент, `MicOff`, `toggle_button_on` («ВКЛЮЧИТЬ»); включено — зелёный градиент, `Mic`, `toggle_button_off` («ВЫКЛЮЧИТЬ»), пульсирующие кольца. Нажатие → `toggleMic()`. Семантика: `Role.Button`, `toggle_content_desc_off` / `toggle_content_desc_on`.
- **Индикатор уровня** (страницы микрофона): 19 вертикальных скруглённых полос (`Canvas`), высота зависит от `level` (RMS активных кадров, −60…0 дБ), плавная анимация 90 мс; высота 30 dp (24 dp в компактном режиме).
- **Страница 2 «Звук ПК»** (`PcSoundPage`, отдельный адаптивный layout): заголовок `pc_sound_title` («Звук ПК»), пояснение `pc_sound_hint` («Слушайте звук компьютера на телефоне»), большая круглая кнопка (та же геометрия 248→120 dp; при наличии сообщения резервируется 252 dp вместо 182 dp, чтобы баннер помещался без скролла) и статус-пилюля.
  - Выключено: синий градиент, иконка `VolumeUp`, подпись `pc_sound_button_on` («ВКЛЮЧИТЬ ЗВУК ПК»), пилюля `pc_sound_status_off` («Звук ПК выключен»).
  - Включено (сервер подтвердил `enabled:true`): бирюзово-зелёный градиент (`#2DD4BF` → `#0F766E`), иконка `VolumeUp`, пульсирующие кольца, подпись `pc_sound_button_off` («ВЫКЛЮЧИТЬ ЗВУК ПК»), пилюля `pc_sound_status_on` («Звук ПК воспроизводится»).
  - Pending (запрос отправлен, ждём `SPEAKER_STATUS`): кнопка неактивна, внутри `CircularProgressIndicator` и `pc_sound_status_pending` («Ожидание ответа ПК…»); повторные нажатия игнорируются контроллером.
  - Сервер не согласовал `pcAudio`: кнопка приглушена (серый градиент, `VolumeOff`, без `clickable`), под ней красный баннер `pc_sound_unsupported` («Сервер не поддерживает звук ПК. Обновите приложение на компьютере.»), пилюля «выключен».
  - Ошибка сервера/таймаут/AudioTrack: под пилюлей показывается красный `StatusBanner` с локализованным текстом (`Localization.speakerErrorMessage`).
  - Семантика кнопки: `Role.Button`, `contentDescription` из `pc_sound_content_desc_on/off/pending/unsupported`.
- **Единое состояние микрофона** `state.micActive`: выключается при смене страницы, нажатии «Отключиться»/«Назад», действии «Отключиться» в уведомлении и при обрыве/ошибке соединения. В фоне микрофон и звук ПК продолжают работать.
- Системная кнопка «Назад» (`BackHandler`) вызывает `disconnect()` — `STATE 0` (если нужно), `SPEAKER 0` (если нужно), `BYE`, остановка сервиса, возврат на экран подключения, не закрывая приложение.

### 5.4. Экран камеры (`CameraScreen`)

- Отдельный экран (не страница pager), тёмный градиентный фон, `safeDrawingPadding()`, **без вертикального скролла**: шапка (заголовок `camera_title` «Камера» и кнопка `camera_back` «Назад» с иконкой `ArrowBack`), область предпросмотра с `weight(1f)` (скругление 24 dp, тёмный фон, `PreviewView` при активной камере; иначе иконка `VideocamOff` и статус), статус-пилюля или баннер ошибки, большая кнопка-переключатель (высота 56 dp) и подсказка `camera_hint` («Выберите MicBridge Virtual Camera в программе на ПК»).
- Состояния: `Idle` — пилюля `camera_status_off` («Камера выключена»), кнопка `camera_button_enable` («Включить камеру»); `Connecting` — `camera_status_connecting` («Подключение…»), кнопка `camera_button_disable` («Выключить камеру»); `Streaming` — `camera_status_streaming` («Передача видео на ПК»), кнопка `camera_button_disable`; `Error(error)` — красный баннер с локализованным текстом `Localization.videoErrorMessage(error)` и кнопкой `camera_retry` («Повторить»), кнопка переключателя становится «Включить камеру» (повторный запуск); `Unsupported` или `videoSupported == false` — `camera_unsupported` («Камера не поддерживается сервером»), переключатель неактивен.
- Разрешение `CAMERA`: запрашивается при открытии экрана (`LaunchedEffect(Unit)`, если не выдано и видео поддержано) и при нажатии «Включить камеру»/«Повторить»; при отказе вызывается `onVideoCameraPermissionDenied()` → `Error(CameraPermission)` (`error_video_permission_denied`), камера не запускается. При выдаче разрешения после нажатия кнопки запуск продолжается автоматически.
- **CameraX-привязка** выполняется только когда камера включена (`Connecting` или `Streaming` и разрешение выдано), в `DisposableEffect(lifecycleOwner)`: `ProcessCameraProvider`, проверка `hasCamera(DEFAULT_FRONT_CAMERA)` (иначе `onVideoCameraUnavailable()` → `Error(CameraUnavailable)`), `Preview` + `ImageAnalysis` (`STRATEGY_KEEP_ONLY_LATEST`, `OUTPUT_IMAGE_FORMAT_YUV_420_888`, `setTargetResolution(Size(1280, 720))`, `setTargetRotation(Surface.ROTATION_90)` для альбомной ориентации кадра, у `Preview` также `ROTATION_90`), `bindToLifecycle(lifecycleOwner, DEFAULT_FRONT_CAMERA, preview, analysis)`. Любое исключение привязки → `onVideoCameraFailed()` → `Error(CameraFailed)`. `onDispose` вызывает `unbindAll()` и `executor.shutdown()`.
- `VideoFrameAnalyzer` (анализатор на отдельном single-thread executor): пропускает кадры чаще ~15 fps (`66 мс`), читает плоскости `YUV_420_888` (копии буферов), `YuvConverter.yuv420ToNv21` учитывает `rowStride`/`pixelStride` и округляет размеры до чётных, затем `YuvImage.compressToJpeg(Rect, quality = 70)` → JPEG; отбрасывает слишком маленькие/большие JPEG; `PtsMs` — монотонные мс от начала анализа; кадр передаётся в `controller.onVideoFrame(jpeg, width, height, ptsMs)` → `VideoSession.sendJpeg`. Ошибки анализатора/сжатия игнорируются, `image.close()` всегда вызывается в `finally`.
- **Остановка камеры/видео**: нажатие «Выключить камеру» (`stopCamera()`), «Назад»/системная кнопка «Назад» (`closeCameraScreen()` → `BYE`, возврат на «Подключено»), уход с экрана (`DisposableEffect.onDispose` → `onCameraScreenLeft()`), `MainActivity.onStop()` (`onAppStopped()`), отключение/обрыв аудиосессии (`disconnect()`/`onClosed`), ошибка видео (`VideoSession.onFailed`). Во всех случаях, кроме отключения аудиосессии, аудиосессия, микрофон и PC-звук продолжают работать; в фоне камера не передаётся.
- Ошибки видео показываются только на экране камеры и не закрывают аудиосессию; после ошибки доступны «Повторить»/«Включить камеру».

## 6. Фоновый режим, сервис и жизненный цикл

### 6.1. `MicBridgeApplication` и `MicBridgeController`

- `MicBridgeApplication` (указан в манифесте) лениво создаёт единственный `MicBridgeController(applicationContext)`.
- Контроллер владеет: `SharedPreferences`, `session: MicBridgeSession?`, `PcAudioPlayer`, состоянием PC-звука (`PcSpeakerState`), `videoSession: VideoSession?` с согласованными `videoHost`/`videoPort`, состоянием видео (`VideoState` в `UiState`), `StateFlow` состояния/уровня, таймером ожидания `SPEAKER_STATUS` (3 с, `Handler(Looper.getMainLooper())`), запуском/остановкой `MicBridgeService`.
- `MicBridgeViewModel` не хранит сессию: он только делегирует вызовы контроллеру и отдаёт его `StateFlow`. `onCleared()` ViewModel ничего не отключает; при завершении/пересоздании Activity контроллер и сессия продолжаются.
- `MainActivity.onStop()` не отключает аудиосессию и не сбрасывает состояние: при Home/сворачивании/блокировке экрана аудиосессия, микрофон и звук ПК продолжают работать, пока жив foreground service; камера и видеосоединение при этом останавливаются (`onAppStopped()` → `stopVideo()`, отправка `BYE`, CameraX отвязывается). При возврате Activity показывает актуальный экран из состояния контроллера (например, «Подключено» на той же странице или экран «Камера» с выключенной камерой) или экран подключения с сообщением, если сервер успел закрыть соединение.

### 6.2. `MicBridgeService` (foreground service)

- Манифест: `android:foregroundServiceType="microphone"`, `exported="false"`, `stopWithTask="false"`.
- Запуск: `controller.connect()` сразу после перевода состояния в `connecting` (кнопка «Подключиться» нажата, приложение на переднем плане; `RECORD_AUDIO` уже выдан) вызывает `context.startForegroundService(Intent(context, MicBridgeService::class.java))` (на API 26+). Ошибка запуска сервиса перехватывается и не роняет приложение (сессия тогда работает только пока приложение видимо).
- `MicBridgeService.onCreate()`: получает контроллер из `MicBridgeApplication`, создаёт канал уведомлений `micbridge_session` (`IMPORTANCE_LOW`, без звука/вибрации/бейджа, название `notification_channel_name`), сразу вызывает `ServiceCompat.startForeground(this, 47800, notification, type)` где `type = FOREGROUND_SERVICE_TYPE_MICROPHONE` на API 29+ (на API 26–28 — `0`), затем подписывается на `controller.state` и обновляет уведомление при изменении состояния (`connecting`/`connected`), а при переходе в `CONNECT` вызывает `stopSelf()`.
- Уведомление (ongoing, `onlyAlertOnce`, `CATEGORY_SERVICE`, `PRIORITY_LOW`, `VISIBILITY_PUBLIC`, маленькая иконка `ic_stat_mic`): заголовок `app_name`, текст `notification_connecting` («Подключение…») или `notification_connected` («Подключено: `<имя ПК>`»), `contentIntent` открывает `MainActivity`, действие `connected_disconnect` («Отключиться») — `PendingIntent.getService` с `ACTION_DISCONNECT` (`PendingIntent.FLAG_IMMUTABLE | FLAG_UPDATE_CURRENT`). По `ACTION_DISCONNECT` сервис вызывает `controller.disconnect()` (отправляет `STATE 0`/`SPEAKER 0`/`BYE`, останавливает плеер и сервис) и `stopSelf()`.
- Остановка сервиса: `controller.disconnect()` (кнопка, «Назад», действие уведомления), `onClosed` сессии (ошибка подключения, обрыв, `BYE`/`ERROR` сервера, таймаут, ошибка аудио) вызывают `stopService`; сервис также сам вызывает `stopSelf()`, увидев в состоянии `CONNECT`.
- `onStartCommand` возвращает `START_NOT_STICKY` (после гибели процесса автопереподключения нет). `onTaskRemoved` не завершает сервис: при свайпе задачи из недавних сессия живёт (пока пользователь не отключится кнопкой/уведомлением или сервер не оборвёт связь); уведомление остаётся доступным для отключения.
- `onDestroy`: отменяет coroutine-scope сервиса, если у контроллера ещё активна сессия (`connecting`/`connected`) — вызывает `controller.disconnect()` (гарантирует освобождение `AudioRecord`, `AudioTrack`, сокета и потоков), затем `ServiceCompat.stopForeground(STOP_FOREGROUND_REMOVE)`.
- Android 14+: FGS типа `microphone` стартует только из foreground-состояния при выданном `RECORD_AUDIO`; запуск выполняется из обработчика кнопки «Подключиться». `startForeground` вызывается в `onCreate` (в пределах 5 с). `POST_NOTIFICATIONS` запрашивается в UI до подключения, отказ не мешает работе сервиса.
- Итоговые правила выключения режимов: явное отключение (кнопка, «Назад», действие уведомления), ошибка/обрыв связи, `BYE` сервера. Уход в фон, выключение экрана и свайп задачи из недавних сессию не закрывают.

### 6.3. Порядок отключения

`controller.disconnect()` обнуляет ссылку на сессию, запускает `MicBridgeSession.disconnectByUser()` в отдельном потоке `mb-disconnect`, останавливает сервис, таймер PC-звука и `PcAudioPlayer`, сбрасывает состояние в `CONNECT`, сохраняя IP/порт. В `teardown` под `micLock` отправляются: `STATE 0` (если `stateOnWire`), `SPEAKER 0` (если `sendBye && handshakeDone && pcAudioSupported && (speakerEngaged || speakerIntent)`), затем после освобождения блокировки — `BYE` (если `sendBye && handshakeDone`), затем закрываются сокет и `AudioRecord`. Все три кадра используют общий `txSeq`.

## 7. Обновления из GitHub Releases

Реализовано по контракту `docs/updates.md` (раздел 4); протокол MicBridge при этом не меняется (в `HELLO` передаётся версия `2.0.0`).

### 7.1. Источник, парсинг и выбор ассетов (`update/UpdateModels.kt`, `update/UpdateClient.kt`)

- `UpdateClient` (корутины, `Dispatchers.IO`) выполняет `GET https://api.github.com/repos/ghzcool/MicBridge/releases/latest` с заголовками `Accept: application/vnd.github+json`, `User-Agent: MicBridge/<versionName>`; `connectTimeout`/`readTimeout` — 10 с. Ответ читается с ограничением 2 МБ; ошибки HTTP/сети → `UpdateException(NETWORK)`, невалидный JSON/тег → `INVALID_RESPONSE`.
- Разрешены только HTTPS-URL с доменов `api.github.com`, `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com` (`isAllowedGitHubUrl`); редиректы обрабатываются `HttpURLConnection`, после редиректа проверяется конечный URL. Загрузка APK и `SHA256SUMS.txt` идут только через эту проверку.
- `parseRelease(json)` (собственный минимальный JSON-парсер `JsonParser`, без Android/org.json) извлекает `tag_name`, `html_url`, `assets[{name,browser_download_url,digest,size}]`; `draft:true`/`prerelease:true`, невалидный `tag_name`, битый JSON → `null` (обновление не предлагается); отсутствующие/некорректные элементы `assets` пропускаются.
- `parseVersion`: `v1.3.0`/`1.3.0`/`V1.3.0`, суффиксы после `-` (и `+`) игнорируются; сравнение числовое по трём компонентам (`AppVersion.compareTo`), обновление доступно только если версия релиза строго больше текущей (`isUpdateAvailable`).
- `selectApkAsset`: только имена, оканчивающиеся на `.apk` (без учёта регистра); при нескольких — приоритет имени, содержащему версию релиза (`1.4.0`), затем содержащему `android`, иначе первый. `selectSumsAsset`: `SHA256SUMS.txt` (без учёта регистра).
- Контрольная сумма: основной источник — `asset.digest` вида `sha256:<hex>` (`parseDigest`, hex 64 символа, нормализуется к lower-case). Если `digest` отсутствует/невалиден — скачивается `SHA256SUMS.txt` и берётся хэш по имени APK-ассета (`parseChecksumFile`/`findChecksum`, формат `hex  filename`, поддержка `*filename`, комментарии/пустые строки игнорируются). Если контрольную сумму получить не удалось — состояние ошибки `NO_CHECKSUM`, установка не выполняется.
- Имя файла в кэше: `cachedApkName(version) = "MicBridge-<версия>.apk"`; каталог — `cacheDir/updates/` (`updatesDir`). Временный файл при загрузке — `<имя>.part`.

### 7.2. Состояния и `UpdateManager` (`update/UpdateModels.kt`, `update/UpdateManager.kt`)

- `UpdateState` (чистый Kotlin, `StateFlow` в `UpdateManager`, доступен через `MicBridgeController.updateState`/`MicBridgeViewModel.updateState`): `Idle`, `Checking`, `UpToDate(currentVersion)`, `Available(version, asset, checksum)`, `Downloading(version, asset, checksum, progress 0..1)`, `ReadyToInstall(version, asset, checksum, apkFile)`, `Installing(version, asset, checksum, apkFile)`, `Error(error: UpdateError, available: Available?)`.
- `UpdateError`: `NETWORK`, `INVALID_RESPONSE`, `NO_APK_ASSET`, `NO_CHECKSUM`, `CHECKSUM_MISMATCH`, `DOWNLOAD_FAILED`, `INSTALL_PERMISSION_REQUIRED`, `NO_INSTALLER`, `UNKNOWN`; локализуются в `Localization.updateErrorMessage` (`update_error_*`), UI показывает через `uiMessageText`.
- Переходы — `UpdateStateMachine` (покрыты `UpdateModelsTest`): проверка начинается только из `Idle`/`UpToDate`/`Error`; ошибка автопроверки возвращает `Idle` (тихо), ошибка ручной — `Error(error)`; `Available`/`Error(available != null)` → `Downloading` (progress 0) → `ReadyToInstall` (успех) или `Error(error, available)` (ошибка загрузки/хэша); отмена загрузки → `Available`; `ReadyToInstall` → `Installing` → `ReadyToInstall` после запуска установщика; ошибка установки → `Error(error, available)`.
- Автопроверка: `ConnectScreen` в `LaunchedEffect(Unit)` вызывает `viewModel.onConnectScreenShown()` → `UpdateManager.checkAutomatically()`; выполняется один раз за процесс (`autoCheckStarted`), в фоне, ошибки тихо возвращают `Idle`. Ручная кнопка `update_check` вызывает `checkManually()`; во время `Checking`/`Downloading`/`Installing` повторные действия игнорируются/не показываются.
- `UpdateManager` — app-scoped (создаётся в `MicBridgeController`), поэтому состояние `Available`/`ReadyToInstall`/`Downloading` сохраняется при переходе на экран «Подключено» и возврате на экран подключения; при активной сессии (`session != null || connecting || connected`) установка не запускается (`isSessionActive`): `installOrRequestPermission` оставляет `ReadyToInstall` до возврата на экран подключения.

### 7.3. Загрузка, проверка SHA-256 и установка

- `downloadAndInstall()`: если `cacheDir/updates/MicBridge-<версия>.apk` уже существует и его SHA-256 совпадает с ожидаемым — файл переиспользуется без повторной загрузки; иначе скачивается заново (`UpdateClient.downloadApk`) с прогрессом по байтам (`progress` обновляется при изменении процента, `formatProgressPercent` — 0..100), поддержкой отмены (`cancelDownload()` отменяет корутину, удаляет `.part`, возвращает `Available`) и проверкой SHA-256 (`sha256Hex`, `MessageDigest`). При несовпадении хэша файл (`.part`/готовый APK) удаляется, состояние — `Error(CHECKSUM_MISMATCH, available)`.
- Установка (`installOrRequestPermission`): проверяется `packageManager.canRequestPackageInstalls()` (Android 8+). Если `false` — состояние `Error(INSTALL_PERMISSION_REQUIRED, available)`, открывается `Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES` с `Uri.parse("package:${packageName}")` (`FLAG_ACTIVITY_NEW_TASK`); `pendingInstallAfterSettings = true`. При возврате на экран подключения (`ConnectScreen` слушает `Lifecycle.Event.ON_RESUME` → `onConnectScreenResumed()` → `UpdateManager.onAppResumed()`) или повторном нажатии кнопки проверяется разрешение и установка повторяется (файл из кэша переиспользуется). Если разрешение так и не выдано — ошибка остаётся с инструкцией.
- Запуск установщика: `FileProvider.getUriForFile(context, "${packageName}.fileprovider", apkFile)` (authority `com.micbridge.app.fileprovider`, путь `cache-path updates` → `cacheDir/updates/`), `Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive").addFlags(FLAG_GRANT_READ_URI_PERMISSION | FLAG_ACTIVITY_NEW_TASK)`, `startActivity`. `ActivityNotFoundException`/любая ошибка запуска → `Error(NO_INSTALLER, available)`. После успешного запуска состояние возвращается в `ReadyToInstall` (пользователь подтверждает установку в системном диалоге; повторное нажатие «Установить» снова открывает установщик).
- Ошибки загрузки/сети → `DOWNLOAD_FAILED` (файл удаляется), ошибки проверки → `NETWORK`/`INVALID_RESPONSE`/`NO_APK_ASSET`/`NO_CHECKSUM`/`CHECKSUM_MISMATCH`, установки — `INSTALL_PERMISSION_REQUIRED`/`NO_INSTALLER`; все тексты локализованы.

### 7.4. UI обновлений на экране подключения

- Внизу `ConnectScreen` (после подсказки, до нижнего отступа) — компактная карточка `UpdateCard` (`surfaceContainer`, скругление 18 dp, отступы 14×8 dp), не ломающая текущую вёрстку; экран по-прежнему прокручивается при необходимости, на типичном экране карточка помещается без прокрутки.
- Состояния карточки: `Idle` — кнопка-текст `update_check` («Проверить обновления») с иконкой `SystemUpdate`; `Checking` — спиннер + `update_checking`; `UpToDate` — `update_up_to_date` + компактная кнопка `update_check`; `Available` — строка `update_available_title` («Доступно обновление v`<версия>`») и широкая кнопка `update_download_install` («Скачать и установить»); `Downloading` — `update_downloading` с процентом (`%1$d%%`), `LinearProgressIndicator` и кнопка `update_cancel` («Отмена»); `ReadyToInstall` — `update_ready_install` и кнопка `update_install` («Установить»); `Installing` — спиннер + `update_installing`; `Error` — иконка ошибки + локализованный текст (`update_error_*`), кнопка `update_download_install` (если известен доступный релиз) или `update_check`. Во время проверки/загрузки кнопки не дублируют действие.

## 8. Локализация

### 8.1. Языки и файлы

- Базовый язык и fallback — английский: `android/app/src/main/res/values/strings.xml` (171 ключ).
- Полные переводы (те же 171 ключ, без пустых значений): `values-ru`, `values-es`, `values-pt` (бразильский португальский), `values-de`, `values-fr`, `values-it`, `values-tr`, `values-zh` (упрощённый китайский), `values-ja`, `values-ko`, `values-hi`, `values-id` — в каждом `strings.xml`.
- Traditional Chinese намеренно не переводится на упрощённый: `values-b+zh+Hant/strings.xml` содержит английские строки (fallback) для локалей `zh-TW`/`zh-HK`/`zh-Hant`.
- Технические значения (`MicBridge`, `192.168.1.35`, `47800`), обозначения `IP`, `QR`, `AUDIO`, `PC_AUDIO`, `SPEAKER`, `SPEAKER_STATUS`, `MicBridge Virtual Camera`, `GitHub`, `APK`, `vX.Y.Z`, `Windows`, `PC` не переводятся. «Push-to-talk» в большинстве языков оставлен как термин, в `zh`/`ja`/`ko`/`hi` переведён кратко.
- Ключи PC-звука (27): вкладка/страница/подписи/подсказки и `contentDescription` режима «Звук ПК» (`tab_pc_sound`, `pc_sound_*`), ошибки PC-звука (`error_pc_audio_unavailable/failed/timeout/playback`, `error_send_speaker`), серверный код `unsupported_feature` (`error_server_unsupported_feature`), ошибки протокола (`error_protocol_bad_speaker_size`, `error_protocol_bad_pc_audio_size`, `error_protocol_bad_speaker_status`, `error_protocol_feature_not_negotiated`), уведомление сервиса (`notification_channel_name`, `notification_connecting`, `notification_connected`); действие «Отключиться» использует существующий `connected_disconnect`.
- Ключи обновлений (19): карточка обновлений (`update_check`, `update_checking`, `update_up_to_date`, `update_available_title` с `%1$s`, `update_download_install`, `update_downloading` с `%1$d%%`, `update_cancel`, `update_ready_install` с `%1$s`, `update_install`, `update_installing`) и ошибки (`update_error_network`, `update_error_invalid_response`, `update_error_no_apk`, `update_error_no_checksum`, `update_error_checksum_mismatch`, `update_error_download`, `update_error_install_permission`, `update_error_no_installer`, `update_error_unknown`). Слова `MicBridge`, `GitHub`, `APK`, `vX.Y.Z` и т. п. в переводах не изменяются.
- Ключи камеры и видео (25): экран камеры и кнопка (`camera_title`, `camera_back`, `camera_unsupported`, `camera_button_enable`, `camera_button_disable`, `camera_status_off`, `camera_status_connecting`, `camera_status_streaming`, `camera_hint`, `camera_retry`) и ошибки видео (`error_video_permission_denied`, `error_video_busy`, `error_video_not_connected`, `error_video_unsupported`, `error_video_protocol`, `error_video_connect`, `error_video_connect_timeout`, `error_video_handshake_timeout`, `error_video_connection_lost`, `error_video_server_closed`, `error_video_read_timeout`, `error_video_send`, `error_video_camera_unavailable`, `error_video_camera_failed`, `error_video_unknown`).

### 8.2. Выбор языка и приоритет сообщений

- Язык выбирает сама ОС по системной локали (стандартный механизм ресурсов Android): для поддерживаемого языка берётся `values-<код>`, иначе — базовый английский `values`. `pt-BR`/`pt-PT` → `values-pt`; `zh-CN`/`zh-Hans`/`zh-SG` → `values-zh`; `zh-TW`/`zh-HK`/`zh-Hant` → английский fallback (`values-b+zh+Hant`). Ручного переключателя языка в Android-приложении нет; смена языка системы применяется после пересоздания Activity.
- Все строки экранов/статусов/ошибок/уведомлений/`contentDescription` вынесены в ресурсы; в Kotlin-коде (включая `protocol/`, `session/`, `update/`, `MicBridgeController`, `MicBridgeService`) нет пользовательских литералов и кириллицы. Ошибки и причины передаются как коды (`ValidationReason`, `QrErrorReason`, `ProtocolErrorKind`, `ServerErrorCode`, `SessionFailure`, `PcSpeakerError`, `UpdateError`).
- **Приоритет кодов ошибок сервера** (`ServerErrorResolver.resolve(error, message)`): известные коды `busy`, `unsupported_audio`, `virtual_mic_unavailable`, `bad_hello`, `protocol_error`, `timeout`, `internal_error`, `unsupported_feature`, `pc_audio_unavailable` всегда дают локализованный ресурс Android (`error_server_*` / `error_pc_audio_unavailable`), а `message` сервера игнорируется. Для неизвестного кода с непустым `message` показывается `message` сервера как `UiMessage.Raw`; без сообщения — fallback (`error_server_rejected` для `HELLO_ACK ok:false`, `error_server_generic` для кадра `ERROR`, `error_pc_audio_failed` для `SPEAKER_STATUS` с неизвестным кодом). Для `SPEAKER_STATUS` с `error: "pc_audio_unavailable"` показывается `error_pc_audio_unavailable` («Звук ПК недоступен: на компьютере нет устройства воспроизведения или не удалось захватить звук»).
- Прочие ошибки PC-звука: `error_pc_audio_timeout` (нет `SPEAKER_STATUS` за 3 с), `error_pc_audio_playback` (ошибка `AudioTrack`), `error_pc_audio_failed` (неизвестная ошибка сервера), `error_send_speaker` (ошибка отправки `SPEAKER`).
- Ошибки видео (`VideoError`) локализуются в `Localization.videoErrorMessage`: коды `busy`, `not_connected`, `unsupported_video`, `protocol_error` всегда дают ресурсы `error_video_busy`, `error_video_not_connected`, `error_video_unsupported`, `error_video_protocol` (сообщение сервера игнорируется); неизвестный код с непустым `message` показывается как `UiMessage.Raw`; сетевые/таймаутные/камерные ошибки дают `error_video_connect`, `error_video_connect_timeout`, `error_video_handshake_timeout`, `error_video_connection_lost`, `error_video_server_closed`, `error_video_read_timeout`, `error_video_send`, `error_video_permission_denied`, `error_video_camera_unavailable`, `error_video_camera_failed`, `error_video_unknown`.
- Технические сообщения протокола не локализуются: в исходящем кадре `ERROR` клиент отправляет в JSON `message` ASCII-код причины (`bad_magic`, `short_header`, `unknown_type`, `unsupported_version`, `too_large_length`, `length_mismatch`, `payload_too_large`, `bad_audio_size`, `bad_speaker_size`, `bad_pc_audio_size`, `bad_speaker_status`, `feature_not_negotiated`, `unexpected_frame`, а для MBV1 — `bad_frame_header`, `bad_frame_size`, `bad_jpeg_size`, `bad_dimensions`), а пользователю показывает ресурс `error_protocol_*` / `error_video_protocol`.
- Плейсхолдеры в переводах совпадают с английским оригиналом (`%1$s`, `%2$s`, `%1$d`, `%2$d`); апострофы в XML экранированы как `\'`, `&` — как `&amp;`.

### 8.3. Проверка полноты и добавление языка

```powershell
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Скрипт сравнивает набор ключей `values/strings.xml` с каждым локализованным файлом (включая `values-b+zh+Hant`), падает при отсутствующих/лишних ключах, пустых значениях, несовпадении плейсхолдеров, кириллице в не-русском переводе или базовом английском, отличии `zh-Hant` от английского fallback, кириллице в основных `.kt`, отсутствующих ссылках `R.string.*` и неиспользуемых ключах. `scripts/build-android.ps1` запускает проверку перед сборкой и останавливается при ошибке.

Добавление языка: создать `android/app/src/main/res/values-<код>/strings.xml` с полным набором ключей (171) и теми же плейсхолдерами, выполнить `verify-android-localization.ps1` и `build-android.ps1 -WithTests`.

## 9. Сеть, протокол и аудио

### 9.1. Разбор QR и валидация (`protocol/Endpoint.kt`)

- `EndpointValidator.validatePort`: строка из 1–5 цифр (пробелы по краям обрезаются), значение 1..65535; знаки, буквы и числа длиннее 5 цифр отклоняются (`"0047800"` — невалидно).
- `EndpointValidator.isValidHost`: IPv4 (4 части 0..255, только цифры, длина части 1–3) либо имя хоста по RFC 1123 (метки `[A-Za-z0-9-]`, не начинаются/не заканчиваются дефисом, метка до 63, всего до 253 символов, без пробелов; строка только из цифр и точек должна быть корректным IPv4). Кириллица и подчёркивания отклоняются.
- `EndpointValidator.validate(ip, port)` возвращает `Valid` или `Invalid(reason: ValidationReason)` (`EMPTY_IP`, `INVALID_IP`, `EMPTY_PORT`, `INVALID_PORT`); текст — `Localization.validationReasonRes` (`validation_*`).
- `QrParser.parse(raw)` (соответствует `docs/protocol.md`, раздел 6):
  - строка обрезается от пробелов и BOM; пустая — `QrErrorReason.EMPTY`;
  - `micbridge://connect?...` (схема и хост `connect` — без учёта регистра, ключи параметров — без учёта регистра, значения URL-декодируются): `v` отсутствует или равен `1`, иначе `UNSUPPORTED_VERSION` (с `detail` — значением версии); `ip` обязателен (`MISSING_HOST`) и валиден (`INVALID_HOST`); `port` при отсутствии/пустом значении — `47800`, иначе 1..65535 (`INVALID_PORT`); лишние параметры игнорируются;
  - упрощённая строка `IP:PORT`: ровно одно двоеточие (`INVALID_HOST_PORT_FORMAT`), хост валиден (`MISSING_HOST`/`INVALID_HOST`), порт обязателен (`MISSING_PORT`) и валиден (`INVALID_PORT`);
  - другие схемы/хосты (`UNSUPPORTED_FORMAT`/`BAD_URI`), IPv6 в скобках, строки без двоеточия (`INVALID_FORMAT`) — ошибки; текст ресурса — `Localization.qrErrorReasonRes` (`qr_error_*`).

### 9.2. Протокол (`protocol/Protocol.kt`, `protocol/Errors.kt`)

- 12-байтовый заголовок: `MB` (`0x4D 0x42`), версия `1`, тип `1..11`, `Seq` uint32 LE, `Length` uint32 LE (максимум 16384), затем payload.
- Типы: 1 `HELLO`, 2 `HELLO_ACK`, 3 `AUDIO`, 4 `STATE`, 5 `PING`, 6 `PONG`, 7 `ERROR`, 8 `BYE`, 9 `SPEAKER` (1 байт 0/1), 10 `PC_AUDIO` (1920 байт PCM16LE моно 48 кГц), 11 `SPEAKER_STATUS` (JSON, 1..1024 байт).
- `encodeFrame`, `parseHeader`, `decodeFrame`, `encodeAudioFrame` (1920 байт), `encodeStateFrame` (1 байт), `encodeSpeakerFrame` (1 байт 0/1), `validateSpeakerPayload`, `validatePcAudioPayload`, `validateSpeakerStatusPayload`, `nextSeq` (переполнение по модулю 2^32), `pcm16LeRms`, `buildHelloJson`, `parseAckFeatures`, `supportsPcAudio`, `parseAckVideoPort`, `videoPortFromAck`.
- `buildHelloJson`: `app: "MicBridge"`, `version: "2.0.0"`, `device`, `sampleRate: 48000`, `channels: 1`, `bits: 16`, `frameSamples: 960`, `"features":["pcAudio","video"]` (всегда); строки экранируются.
- `parseAckFeatures(ackJson)`: чистый минимальный JSON-сканер верхнеуровневого поля `"features"`. Возвращает массив строк; при отсутствии поля, не-массиве, нестроковых элементах, обрыве или невалидном JSON — пустой список без исключения. `supportsPcAudio` проверяет наличие `"pcAudio"`.
- `parseAckVideoPort(ackJson)` извлекает верхнеуровневое целое `videoPort` в диапазоне 1..65535; отсутствие, строка, дробное/булево, 0 или выход за диапазон дают 0 (без исключения). `videoPortFromAck(ackJson)` возвращает порт только если одновременно есть `"video"` в `features` и валидный `videoPort`; иначе 0 (видео недоступно, аудио работает). Старые серверы без видео дают 0.
- Ошибки — `ProtocolException(kind: ProtocolErrorKind, value, secondValue)`: `SHORT_HEADER`, `BAD_MAGIC`, `UNSUPPORTED_VERSION`, `UNKNOWN_TYPE`, `PAYLOAD_TOO_LARGE`, `TOO_LARGE_LENGTH`, `LENGTH_MISMATCH`, `BAD_AUDIO_SIZE`, `BAD_SPEAKER_SIZE`, `BAD_PC_AUDIO_SIZE`, `BAD_SPEAKER_STATUS`, `FEATURE_NOT_NEGOTIATED`; у каждой `kind` есть `wire` (ASCII-код). `Localization.protocolErrorRes`/`sessionFailureMessage` сопоставляют вид с `error_protocol_*` и подставляют числа.

### 9.3. Сессия (`session/MicBridgeSession.kt`)

Один экземпляр `MicBridgeSession` на подключение; все потоки — daemon:

- `mb-control` — очередь команд `STATE`/`SPEAKER` (отправка никогда не выполняется в UI-потоке);
- `mb-connect` — TCP-подключение, `HELLO`/`HELLO_ACK`, инициализация `AudioRecord`, запуск потоков чтения и захвата;
- `mb-reader` — чтение кадров сервера (`PING`, `ERROR`, `BYE`, `PC_AUDIO`, `SPEAKER_STATUS`);
- `mb-capture` — чтение `AudioRecord` и отправка `AUDIO`;
- `mb-pc-audio` (в `PcAudioPlayer`) — запись в `AudioTrack`;
- короткоживущие `mb-disconnect`/`mb-fail` для идемпотентного завершения (`teardownStarted: AtomicBoolean`).

Все причины закрытия передаются как `SessionFailure` (без пользовательского текста), контроллер переводит их через `Localization.sessionFailureMessage`.

Подключение и рукопожатие:

- `Socket`: `tcpNoDelay = true`, `connect(InetSocketAddress(host, port), 5000)`, `soTimeout = 6000`. `HELLO` (Seq 0) с `features:["pcAudio","video"]`.
- Первый кадр читается синхронно в `mb-connect` (с `soTimeout = 6000`): `HELLO_ACK ok:true` → сохраняются `name` (если пусто — хост), `virtualMic`; `pcAudioSupported = "pcAudio" in Protocol.parseAckFeatures(ackText)`; `videoPort = Protocol.videoPortFromAck(ackText)` (отсутствие/неверный тип `features`/`videoPort` → 0, без падения); `onEstablished(serverName, virtualMic, pcAudioSupported, videoPort)` передаёт всё в контроллер. `HELLO_ACK ok:false` → `ServerRejected(ServerErrorResolver.resolve(error, message), REJECTED)`; `ERROR` → `ServerRejected(..., SERVER_ERROR)`; `BYE` → `ServerClosedDuringHandshake`; неожиданный тип → клиент отправляет `ERROR (protocol_error, unexpected_frame)` и `UnexpectedServerResponse`.
- Ошибки подключения: `ConnectTimeout`, `ConnectionRefused`, `NoRoute`, `UnknownHost(host)`, `SocketError(detail)`, `ConnectFailed(detail)`. После успешного `HELLO_ACK` при ошибке инициализации аудио отправляется `BYE` и `AudioInitFailed`.

Поток чтения:

- `PING` → немедленно `PONG` с тем же `Seq` (без изменения `txSeq`). Поток чтения не блокируется на воспроизведении: `PC_AUDIO` только кладётся в неблокирующую очередь плеера, поэтому `PING`→`PONG` работает и при активном PC-звуке.
- `ERROR` → `ServerRejected(..., SERVER_ERROR)` и закрытие без ответа.
- `BYE` → `ServerClosed`, закрытие без ответа (информационный баннер, `isError = false`).
- `PC_AUDIO`: если `pcAudioSupported == false` → `ProtocolException(FEATURE_NOT_NEGOTIATED)` (отправляется `ERROR`, соединение закрывается). Иначе проверяется размер ровно 1920 байт (`BAD_PC_AUDIO_SIZE`), кадр передаётся в `listener.onPcAudio(payload)` (контроллер кладёт в очередь плеера; до `enabled:true` и после `enabled:false` плеер кадры отбрасывает).
- `SPEAKER_STATUS`: если `pcAudioSupported == false` → `FEATURE_NOT_NEGOTIATED`. Иначе проверяется размер 1..1024 байт (`BAD_SPEAKER_STATUS`), JSON парсится `JSONObject` (ошибка парсинга → `BAD_SPEAKER_STATUS`, закрытие). `error` (непустой) резолвится `ServerErrorResolver.resolve(error, message)`; `enabled = (error отсутствует) && json.optBoolean("enabled", false)`. Состояние `speakerEngaged`/`speakerIntent` обновляется под `micLock`; `listener.onSpeakerStatus(SpeakerStatus(enabled, error))` вызывается вне блокировки. Это работает и для ответа на запрос, и для переключения из панели Windows (в т.ч. `enabled:true` без запроса телефона), и для самопроизвольной остановки захвата с ошибкой.
- `SPEAKER` от сервера (направление Android→Windows) игнорируется; `HELLO_ACK`/`AUDIO`/`STATE`/`PONG` от сервера игнорируются.
- `EOF`/`IOException` → `ConnectionLost`; `SocketTimeoutException` (6 с без кадров; при включённом `pcAudio` сервер шлёт `PC_AUDIO` каждые 20 мс, поэтому таймаут не срабатывает) → `ReadTimeout`.
- Некорректный кадр (`ProtocolException`) → отправляется `ERROR` с JSON `{"error":"protocol_error","message":"<wire-код>"}` (следующий `Seq`), затем `SessionFailure.Protocol(...)` и закрытие.

Запись и `Seq`:

- Единый `writeLock` вокруг `OutputStream.write/flush`; кадр кодируется целиком до записи; после записи — `flush()`.
- `HELLO` — `Seq 0`; далее единый `txSeq` увеличивается на 1 для каждого `STATE`, `AUDIO`, `SPEAKER`, `ERROR`, `BYE`; `PONG` повторяет `Seq` соответствующего `PING`.
- `setMicActive(active)`: под `micLock` меняется намерение `micActive`, в очередь `mb-control` ставится команда, слушателю сообщается состояние. Команда в `mb-control` под `micLock` отправляет `STATE 1`/`STATE 0` (если состояние на проводе ещё не совпадает) и обновляет `stateOnWire`. Поток захвата отправляет `AUDIO` под `micLock` только при `micActive && stateOnWire`.
- `requestSpeaker(enabled)`: если `pcAudioSupported == false` или сессия не активна — игнорируется (UI также блокирует кнопку). Иначе под `micLock` выставляется `speakerIntent`, в `mb-control` ставится команда. Команда под `micLock` отправляет `SPEAKER 1/0` через `sendWithNewSeq` (общий `txSeq`), обновляет `speakerEngaged = enabled`, `speakerIntent = enabled`; при ошибке записи — `SendSpeakerFailed` и завершение сессии.

Завершение (`teardown(sendBye, failure, isError)`):

- Идемпотентно (CAS). Под `micLock`: если `stateOnWire` и `handshakeDone` — `STATE 0`; если `sendBye && handshakeDone && pcAudioSupported && (speakerEngaged || speakerIntent)` — `SPEAKER 0` (включая случай pending-запроса); затем `stateOnWire = false`, `speakerEngaged = false`, `speakerIntent = false`. После блокировки, если `sendBye && handshakeDone` — `BYE`. Порядок: `STATE 0` → `SPEAKER 0` → `BYE`. При `BYE`/`ERROR`/таймауте/EOF сервера `sendBye = false`, `SPEAKER 0`/`BYE` не отправляются.
- Закрывается сокет, вызывается `AudioRecord.stop()` (не из UI-потока), очередь команд очищается и останавливается `mb-control`; `mb-capture` в `finally` вызывает `stop()`/`release()` для `AudioRecord` и освобождает AEC/NS.
- Слушателю один раз приходит `onClosed(failure, isError)`; контроллер сбрасывает состояние на `CONNECT`, сохраняет IP/порт, переводит `failure` в локализованный `UiMessage`, останавливает `PcAudioPlayer` и сервис.

`AudioRecord`:

- `AudioRecord.Builder`: 48000 Гц, моно, PCM16; источник `VOICE_COMMUNICATION`, при неудаче — `MIC`; буфер `max(minBufferSize, 4 × 1920)` байт. Проверяются `STATE_INITIALIZED` и `RECORDSTATE_RECORDING`; при неудаче — `AudioInitFailed`.
- При наличии включаются `AcousticEchoCanceler` и `NoiseSuppressor` (ошибки игнорируются).
- Захват читает блокирующим `read` ровно 1920 байт (960 сэмплов = 20 мс); при выключенном микрофоне кадр отбрасывается. Ошибки чтения → `MicReadFailed(null)` / `MicReadFailed(code)`.
- Уровень: `Protocol.pcm16LeRms` → `20·log10(rms/32768)`, отображение −60…0 дБ в 0..1; при активном микрофоне значение передаётся не чаще раза в 40 мс, при выключении — 0.

### 9.4. Состояние и логика «Звук ПК» (`session/PcSpeaker.kt`)

- `SpeakerStatus(enabled, error: ResolvedServerError?)` — разобранный `SPEAKER_STATUS`.
- `PcSpeakerState(supported, enabled, pending, pendingTarget, requestId, error: PcSpeakerError?)`; `PcSpeakerError` — `KnownCode(code)`, `ServerMessage(text)`, `Unknown`, `Timeout`, `PlayerError`.
- Чистая машина `PcSpeakerMachine` (покрыта JVM-тестами):
  - `established(supported)` — исходное состояние после рукопожатия (режим выключен); при `supported=false` запросы игнорируются, статусы не включают режим.
  - `requestToggle(state)` — `null`, если режим не поддержан или уже `pending`; иначе `pending=true`, `pendingTarget=!enabled`, `requestId+1`, `error=null`; `enabled` (подтверждённое сервером состояние) не меняется до ответа.
  - `status(state, status)` — ошибка сервера: `enabled=false`, `pending=false`, `error` = известный код / сообщение / `Unknown`; без ошибки: `enabled=status.enabled`, `pending=false`, `error=null`. Локальная `PlayerError` сохраняется, если следом приходит подтверждающий `enabled:false` (чтобы сообщение об ошибке `AudioTrack` не пропало); новый `enabled:true` или новый запрос очищают её. `enabled:true` без pending (включено с панели Windows) также включает режим.
  - `timeout(state, requestId)` — срабатывает только для текущего pending-запроса, сбрасывает `pending` и ставит `error=Timeout`, сохраняя подтверждённый `enabled`; устаревшие таймауты игнорируются.
  - `playerError(state)` — `enabled=false`, `pending=false`, `error=PlayerError`; `sendSpeakerOff = supported && (enabled || pending || pendingTarget)` — контроллер отправляет `SPEAKER 0`, чтобы ПК прекратил захват.
- В контроллере: `togglePcSpeaker()` вызывает `requestSpeaker(target)` и запускает таймер 3000 мс (`Protocol.SPEAKER_STATUS_TIMEOUT_MS`); при получении `SPEAKER_STATUS` таймер отменяется, по `enabled:true` вызывается `pcAudioPlayer.start()`, по `enabled:false`/ошибке — `pcAudioPlayer.stop()`. Повторные нажатия во время pending игнорируются. `PC_AUDIO`-кадры от сессии сразу передаются в `pcAudioPlayer.enqueueFrame`.
- Режим независим от микрофона: переключение страниц выключает только микрофон; звук ПК продолжает играть, а в шапке показывается чип. Выключается явной кнопкой, при отключении/«Назад»/действии уведомления, обрыве/ошибке сервера, а также при ошибке `AudioTrack` (с отправкой `SPEAKER 0`).
- Уход приложения в фон (`onStop`) не выключает ни микрофон, ни звук ПК — сессия продолжается в foreground service.

### 9.5. Воспроизведение PC-звука (`audio/PcAudioPlayer.kt`)

- `AudioTrack` создаётся и используется только в одном daemon-потоке `mb-pc-audio`; все вызовы `PcAudioPlayer` (`start`, `stop`, `enqueueFrame`, `release`) потокобезопасны и неблокирующие для вызывающего.
- Параметры: `AudioAttributes` `USAGE_MEDIA` / `CONTENT_TYPE_MUSIC` (медиа-вывод по умолчанию: динамик/наушники/Bluetooth, системная медиа-громкость), формат PCM16, 48000 Гц, моно (`CHANNEL_OUT_MONO`), `MODE_STREAM`. Размер буфера — `max(minBufferSize, 12 × 1920 = 23040 байт ≈ 240 мс)`; драйвер `AudioTrack.Builder().setBufferSizeInBytes(...)`.
- Очередь кадров: не более 8 кадров (≈160 мс); при переполнении удаляется самый старый кадр, чтобы не копить задержку. `enqueueFrame` отбрасывает кадры, если воспроизведение не запущено (до `enabled:true`/после `enabled:false`) или размер не 1920 байт.
- Поток-писатель: при активном `AudioTrack` берёт кадр из очереди; если очередь пуста — пишет кадр тишины (`ByteArray(1920)` нулей), чтобы поток не останавливался и не было щелчков; блокирующий `AudioTrack.write(..., WRITE_BLOCKING)` задаёт темп воспроизведения (~20 мс на кадр).
- `stop()`: `playing=false`, очередь очищается; поток-писатель вызывает `stop()` → `flush()` → `release()` для `AudioTrack` (если трек ещё создавался — после создания увидит команду `STOP` и освободит его). Повторный `start()` создаёт новый `AudioTrack`.
- Ошибки инициализации (`getMinBufferSize <= 0`, `state != STATE_INITIALIZED`, `play()` не перешёл в `PLAYSTATE_PLAYING`, исключения) и записи (`write < 0`, исключение) не роняют приложение: трек освобождается, `playing=false`, очередь очищается, вызывается `onError(INIT_FAILED/PLAYBACK_FAILED)` → контроллер переводит режим в выключенный, показывает `error_pc_audio_playback` и при необходимости отправляет `SPEAKER 0`.
- `release()` (вызывается при завершении процесса/очистке) останавливает поток и ждёт его завершения до 400 мс.

### 9.6. Видеопротокол MBV1 и камера (`video/*`)

- Согласование: аудио-`HELLO` содержит `features:["pcAudio","video"]`; сервер отвечает `HELLO_ACK` с `features`, включающим `"video"`, и `videoPort` (обычно `audioPort + 1`). Android считает видео доступным только при наличии обоих (`Protocol.videoPortFromAck`). При отсутствии видео кнопка «Камера» на экране «Подключено» неактивна с текстом `camera_unsupported`, видео-соединение не открывается, аудио работает как раньше.
- Видеосоединение открывается отдельным TCP-сокетом на `host:videoPort` только при включении камеры на экране `CameraScreen`. `VideoSession`: `tcpNoDelay = true`, `connect` 5000 мс, ожидание `ACK` 5000 мс (`soTimeout`), после рукопожатия `soTimeout = 6000` мс; потоки daemon: `mb-video-connect`, `mb-video-reader`, `mb-video-writer`, короткоживущий `mb-video-stop`.
- Формат кадра MBV1 — заголовок 16 байт (little-endian): magic `MBV1` (`0x4D 0x42 0x56 0x31`), Type (1 байт), Flags (1 байт; бит 0 = 1 — камера активна), Reserved (2 байта, 0), Seq (uint32), Length (uint32, ≤ 4 000 000), затем payload. Типы: `1 HELLO` (JSON), `2 ACK` (JSON), `3 FRAME` (payload = 16-байтовый заголовок кадра + JPEG), `5 PING` (пусто), `6 PONG` (пусто, Seq = Seq PING), `7 ERROR` (JSON `{"error":"...","message":"..."}`), `8 BYE` (пусто). Неизвестный тип/magic, короткий заголовок, Length > 4 000 000, несовпадение длины — `VideoProtocolException`; при получении некорректного кадра клиент отправляет `ERROR` с `error:"protocol_error"` и ASCII-кодом в `message` и закрывает видео-сессию (`VideoError.Protocol`).
- Рукопожатие: Android → `HELLO` (Seq 0, flags=1): `{"app":"MicBridge","version":"2.0.0","device":"<Build.MODEL>","codec":"mjpeg","width":1280,"height":720,"fps":15}`. Windows → `ACK` (Seq 0): `{"ok":true,"codec":"mjpeg","width":1280,"height":720,"fps":15}` либо `{"ok":false,"error":"busy|not_connected|unsupported_video","message":"..."}` и закрытие. Ошибка/таймаут/неожиданный кадр до `ACK ok:true` → `VideoError` (`ServerCode`/`ServerMessage`/`HandshakeTimeout`/`ConnectionLost`/`Protocol`), камера останавливается, аудиосессия не затрагивается.
- Поток: Android → `FRAME` (Seq 1, 2, …; flags=1): payload = `PtsMs` (uint64 LE, монотонные мс от начала захвата), `Width` (uint16 LE, 16..1920), `Height` (uint16 LE, 16..1920), `JpegLength` (uint32 LE, 100..3 000 000), затем JPEG (baseline, YCbCr 4:2:0, качество 70, без EXIF-поворотов). `Length` заголовка MBV1 = `16 + JpegLength`. Клиент проверяет размеры/длину до отправки и отбрасывает некорректные кадры, не разрывая соединение.
- `sendJpeg(ptsMs, width, height, jpeg)` не блокирует вызывающий поток: под `frameLock` сохраняется только последний ожидающий кадр (предыдущий ожидающий заменяется — очередь не копится); `mb-video-writer` забирает его, строит payload, выделяет следующий `Seq` под общим `writeLock` и отправляет. `HELLO` использует Seq 0, далее `txSeq` начинается с 1 для `FRAME`/`ERROR`/`BYE`; `PONG` повторяет Seq `PING` без изменения `txSeq`.
- Чтение: `PING` → немедленно `PONG` с тем же Seq; `ERROR` → `VideoError.ServerCode`/`ServerMessage` (или `Protocol` при битом JSON) и закрытие; `BYE` → `VideoError.ServerClosed`; `SocketTimeoutException` (6 с) → `ReadTimeout`; `EOF`/`IOException` → `ConnectionLost`. `onFailed(error)` вызывается один раз из фонового потока; контроллер проверяет, что это всё ещё текущая видео-сессия, и переводит `VideoState` в `Error(error)` (камера отвязывается, аудио не трогается).
- Остановка: `VideoSession.stop()` идемпотентно (CAS), при готовой сессии отправляет `BYE` в отдельном потоке, закрывает сокет, очищает ожидающий кадр и будит writer; callback `onFailed` не вызывается. `stopVideo()`/`stopVideoSession()` вызываются при выключении камеры, «Назад»/уходе с экрана, `onStop`, отключении и обрыве аудиосессии; при отключении/обрыве аудиосессии сервер также закрывает видео-соединение.
- Состояния (`video/VideoState.kt`, чистый Kotlin): `VideoState` — `Idle`, `Connecting`, `Streaming`, `Error(VideoError)`, `Unsupported`; `VideoEvent` — `Reset(supported)`, `Start`, `Connected`, `Failed(error)`, `Stopped`. `VideoStateMachine.reduce`: `Reset` → `Idle`/`Unsupported`; `Start` из `Idle`/`Error` → `Connecting`; `Connected` из `Connecting` → `Streaming`; `Failed` из `Connecting`/`Streaming` → `Error`; `Stopped` → `Idle` (кроме `Unsupported`). Контроллер хранит `videoHost`/`videoPort`, полученные из аудио-рукопожатия, и `videoSession`; при новом подключении/отключении аудио видео-состояние сбрасывается.
- Захват камеры и UI описаны в разделе 5.4 (`CameraScreen`, `VideoFrameAnalyzer`, `YuvConverter`, CameraX front camera, JPEG q70, ~15 fps). Разрешение `CAMERA` уже есть в манифесте; новых разрешений и типов foreground service нет (`foregroundServiceType="microphone"`).

## 10. Сохранение IP и порта

- `SharedPreferences("micbridge_prefs", MODE_PRIVATE)`: `last_ip` (String, по умолчанию `""`), `last_port` (Int, по умолчанию `47800`).
- Запись: при вводе IP (отфильтрованное значение), при вводе корректного порта (1..65535), при успешном подключении и при успешном разборе QR. Чтение — при создании контроллера; порт ограничивается 1..65535.

## 11. Сборка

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

## 12. Фактические результаты проверки

### 12.1. Сборка, unit-тесты и локализация

- `scripts\build-android.ps1 -WithTests` — **успешно**; `dist/android/MicBridge.apk` — 19 300 330 байт (debug), SHA-256 `D8162DA2BAC43CF2CF73445AA563922CC09B4E9FE9E6759E2343352209794C72`.
- `aapt2 dump badging`: `package: name='com.micbridge.app' versionCode='4' versionName='2.0.0'`; разрешения `INTERNET`, `ACCESS_NETWORK_STATE`, `RECORD_AUDIO`, `CAMERA`, `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_MICROPHONE`, `POST_NOTIFICATIONS`, `REQUEST_INSTALL_PACKAGES` (новых разрешений нет). `aapt2 dump xmltree AndroidManifest.xml`: application `com.micbridge.app.MicBridgeApplication`; service `com.micbridge.app.MicBridgeService` (`stopWithTask=false`, `foregroundServiceType=0x80` — `microphone`); provider `androidx.core.content.FileProvider` с authority `com.micbridge.app.fileprovider`, `grantUriPermissions=true`, meta-data `android.support.FILE_PROVIDER_PATHS`; `res/xml/file_paths.xml` содержит `cache-path name="updates" path="updates/"`.
- `testDebugUnitTest` — **117/117** тестов, 0 ошибок/падений/пропусков:
  - `ProtocolTest` — 26: layout/Seq/все типы 1..11, отказ при типе 12, `SPEAKER` (1 байт 0/1, отказ при 0/2 байтах и значении 2), `PC_AUDIO` (ровно 1920 байт, отказ при 1919/1921), `SPEAKER_STATUS` (1..1024 байт), `HELLO` с версией `2.0.0` и `features:["pcAudio","video"]`, `parseAckFeatures` (наличие, отсутствие, не-массив, нестроковые элементы, пустой массив, вложенное поле, экранирование, битый JSON), `videoPort`/`videoPortFromAck` (наличие/отсутствие `video`, порт 1..65535, 0/65536/−1/строка/дробное/булево, вложенное поле, старый сервер без видео), `HELLO` JSON и экранирование, RMS.
  - `QrParserTest` — 17: разбор QR и валидация IP/хоста/порта с кодами причин.
  - `LocalizationTest` — 15: 9 известных wire-кодов (включая `unsupported_feature`, `pc_audio_unavailable`), приоритет известного кода над `message`, неизвестный код/fallback, маппинг PC-ошибок (`pc_audio_unavailable`, `ServerMessage`, `Unknown`, `Timeout`, `PlayerError`), маппинг 9 ошибок обновления (`update_error_*`), маппинг ошибок видео (`error_video_*`, коды `busy`/`not_connected`/`unsupported_video`/`protocol_error`, `ServerMessage`, уникальность ресурсов), уникальность и ненулевость `R.string` для кодов сервера/валидации/QR/протокола.
  - `PcSpeakerStateTest` — 16: неподдерживаемый режим, pending/повторные нажатия, подтверждение `enabled:true/false`, включение с панели Windows, ошибки сервера (известный код/сообщение/неизвестная), таймаут и устаревший таймаут, очистка ошибки новым запросом, ошибка плеера (включён/pending/выключен/неподдерживается), сохранение `PlayerError` при подтверждающем `enabled:false`.
  - `UpdateModelsTest` — 19: semver (`v1.3.0`/суффиксы/числовое сравнение/невалидные строки), JSON релиза (ассеты, `draft`/`prerelease`, битый JSON, устойчивость к некорректным ассетам, экранирование/unicode), выбор APK-ассета (версия/android/fallback/регистр), `SHA256SUMS.txt`, `digest`, парсинг/поиск хэшей, имя кэш-файла, форматирование прогресса (0/42/100/NaN/clamp), whitelist HTTPS-доменов GitHub, переходы состояний (проверка/ошибки auto/manual, загрузка/прогресс/отмена/ошибка, установка/повтор), SHA-256 (векторы `abc`, пустая строка, длинная строка).
  - `VideoProtocolTest` — 14: 16-байтовый заголовок MBV1 (magic/type/flags/reserved/Seq/Length LE), все типы 1/2/3/5/6/7/8, отказ неизвестного типа/битого magic/слишком большой длины/короткого заголовка/несовпадения длины, лимит payload 4 000 000, HELLO JSON (2.0.0, `mjpeg`, 1280×720, 15 fps, экранирование), разбор ACK `ok:true` (включая значения по умолчанию), ACK `ok:false` (`busy`/`not_connected`/`unsupported_video`/`protocol_error`, неизвестный код+сообщение, пустое сообщение), `ERROR` JSON, FRAME payload (PtsMs uint64 LE, Width/Height uint16 LE, JpegLength uint32 LE, JPEG), границы 16..1920 и 100..3 000 000, отказ при неверных размерах/длине.
  - `VideoStateTest` — 6: `Reset(supported)`, `Start` только из `Idle`/`Error`, `Connected` из `Connecting`, `Failed` только из `Connecting`/`Streaming`, `Stopped` (кроме `Unsupported`), полный жизненный цикл.
  - `YuvConverterTest` — 4: плотный YUV→NV21 (порядок VU), `rowStride` с паддингом, `pixelStride=2` (полупланарные U/V), нечётные размеры округляются до чётных.
- `scripts\verify-android-localization.ps1` — **OK** (вывод — `artifacts/android/localization-verify.txt`): 14 файлов `strings.xml` (`values` + 12 переводов + `values-b+zh+Hant`) по **171 ключу**, наборы ключей и плейсхолдеры совпадают, пустых значений нет, `zh-Hant` совпадает с английским fallback; 30 основных `.kt` без кириллицы; 171 ссылка `R.string.*` разрешена, неиспользуемых ключей 0.
- `aapt2 dump resources` подтверждает в APK строки камеры и видео во всех конфигурациях: например, `camera_title`: `()` «Camera», `(ru)` «Камера», `(de)` «Kamera», `(fr)` «Caméra», `(zh)` «摄像头», `(ja)` «カメラ», `(b+zh+Hant)` «Camera»; `camera_unsupported`: `()` «Camera is not supported by the server», `(ru)` «Камера не поддерживается сервером», `(zh)` «服务器不支持摄像头», `(b+zh+Hant)` «Camera is not supported by the server»; `error_video_busy`/`error_video_not_connected`/`error_video_unsupported`/`error_video_protocol` также присутствуют на всех языках и в `zh-Hant` fallback.
- Проверка выполнена **без запуска Android-эмулятора/устройства** и без установки APK на устройство (по требованию пользователя).

### 12.2. Эмулятор `wp_test` (Android 14, x86_64, headless, `-no-audio`)

Проверки ниже относятся к сборке v1.0.0 (до локализации, адаптивного layout, PC-звука, foreground service, трёх страниц и камеры) и выполнены с локальным mock TCP-сервером на хосте (`10.0.2.2:47800`); скриншоты — в `artifacts/android/` (01–25). Сетевой/аудио-код для микрофона при развитии v1.1–v2.0 не менялся, кроме расширения протокола и текстового представления ошибок.

| Проверка | Результат | Артефакт/подтверждение |
|---|---|---|
| Запуск, экран подключения, отсутствие FATAL | пройдено (v1.0.0) | `01-connect.png`, `25-final-connect-screen.png`; logcat без `FATAL EXCEPTION` |
| Валидация: пустой IP; порт `0` | пройдено (v1.0.0) | `02-validation-empty-ip.png`, `03-validation-bad-port.png` |
| Отказ в `RECORD_AUDIO` / `CAMERA` | пройдено (v1.0.0) | `04-permission-dialog.png`, `05-mic-permission-denied.png`, `19-camera-permission-denied.png` |
| Недоступный сервер `10.0.2.2:47899` | пройдено (v1.0.0) | `06-connect-refused.png`, приложение не падает |
| Сканер QR открывается, камера эмулятора (виртуальная сцена), отмена | пройдено (v1.0.0) | `07-camera-permission-dialog.png`, `08-scanner.png` |
| Рукопожатие, `PING`→`PONG`, PTT (`STATE 1`, 142 кадра `AUDIO` по 1920 байт, `STATE 0`), переключатель | пройдено (v1.0.0) | `09-connected-ptt.png` … `13-connected-toggle-active.png`; лог mock-сервера |
| Смена страницы при активном микрофоне → `STATE 0`; «Отключиться» при активном микрофоне → `STATE 0`, `BYE` | пройдено (v1.0.0) | `14-page-switched-mic-off.png`, `15-disconnected.png` |
| «Назад» на подключённом экране; уход в фон (Home) — тогда отключал сессию | пройдено (v1.0.0) | в логе `BYE`; поведение onStop изменено в v1.1 (см. 12.3) |
| Обрыв сервера, `busy`, `virtual_mic_unavailable`, таймауты, `BYE`/`ERROR`/битый кадр | пройдено (v1.0.0) | `16-server-dropped.png`, `17-busy-rejected.png`, `18-virtual-mic-unavailable.png`, `20-hello-timeout.png` … `24-protocol-error.png` |
| Сохранение IP/порта | пройдено (v1.0.0) | поля содержат `10.0.2.2` и `47800` |

### 12.3. Ограничения проверок и особенности

- После реализации v1.1, v1.3 и v2.0 (PC-звук, foreground service, три страницы, защита PTT, апдейтер, камера/видео, новые переводы) эмулятор и реальное устройство **не запускались**. Не проверялось на устройстве:
  - камера и видео v2.0.0: предпросмотр фронтальной камеры через CameraX `PreviewView` и привязка `Preview` + `ImageAnalysis` (`DEFAULT_FRONT_CAMERA`, `STRATEGY_KEEP_ONLY_LATEST`, `targetResolution 1280×720`, `targetRotation ROTATION_90`), фактическое разрешение/ориентация кадров на разных устройствах, конвертация `YUV_420_888` → NV21 (rowStride/pixelStride) → JPEG q70, реальная частота ~15 fps и размер JPEG, плавность предпросмотра, отсутствие переполнения очереди отправки (замена ожидающего кадра);
  - видеопротокол MBV1 вживую с Windows-видеосервером: согласование `features:["pcAudio","video"]` и `videoPort` в `HELLO_ACK`, открытие отдельного TCP-соединения на `videoPort`, `HELLO`/`ACK ok:true`, отправка `FRAME` (Seq 1, 2, …), `PING`→`PONG`, декодирование и публикация кадров в `MicBridge Virtual Camera`, `ACK ok:false` (`busy`/`not_connected`/`unsupported_video`), `ERROR` (`protocol_error`), `BYE` при выключении камеры/уходе с экрана/`onStop`/отключении аудио, таймауты 5 с (ACK) и 6 с (чтение), закрытие видео сервером при обрыве аудиосессии, совместимость со старым сервером без видео (неактивная кнопка «Камера» и сообщение `camera_unsupported`);
  - экран «Камера»: запрос/отказ `CAMERA` при открытии и включении, отображение «Камера выключена»/«Подключение…»/«Передача видео на ПК»/ошибок, кнопки «Включить камеру»/«Выключить камеру»/«Повторить», «Назад» и системная кнопка «Назад», отсутствие вертикального скролла и вписывание на реальных размерах экрана (включая длинные переводы), подсказка `camera_hint`, поведение при отсутствии фронтальной камеры/ошибке привязки CameraX, остановка камеры при `onStop` с продолжением аудиосессии, возврат на экран «Камера» после фона (камера выключена);
  - отображение кадров с телефона в `MicBridge Virtual Camera` в программах ПК (Zoom/Discord/браузер/OBS/Windows Camera), заглушка «нет сигнала» при остановленной камере, масштабирование кадров, отличных от 1280×720, и работа голосового микрофона/PC-звука одновременно с видео;
  - обновления из GitHub Releases: реальный запрос к `api.github.com` и разбор живого ответа, скачивание APK по HTTPS с редиректами GitHub, прогресс/отмена загрузки, совпадение и несовпадение SHA-256, fallback на `SHA256SUMS.txt`, переиспользование файла из `cacheDir/updates/`, открытие системного установщика через `FileProvider`, диалог подтверждения установки, `REQUEST_INSTALL_PACKAGES`/`canRequestPackageInstalls()`, переход в `Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES` и повторная установка после возврата, ошибки отсутствия установщика/сети/ассета, поведение при активной сессии и сохранение состояния обновления при переходе на экран «Подключено» и обратно, внешний вид карточки обновлений и её вписывание в экран подключения (включая длинные переводы);
  - `AudioTrack`: инициализация/воспроизведение `PC_AUDIO`, маршрутизация на медиа-устройство по умолчанию (динамик/наушники/Bluetooth), системная громкость, тишина при отсутствии данных, задержка/переполнение очереди, обработка ошибок `AudioTrack`;
  - протокол `pcAudio` вживую: согласование `features`, `SPEAKER 1/0`, `SPEAKER_STATUS` (включая включение с панели Windows и `pc_audio_unavailable`), таймаут 3 с, приём `PC_AUDIO`, `PING`→`PONG` при активном PC-звуке, совместимость со старым сервером без `pcAudio` (недоступная кнопка);
  - foreground service на Android 13/14: запуск FGS типа `microphone` с переднего плана, запрос/отказ `POST_NOTIFICATIONS`, постоянное уведомление и действие «Отключиться», продолжение сессии/микрофона/звука ПК в фоне и при выключенном экране, поведение при свайпе задачи (`stopWithTask=false`), корректная остановка сервиса при отключении/ошибке;
  - UI трёх страниц и вкладок: отсутствие обрезки подписей вкладок и длинных строк (de/fr/es/pt/id/hi и др.), вписывание кнопки/баннеров без вертикального скролла на реальных размерах экрана, чип «Звук ПК вкл» в шапке, вид pending/unsupported/error состояний;
  - защита PTT от перехвата свайпом в реальном касании (что pager не забирает жест при удержании и снова свайпается после отпускания/отмены);
  - повторный вход в Activity при активной сессии (сохранение экрана/страницы).
- Проверены только компиляция, 117 unit-тестов, полнота/плейсхолдеры 171 ключа × 14 файлов, наличие разрешений/сервиса/провайдера/строк в APK. Визуальная и функциональная приёмка v1.1–v2.0 — на реальном телефоне.
- Скриншоты 01–25 отражают UI v1.0.0 (две страницы, русские строки в коде, старая кнопка без адаптива) и не показывают v1.1–v2.0.
- Эмулятор с `-no-audio` давал тишину при записи; реальный звук микрофона и PC-звука проверяется на телефоне.
- Android 14+ разрешает FGS типа `microphone` только при выданном `RECORD_AUDIO` и запуске из foreground; при отказе в `POST_NOTIFICATIONS` уведомление сервиса может быть не видно в шторке (сервис продолжает работать). Если `startForegroundService` бросит исключение (например, запуск не из foreground), оно перехватывается: сессия работает, пока приложение видимо, но без фонового удержания.
- На Android 12+ системный индикатор использования микрофона горит всё время сессии (поток захвата непрерывно читает и отбрасывает данные при выключенном микрофоне); в фоне это ожидаемо для foreground service типа `microphone`.
- Экран подключения прокручивается и учитывает IME; подключённый экран — без вертикального скролла с адаптивными кнопками.
- Сквозная проверка с Windows-сервером (включая `pcAudio` и видео) выполняется на реальном телефоне отдельно.
- В v2.0.0 камера работает только на переднем плане и на экране «Камера»; при уходе в фон/блокировке экрана видео останавливается (аудиосессия и PC-звук продолжают работать). Видео-ошибки не завершают аудиосессию; при отключении/обрыве аудиосессии видео останавливается.

## 13. Критерии готовности

- `assembleDebug` проходит без ошибок; APK лежит в `dist/android/MicBridge.apk` — выполнено (v2.0.0, versionCode 4).
- APK устанавливается на устройство, приложение запускается, показывает экран подключения — выполнено ранее на v1.0.0; сборки v1.1–v2.0 на устройстве не перепроверялись (эмулятор не запускался).
- Ручной ввод IP/порта и разбор строки QR работают; ошибки ввода и подключения показываются понятно — логика покрыта unit-тестами.
- Протокол MicBridge v1 с расширениями `pcAudio` и `video`: `HELLO` с `features:["pcAudio","video"]` и версией `2.0.0`, разбор `HELLO_ACK.features`/`videoPort`, кадры `SPEAKER`/`PC_AUDIO`/`SPEAKER_STATUS`, приоритет кодов ошибок, отказ при кадрах 10/11 без согласования, `videoPortFromAck` (0 при отсутствии `video`/порта или невалидных значениях) — покрыто unit-тестами; живой обмен с Windows-сервером — на реальном телефоне.
- Видео v2.0.0: отдельный экран «Камера» с кнопкой «Назад», `PreviewView`, переключателем «Включить камеру»/«Выключить камеру», статусами, ошибками/повтором и подсказкой, без вертикального скролла; кнопка «Камера» на экране «Подключено» активна только при согласованном `video`; `VideoProtocol` (MBV1 16-байтовый заголовок, типы 1/2/3/5/6/7/8, HELLO/ACK/ERROR JSON, FRAME payload, лимиты), `VideoSession` (TCP на `host:videoPort`, `HELLO`/`ACK` с таймаутом 5 с, `FRAME` Seq 1,2…, `PING`→`PONG`, `BYE`/`ERROR`/EOF/таймаут 6 с, очередь с заменой ожидающего кадра, `tcpNoDelay`), `VideoStateMachine` (`Idle`/`Connecting`/`Streaming`/`Error`/`Unsupported`), `YuvConverter` (`YUV_420_888` → NV21 с учётом stride), `VideoFrameAnalyzer` (CameraX front, JPEG q70, ~15 fps), локализованные ошибки `busy`/`not_connected`/`unsupported_video`/`protocol_error` и сетевые/камерные ошибки — реализовано; чистая логика покрыта 24 unit-тестами, CameraX/JPEG/живой видеообмен на устройстве не проверялись. Камера останавливается при выключении, «Назад», уходе с экрана, `onStop`, отключении/обрыве аудио и ошибке видео; аудиосессия при ошибках/остановке камеры продолжает работать.
- «Динамик ПК»: страница с адаптивной кнопкой, pending/on/off/error/unsupported, таймаут 3 с, чип в шапке, независимость от микрофона, `PC_AUDIO` в `PcAudioPlayer` (AudioTrack, очередь с отбрасыванием старых, тишина, stop/flush/release, ошибки не роняют приложение) — реализовано, чистая логика покрыта тестами, `AudioTrack` на устройстве не проверялся.
- Фоновый режим: сессия принадлежит app-scoped `MicBridgeController`; `MicBridgeService` (foreground, type `microphone`) запускается при подключении, обновляет уведомление и останавливается при отключении/ошибке; `MainActivity.onStop` не отключает аудиосессию, но останавливает камеру/видео; `onTaskRemoved` не завершает сервис; `onDestroy` освобождает ресурсы — реализовано, на устройстве не проверялось.
- PTT: микрофон активен только при удержании; пока палец на кнопке, pager не перехватывает свайп (`userScrollEnabled = !pttHolding`); свайп между страницами вне удержания и вкладки работают; при смене страницы/отключении/обрыве микрофон выключается — реализовано, на устройстве не проверялось.
- Обновления из GitHub Releases: `UpdateManager`/`UpdateClient`/`UpdateModels` проверяют последний релиз (таймаут 10 с, `User-Agent: MicBridge/2.0.0`, только HTTPS-домены GitHub), сравнивают semver, выбирают APK-ассет, берут SHA-256 из `digest` или `SHA256SUMS.txt` (без контрольной суммы установка не выполняется), скачивают в `cacheDir/updates/MicBridge-<версия>.apk` с прогрессом/отменой и проверкой SHA-256, переиспользуют проверенный кэш, запрашивают разрешение неизвестных источников через `Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES` и запускают установщик через `FileProvider` (`ACTION_VIEW`, `application/vnd.android.package-archive`, `FLAG_GRANT_READ_URI_PERMISSION | FLAG_ACTIVITY_NEW_TASK`); автопроверка один раз при показе экрана подключения (ошибки тихо), ручная — с локализованными статусами/ошибками, установка не запускается во время активной сессии — реализовано; чистые функции и состояния покрыты 19 тестами, на устройстве загрузка/установка не проверялись.
- Локализация: 13 языков (`en` + 12) + `zh-Hant` fallback, по 171 ключу, одинаковый набор и плейсхолдеры; `verify-android-localization.ps1` проходит; известные коды ошибок, `pc_audio_unavailable`, ошибки обновлений и ошибки видео показывают локализованный текст Android.
- `docs/android.md` отражает фактическую реализацию и результаты проверки.
