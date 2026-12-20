# Планы и текущее состояние

Документ фиксирует, что реализовано в проекте сейчас и что планируется. История изменений не ведётся.

## Текущее состояние

Версия **2.0.0** (Windows-приложение, установщик, media source виртуальной камеры, Android-приложение).

| Область | Состояние |
|---|---|
| Документация, протокол v1 (+ `pcAudio` и видео MBV1), контракт обновлений | зафиксированы (`docs/protocol.md`, `docs/updates.md`, `docs/webcam.md`) |
| Свой виртуальный микрофон MicBridge (UnitraMic v0.1.0, MIT, подпись Microsoft) | установлен и проверен: endpoints `Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)`, звук через него проходит; установщик 2.0.0 (152 теста) с guard default playback и регистрацией камеры проверен с UAC |
| Виртуальная веб-камера `MicBridge Virtual Camera` (Media Foundation Virtual Camera, user-mode) | реализовано и проверено на Windows 11 22000 x64: media source `MicBridge.VCam.Source.dll` (RGB32/NV12, shared memory), регистрация COM установщиком 2.0.0, `--vcam-status` → `Available`, перечисление и захват через WinRT `MediaCapture` (заглушка → тестовый кадр через mock-клиент → заглушка), цикл удаления/переустановки с UAC; реальный телефон не проверялся (`docs/webcam.md`) |
| Windows-приложение 2.0.0 | 431 unit-тест; mock-видео harness 9/9; E2E через UnitraMic 15/15 (в т.ч. после переустановки); `pcAudio` 25/25, ошибки 6/6, панель 7/7, UI 15/15, локализация 13/13 (112 ключей × 13); `--check-updates` — реальный API; живой тракт камеры проверен |
| Android-приложение 2.0.0 | 117 unit-тестов, локализация 171 ключ × 14 файлов; экран «Камера» (CameraX, MJPEG q70 ~15 fps, MBV1), `features:["pcAudio","video"]`, `videoPort`; апдейтер из GitHub (APK, SHA-256, FileProvider, unknown sources); на реальном устройстве/эмуляторе не проверялось |
| Обновления из GitHub Releases | реализованы в обоих приложениях; Windows — 56 unit-тестов + реальный API-чек, живая замена exe/Setup и переход 1.3.0 → 2.0.0 не выполнялись; Android — 19 unit-тестов, установка на устройстве не проверялась |
| Защита от цифрового эха | реализована: установщик возвращает физический default playback, `DefaultPlaybackGuard` в приложении, `PcAudioDeviceSelector` исключает виртуальные микрофонные рендеры; проверено 3 сценариями no-feedback 8/8 (v1.3.0; код в 2.0.0 не менялся) |
| Сборки в `dist/` | `MicBridge.exe` — 66 339 578 байт, SHA-256 `3F91CAB3F37BD67E61EC674674537C7DAD6492E008A0EB2D6DB17CB26E21B395`; `MicBridge.Setup.exe` — 68 075 135 байт, SHA-256 `8162728CE36C2B1423303EC109DE03DA518DB8FCDE8456740E662D02F737947D`; `MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`; `MicBridge.apk` — 19 300 330 байт, SHA-256 `D8162DA2BAC43CF2CF73445AA563922CC09B4E9FE9E6759E2343352209794C72` |
| Публикация | репозиторий https://github.com/ghzcool/MicBridge; релиз `v2.0.0` https://github.com/ghzcool/MicBridge/releases/tag/v2.0.0 (ассеты: `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-2.0.0-windows-x64.zip`, `MicBridge-2.0.0-android.apk`, `SHA256SUMS.txt`); предыдущие — `v1.3.0`, `v1.2.0`, `v1.1.0`, `v1.0.0` |

## Реализовано в версии 2.0.0

- **Виртуальная веб-камера** (`docs/webcam.md`): Android-экран «Камера» (CameraX front camera, `YUV_420_888` → NV21 → JPEG q70 ~15 fps, MBV1 на `audioPort + 1`); Windows `VideoServer` (MBV1, одно видео-подключение при активной аудиосессии), `JpegFrameDecoder` (GDI+/`System.Drawing`, BGRA32 1280×720, letterbox), `SharedFramePublisher` (`Global\MicBridge.VCam.Frame`), `VirtualCameraHost` (`MFCreateVirtualCamera`, `Session`/`CurrentUser`, `MicBridge Virtual Camera`); media source `MicBridge.VCam.Source.dll` (.NET 10 NativeAOT, RGB32/NV12, заглушка); установщик регистрирует/удаляет COM-компонент и показывает его статус; строка «Виртуальная камера» в панели.
- **Согласование `video`** в аудио-`HELLO`/`HELLO_ACK` (`features:["pcAudio","video"]`, `videoPort`), обратная совместимость со старыми клиентами/серверами.
- **Локализация**: Windows — 112 ключей × 13 языков (добавлены строка камеры и 9 ключей `video.*`); Android — 171 ключ × 14 файлов (25 ключей камеры/видео); установщик — en/ru (строки камеры).
- **Совместимость обновления 1.3.0 → 2.0.0**: автообновление заменяет exe и `MicBridge.Setup.exe`; для регистрации камеры требуется один раз запустить `MicBridge.Setup.exe` 2.0.0 (UAC).

## Реализовано ранее (сохраняется в 2.0.0)

- **Виртуальный микрофон MicBridge** (UnitraMic v0.1.0, MIT, подпись Microsoft), приоритет Unitra → Steam → VB-Cable, установщик с UAC, статусом и удалением; защита default playback от назначения виртуального микрофонного рендера.
- **«Звук ПК» (`pcAudio`)**: WASAPI loopback физического устройства по умолчанию → PCM16 моно 48 кГц → `PC_AUDIO`; независимый режим, синхронизация `SPEAKER_STATUS`, исключение цифрового эха «микрофон → звук ПК → телефон».
- **Android**: три страницы (Push-to-talk, Микрофон, Звук ПК), защита PTT от свайпа, foreground service (тип `microphone`), локализация, апдейтер из GitHub Releases.
- **Обновления из GitHub Releases** в обоих приложениях, контракт ассетов `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk`, `SHA256SUMS.txt`.

## Ближайшая проверка на реальном телефоне

- Установить Android 2.0.0; проверить подключение к Windows 2.0.0 (`HELLO_ACK` с `features:["pcAudio","video"]` и `videoPort`), голос в `Microphone Array (Unitra Virtual Audio Cable)`, «Звук ПК» без эха, PTT, фон/уведомление, локализацию.
- Проверить экран «Камера»: разрешение `CAMERA`, предпросмотр фронтальной камеры, включение/выключение, передачу MJPEG в `MicBridge Virtual Camera` (Zoom/Discord/OBS/браузер/Windows Camera), остановку камеры при «Назад»/уходе с экрана/`onStop`/обрыве при живой аудиосессии.
- Проверить обновление APK из приложения (реальный GitHub API, скачивание, SHA-256, системный установщик, «неизвестные источники»).
- На следующем релизе проверить живое Windows-самообновление (загрузка → helper → замена exe/Setup → перезапуск), включая переход 1.3.0 → 2.0.0 с ручным запуском `MicBridge.Setup.exe` 2.0.0.
- Проверить на ПК без Steam и на Windows 10/других сборках Windows 11 (камера недоступна, аудио работает).

## Планы следующих версий

### Виртуальная камера: постоянное присутствие и фон

- Постоянная камера (`MFVirtualCameraLifetime_System`/`CurrentUser` и регистрация в установщике), чтобы `MicBridge Virtual Camera` присутствовала в системе без запущенного `MicBridge.exe`; потребует проверки прав/доступа и поведения FrameServer.
- Фоновая передача камеры на Android (отдельный foreground service с типом `camera`) и работа при заблокированном экране; выбор камеры/разрешения и частоты кадров в UI.
- Качество и совместимость: H.264/аппаратное кодирование или снижение трафика MJPEG, несколько видео-клиентов при необходимости, проверка на Windows 10 (пока камера только Windows 11 build 22000+), обработка смены/отключения камеры и разрешений на реальных устройствах.

### Собственный драйвер MicBridge под аттестационной подписью Microsoft

- Заменить встроенный UnitraMic собственным драйвером `MicBridge Virtual Audio Device` с именами MicBridge и IOCTL-каналом подачи звука; интерфейс установщика и приоритет бэкендов сохранить.
- Нужна аттестационная подпись Microsoft: EV-сертификат, Partner Center (Hardware Developer), отправка CAB; до подписи — только тестовый режим (Secure Boot выключен, `testsigning on`) на тестовом ПК/ВМ.

### Удобство и качество

- Автозапуск Windows; выбор целевого виртуального микрофона и устройства воспроизведения для «Звука ПК»; индикаторы уровня на Windows; Opus для слабых сетей; автоподключение; ручной выбор языка; устойчивость Android foreground service к экономии батареи; PIN/шифрование канала.

## Правила обновления документа

При реализации любого пункта плана он переносится в раздел «Текущее состояние»/«Реализовано», а из планов удаляется или заменяется следующим шагом. Даты и записи «сделано тогда-то» не ведутся.
