# Планы и текущее состояние

Документ фиксирует, что реализовано в проекте сейчас и что планируется. История изменений не ведётся.

## Текущее состояние

Версия **2.1.0** (Windows-приложение, установщик, media source виртуальной камеры, Android-приложение).

| Область | Состояние |
|---|---|
| Документация, протокол v1 (+ `pcAudio` и видео MBV1), контракт обновлений | зафиксированы (`docs/protocol.md`, `docs/updates.md`, `docs/webcam.md`); формат MBV1 в 2.1.0 не менялся |
| Свой виртуальный микрофон MicBridge (UnitraMic v0.1.0, MIT, подпись Microsoft) | установлен и проверен: endpoints `Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)`, звук через него проходит; установщик 2.1.0 (190 тестов) с guard default playback, ожиданием исчезновения endpoints, repair path и очисткой автозапуска проверен с UAC |
| Виртуальная веб-камера `MicBridge Virtual Camera` (Media Foundation Virtual Camera, user-mode) | реализовано и проверено на Windows 11 22000 x64: media source `MicBridge.VCam.Source.dll` без изменений (RGB32/NV12, shared memory), регистрация COM установщиком, **камера создаётся только после подключения телефона и удаляется при отключении/остановке сервера/выходе** (`VirtualCameraCoordinator`), живой жизненный цикл 0 → 1 устройство → кадр в `MediaCapture` → 0 устройств; **keepalive в паузе 2 с** — кадр на камере остаётся живым (`live21b_pause.png`, 9 публикаций, без мигания заглушки); `--vcam-status` → `Available`; реальный Android-телефон не проверялся (`docs/webcam.md`) |
| Запуск с Windows | реализовано: HKCU `Software\Microsoft\Windows\CurrentVersion\Run`, значение `MicBridge` = `"<полный путь к MicBridge.exe>"`, `startWithWindows` в `settings.json` (по умолчанию `false`), фоновая синхронизация при старте, тумблер «Запуск с Windows» в панели, CLI `--autostart-status`/`--autostart on|off`, очистка значения установщиком при удалении; живой CLI-цикл on/off проверен, в профиле пользователя автозапуск включён, запуск после входа в Windows не проверялся |
| Windows-приложение 2.1.0 | **471 unit-тест** (включая `JpegAndSharedFrameTests` 7, `VideoFramePipelineTests` 6, `VirtualCameraCoordinatorTests` 12, `AutostartTests` 10, `UpdateTests` 57, `LocalizationTests` 82 для 113 ключей ×13); mock-видео harness 9/9; keepalive/30 fps harness **14/14** (30/30 публикаций, 30,3 fps, пауза 1,3 с без заглушки, остановка после `BYE`); E2E через UnitraMic 15/15; `pcAudio` 25/25, ошибки 6/6; `--check-updates` — реальный API (`2.1.0`, последний опубликованный релиз v2.0.0 старше); панель/UI/локализация live-скриншотами в 2.1.0 не перегенерированы |
| Android-приложение 2.1.0 | **141 unit-тест** (включая `YuvConverterRotatedTest` 6, `FrameSizingTest` 7, `Nv21RotatorTest` 10, `YuvConverterTest` 5), локализация 174 ключа × 14 файлов; экран «Камера»: `ROTATION_0`, `rotationDegrees` + ручной поворот 0–270°, однопроходная `YuvConverter.convertRotated` в переиспользуемый буфер, JPEG q65, цель ~30 fps (`VIDEO_FPS=30`, `FRAME_INTERVAL_NS=33 мс`), переключение фронтальная (по умолчанию)/основная без разрыва MBV1; `HELLO` 2.1.0 с `features:["pcAudio","video"]`, `videoPort`; апдейтер из GitHub; на реальном устройстве/эмуляторе не проверялось (пользователь тестирует) |
| Обновления из GitHub Releases | реализованы в обоих приложениях; Windows — 57 unit-тестов + реальный API-чек; живая замена exe/Setup, переход 2.0.0 → 2.1.0 и 1.3.0 → 2.1.0 не выполнялись; Android — 19 unit-тестов, установка на устройстве не проверялась |
| Защита от цифрового эха | реализована: установщик возвращает физический default playback, `DefaultPlaybackGuard` в приложении, `PcAudioDeviceSelector` исключает виртуальные микрофонные рендеры; проверено 3 сценариями no-feedback 8/8 (v1.3.0; код в 2.0.0/v2.1.0 не менялся) |
| Сборки в `dist/` | `MicBridge.exe` — 66 347 233 байта, SHA-256 `E17EA8792D02E7A1E3C136C066F157E1A2F3F1081B1FCAEA249CB9EE7AC42319` (2.1.0, плавность/keepalive); `MicBridge.Setup.exe` — 68 080 168 байт, SHA-256 `6C3A6F9CF150657010264586F874465BA569F0AAEB5F7F64DB61695A04ACBDB0` (2.1.0); `MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89` (2.0.0.0); `MicBridge.apk` — 19 464 946 байт, SHA-256 `9C38283333E8EF7391571A69723DD6ABD740C90A7BE8359D7AF5A914D38775D9` (2.1.0, versionCode 5) |
| Публикация | репозиторий https://github.com/ghzcool/MicBridge; релиз `v2.1.0` https://github.com/ghzcool/MicBridge/releases/tag/v2.1.0 (ассеты: `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-2.1.0-windows-x64.zip`, `MicBridge-2.1.0-android.apk`, `SHA256SUMS.txt`); предыдущие — `v2.0.0`, `v1.3.0`, `v1.2.0`, `v1.1.0`, `v1.0.0` |

## Реализовано в версии 2.1.0

- **Жизненный цикл камеры по подключению:** `VirtualCameraCoordinator` создаёт `VirtualCameraHost` в фоне только после `ClientChanged` с не-null `ClientInfo` (после `HELLO_ACK`) и удаляет камеру при `ClientChanged(null)`, остановке/перезапуске сервера и выходе; быстрые connect/disconnect/connect и ошибки старта обрабатываются, ошибки не ломают аудио. `VirtualCameraUiStateResolver` учитывает `phoneConnected`. `--vcam-status` оставлен как временная диагностика.
- **Запуск с Windows:** `AppSettings.StartWithWindows` (`startWithWindows`, строгий bool, по умолчанию `false`), `AutostartManager` (`IRegistryValueStore`/`WindowsRunRegistryStore`, HKCU Run, значение `MicBridge`), фоновая синхронизация при старте, тумблер «Запуск с Windows» в панели с откатом при ошибке, CLI `--autostart-status`/`--autostart on|off`.
- **Плавность видео (2.1.0):** Windows `VideoFramePipeline` — неблокирующий троттлинг публикации 30 мс и keepalive последнего кадра при активной видео-сессии и паузе >200 мс (повтор с обновлением heartbeat/Sequence/Generation, сохраняя FrameTimestampMs, ~5 раз/с; только после первого кадра; немедленная остановка при `BYE`/ошибке/остановке; старый кадр в новую сессию не попадает), переиспользуемая сессия декодера `JpegFrameDecodeSession` (один Bitmap 1280×720 + Graphics, 1:1 `NearestNeighbor` для 1280×720, `Bilinear` + letterbox для остальных, ~3,6/6,5 мс), статистика сессии в журнале (получено/декодировано/опубликовано/keepalive/ошибок/длительность/fps). Android — цель 30 fps (`VIDEO_FPS=30`, `FRAME_INTERVAL_NS=33 мс`), однопроходная `YuvConverter.convertRotated` (Y/U/V → повёрнутый NV21 в переиспользуемый буфер без промежуточного NV21/`Nv21Rotator`), JPEG q65 и переиспользуемый `ByteArrayOutputStream`, защитный fallback на неповёрнутый кадр/Bitmap-поворот и `FrameSizing` для >1920. Живой keepalive в паузе 2 с проверен (`live21b_pause.png`, 9 публикаций); реальный Android 30 fps тестирует пользователь.
- **Android-камера:** исправленная ориентация (`setTargetRotation(Surface.ROTATION_0)` для Preview/ImageAnalysis), учёт `imageInfo.rotationDegrees`, ручной поворот 0→90→180→270° (`Nv21Rotator`, кнопка с подписью текущего угла), переключение камер фронтальная (по умолчанию) / основная без разрыва MBV1/аудио, компактный ряд из двух кнопок, обобщённая `error_video_camera_unavailable`; 3 новых строковых ключа (всего 28 ключей камеры/видео, 174 в Android).
- **Установщик 2.1.0:** ожидание фактического исчезновения endpoints/устройства/Unitra INF после удаления (400 мс, до 10 с), repair path для проблемного существующего Unitra-устройства (удаление/пересоздание перед привязкой, одна попытка после таймаута без reboot), best-effort очистка значения `MicBridge` в HKCU Run при удалении; 190 unit-тестов.
- **Совместимость обновлений:** 2.0.0 → 2.1.0 — автообновление без ручного Setup (камера уже зарегистрирована); 1.3.0 → 2.1.0 — однократный ручной запуск `MicBridge.Setup.exe` 2.0.0+ для регистрации камеры. Формат MBV1 не изменился.

## Реализовано ранее (сохраняется в 2.1.0)

- **Виртуальный микрофон MicBridge** (UnitraMic v0.1.0, MIT, подпись Microsoft), приоритет Unitra → Steam → VB-Cable, установщик с UAC, статусом и удалением; защита default playback от назначения виртуального микрофонного рендера.
- **«Звук ПК» (`pcAudio`)**: WASAPI loopback физического устройства по умолчанию → PCM16 моно 48 кГц → `PC_AUDIO`; независимый режим, синхронизация `SPEAKER_STATUS`, исключение цифрового эха «микрофон → звук ПК → телефон».
- **Виртуальная веб-камера (2.0.0):** Android-экран «Камера» (CameraX, MJPEG, MBV1 на `audioPort + 1`), Windows `VideoServer`, GDI+ JPEG → BGRA32 1280×720 (letterbox), разделяемая память `Global\MicBridge.VCam.Frame`, media source `MicBridge.VCam.Source.dll` (.NET 10 NativeAOT, RGB32/NV12, заглушка), COM-регистрация установщиком, строка «Виртуальная камера» в панели.
- **Android:** три страницы (Push-to-talk, Микрофон, Звук ПК), защита PTT от свайпа, foreground service (тип `microphone`), локализация, апдейтер из GitHub Releases.
- **Обновления из GitHub Releases** в обоих приложениях, контракт ассетов `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk`, `SHA256SUMS.txt`.

## Ближайшая проверка на реальном телефоне

- Установить Android 2.1.0; проверить подключение к Windows 2.1.0 (`HELLO_ACK` с `features:["pcAudio","video"]` и `videoPort`), голос в `Microphone Array (Unitra Virtual Audio Cable)`, «Звук ПК» без эха, PTT, фон/уведомление, локализацию.
- Проверить экран «Камера»: разрешение `CAMERA`, предпросмотр фронтальной камеры, ориентацию и `rotationDegrees`, ручной поворот 0→90→180→270° (включая кадры 720×1280/1280×720), переключение на основную и обратно без разрыва MBV1/аудио, ошибку при отсутствии камеры; фактическую частоту ~30 fps и плавность, работу fallback/`FrameSizing`; передачу MJPEG в `MicBridge Virtual Camera` (Zoom/Discord/OBS/браузер/Windows Camera) без мигания заглушки в паузах, появление камеры только при подключённом телефоне и исчезновение при отключении, остановку камеры при «Назад»/уходе с экрана/`onStop`/обрыве при живой аудиосессии.
- Проверить обновление APK из приложения (реальный GitHub API, скачивание, SHA-256, системный установщик, «неизвестные источники»).
- На следующем релизе проверить живое Windows-самообновление (загрузка → helper → замена exe/Setup → перезапуск), включая переход 2.0.0 → 2.1.0 и 1.3.0 → 2.1.0 с ручным запуском `MicBridge.Setup.exe`.
- Проверить на ПК без Steam и на Windows 10/других сборках Windows 11 (камера недоступна, аудио работает), а также автозапуск после выхода/входа в Windows и тумблер «Запуск с Windows» в панели вручную.

## Планы следующих версий

### Виртуальная камера: постоянное присутствие и фон

- Постоянная камера (`MFVirtualCameraLifetime_System`/`CurrentUser` и регистрация в установщике) — только как отдельный режим/опция при явном решении; по умолчанию в 2.1.0 камера существует только при подключённом телефоне.
- Фоновая передача камеры на Android (отдельный foreground service с типом `camera`) и работа при заблокированном экране; выбор разрешения/частоты кадров в UI.
- Качество и совместимость: H.264/аппаратное кодирование или снижение трафика MJPEG, несколько видео-клиентов при необходимости, проверка на Windows 10 (пока камера только Windows 11 build 22000+), обработка смены/отключения камеры и разрешений на реальных устройствах.

### Собственный драйвер MicBridge под аттестационной подписью Microsoft

- Заменить встроенный UnitraMic собственным драйвером `MicBridge Virtual Audio Device` с именами MicBridge и IOCTL-каналом подачи звука; интерфейс установщика и приоритет бэкендов сохранить.
- Нужна аттестационная подпись Microsoft: EV-сертификат, Partner Center (Hardware Developer), отправка CAB; до подписи — только тестовый режим (Secure Boot выключен, `testsigning on`) на тестовом ПК/ВМ.

### Удобство и качество

- Выбор целевого виртуального микрофона и устройства воспроизведения для «Звука ПК»; индикаторы уровня на Windows; Opus для слабых сетей; автоподключение; ручной выбор языка; устойчивость Android foreground service к экономии батареи; PIN/шифрование канала; системная служба/задача для автозапуска (сейчас HKCU Run текущего пользователя).

## Правила обновления документа

При реализации любого пункта плана он переносится в раздел «Текущее состояние»/«Реализовано», а из планов удаляется или заменяется следующим шагом. Даты и записи «сделано тогда-то» не ведутся.
