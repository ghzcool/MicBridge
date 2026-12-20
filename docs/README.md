# MicBridge — документация проекта

**MicBridge** — пара приложений для Android и Windows, работающая в локальной сети. Телефон становится беспроводным микрофоном для компьютера с собственным виртуальным микрофоном MicBridge (встроенный подписанный драйвер UnitraMic, без обязательного Steam), системный звук ПК можно опционально передавать на телефон, а с версии 2.0.0 изображение с фронтальной камеры телефона публикуется на ПК как **виртуальная веб-камера** `MicBridge Virtual Camera`. Оба приложения обновляются из GitHub Releases, а цифровое эхо «микрофон → звук ПК → телефон» устранено.

## Текущее состояние

Версия **2.0.0** (Windows-приложение, установщик, media source виртуальной камеры, Android-приложение).

| Компонент | Состояние | Где лежит |
|---|---|---|
| Windows-приложение 2.0.0 | реализовано, проверено: 431/431 unit-тестов, mock-видео harness 9/9, no-feedback 8/8 (3 сценария), E2E через UnitraMic 15/15, `pcAudio` 25/25, ошибки 6/6, панель 7/7, UI 15/15, локализация 112 ключа × 13 языков, `--check-updates` (реальный API), живой тракт камеры (заглушка → кадр → заглушка) | `windows/`, `dist/windows/MicBridge.exe` |
| MicBridge.Setup 2.0.0 (виртуальный микрофон + guard default playback + регистрация COM камеры) | реализовано, проверено: 152/152 unit-тестов; живые установка/удаление/переустановка с UAC (UnitraMic и `MicBridge.VCam.Source.dll`, ключ CLSID), guard default playback (`Unitra` → `Mi TV`), E2E 15/15 после переустановки | `installer/`, `dist/windows/MicBridge.Setup.exe`, `docs/virtual-microphone.md`, `docs/webcam.md` |
| Media source камеры `MicBridge.VCam.Source.dll` 2.0.0.0 | реализовано, проверено: .NET 10 NativeAOT, форматы RGB32/NV12, разделяемая память `Global\MicBridge.VCam.Frame`; unit- и COM smoke-тесты PASS (RGB32 и NV12) без регистрации; вживую зарегистрирован установщиком и работает внутри FrameServer | `vcam/`, `dist/vcam/MicBridge.VCam.Source.dll`, `docs/webcam.md` |
| Android-приложение 2.0.0 | реализовано, собрано: 117/117 unit-тестов, локализация 171 ключ × 14 файлов, экран «Камера» (CameraX, MJPEG ~15 fps, MBV1), апдейтер из GitHub; на реальном устройстве/эмуляторе камера, видео и обновление не проверялись | `android/`, `dist/android/MicBridge.apk` |
| Обновления из GitHub Releases | реализовано в обоих приложениях по `docs/updates.md`; Windows — 56 unit-тестов `UpdateTests` + реальная проверка API; Android — 19 unit-тестов; фактическое живое самообновление 1.3.0 → 2.0.0 не выполнялось | `docs/updates.md` |
| Виртуальная веб-камера в сборе | проверено вживую на Windows 11 22000 x64: COM-регистрация установщиком, `--vcam-status` → `Available`, перечисление `MicBridge Virtual Camera` в WinRT/Media Foundation, headless-захват RGB32 1280×720 (заглушка, тестовый кадр через mock-клиент, заглушка после `BYE`) | `docs/webcam.md`, `docs/testing.md` |
| Сквозной тест Android 2.0.0 ↔ Windows 2.0.0 | ещё нужен на реальном телефоне (камера, видео, передача кадров в виртуальную камеру, установка APK из приложения) | `docs/testing.md`, раздел 4 |
| Локализация | 13 языков: Windows — 112 ключей × 13; Android — 171 ключ × 14 файлов; установщик — en/ru | `docs/localization.md` |
| Сборки в `dist/` | `MicBridge.exe` — 66 339 578 байт, SHA-256 `3F91CAB3F37BD67E61EC674674537C7DAD6492E008A0EB2D6DB17CB26E21B395`; `MicBridge.Setup.exe` — 68 075 135 байт, SHA-256 `8162728CE36C2B1423303EC109DE03DA518DB8FCDE8456740E662D02F737947D`; `MicBridge.VCam.Source.dll` — 4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`; `MicBridge.apk` — 19 300 330 байт, SHA-256 `D8162DA2BAC43CF2CF73445AA563922CC09B4E9FE9E6759E2343352209794C72` | `dist/` |

**Статус:** версия 2.0.0 собрана и проверена автотестами и живыми стендами (Windows-приложение, установщик, media source камеры, живой тракт камеры на Windows 11 22000); Android требует проверки на реальном устройстве, а живое самообновление Windows 1.3.0 → 2.0.0 — на следующем релизе/стенде.

## Публикация

- Публичный репозиторий: https://github.com/ghzcool/MicBridge (ветка `main`, `README.md` на английском).
- Релиз `v2.0.0`: https://github.com/ghzcool/MicBridge/releases/tag/v2.0.0 (release notes на английском).
- Предыдущие релизы: `v1.3.0`, `v1.2.0`, `v1.1.0`, `v1.0.0` — https://github.com/ghzcool/MicBridge/releases.
- Ассеты v2.0.0 (контракт обновлений — `docs/updates.md`): `MicBridge.exe` (66 339 578 байт, SHA-256 `3f91cab3f37bd67e61ec674674537c7dad6492e008a0eb2d6db17cb26e21b395`), `MicBridge.Setup.exe` (68 075 135 байт, SHA-256 `8162728ce36c2b1423303ec109de03da518db8fcd8456740e662d02f737947d`), `MicBridge-2.0.0-windows-x64.zip`, `MicBridge-2.0.0-android.apk` (19 300 330 байт, SHA-256 `d8162da2bac43cf2cf73445aa563922cc09b4e9fe9e6759e2343352209794c72`), `SHA256SUMS.txt`.
- В git не входят `dist/`, `bin/`, `obj/`, Gradle-кэши и `android/local.properties`; исходники, документация, `installer/`, `vcam/`, `third_party/` и `artifacts/` (без `bin/`/`obj/` и staging-папок) опубликованы.

> Для работы нужны `MicBridge.exe` + `MicBridge.Setup.exe` на ПК (один раз установить виртуальный микрофон и зарегистрировать media source камеры) и `MicBridge.apk` на телефоне. Виртуальная камера работает на Windows 11 build 22000+ при включённом доступе к камере и только пока запущен `MicBridge.exe`. Android-эмулятор в продукт не входит, остановлен и никаких виртуальных дисплеев в системе не создаёт.

## Что входит в версию 2.0.0

- **Виртуальная веб-камера (`docs/webcam.md`):**
  - Android: отдельный экран «Камера» (кнопка «Камера» на экране «Подключено»), предпросмотр фронтальной камеры через CameraX, кнопка «Включить камеру»/«Выключить камеру», CameraX `ImageAnalysis` → `YUV_420_888` → NV21 → JPEG q70 ~15 fps, отдельное TCP-соединение MBV1 на `videoPort` (`audioPort + 1`, по умолчанию 47801). Камера останавливается при выключении, «Назад», уходе с экрана, `onStop` (фон) и отключении/обрыве; аудиосессия продолжает работать.
  - Windows: `VideoServer` (MBV1) принимает одно видео-подключение только при активной аудиосессии; JPEG декодируется **GDI+ (`System.Drawing`)** в BGRA32 1280×720 с letterbox и публикуется в разделяемую память `Global\MicBridge.VCam.Frame`; `VirtualCameraHost` создаёт Media Foundation Virtual Camera `MicBridge Virtual Camera` (lifetime Session, доступ CurrentUser) и удаляет её при выходе; в панели — строка «Виртуальная камера».
  - Media source `MicBridge.VCam.Source.dll` (.NET 10 NativeAOT, COM) читает кадры из разделяемой памяти, отдаёт RGB32/NV12 1280×720 и рисует заглушку `MicBridge Virtual Camera` / `Waiting for phone...` при отсутствии кадров или устаревшем heartbeat (> 1000 мс).
  - Установщик `MicBridge.Setup.exe` 2.0.0 копирует DLL в `%ProgramFiles%\MicBridge\VirtualCamera\`, регистрирует COM (`regsvr32 /s`, CLSID `{637020d5-4c0c-458f-a398-da7cfd406771}`, `InProcServer32`, `ThreadingModel=Both`), показывает статус камеры и удаляет её при удалении; ошибка камеры не фатальна для аудио.
  - Проверено вживую: перечисление и захват камеры через Media Foundation/WinRT `MediaCapture` (заглушка, тестовый кадр, заглушка после `BYE`), полный цикл удаления/установки с UAC и восстановление default playback.
- **Обновления из GitHub Releases** в обоих приложениях (`docs/updates.md`): проверка `releases/latest`, semver, SHA-256 по `digest` (fallback `SHA256SUMS.txt`), загрузка и установка. Переход 1.3.0 → 2.0.0 требует однократного ручного запуска `MicBridge.Setup.exe` 2.0.0 для регистрации камеры.
- **Всё из предыдущих версий**: собственный виртуальный микрофон MicBridge (UnitraMic), защита от цифрового эха и guard default playback (`Unitra` → физическое устройство), приоритет бэкендов Unitra → Steam → VB-Cable, «Звук на телефон» / «Звук ПК», фоновая работа Android, защита PTT от свайпа, 13 языков.

## Что НЕ входит в версию 2.0.0

- Собственный kernel-mode драйвер MicBridge с брендированием (нужна аттестационная подпись Microsoft; план — `docs/roadmap.md`).
- Постоянная виртуальная камера (lifetime System/CurrentUser без запущенного `MicBridge.exe`), фоновая передача камеры на Android и при заблокированном экране, звук в камере, H.264/аппаратное кодирование, несколько видео-клиентов, выбор разрешения/камеры в UI.
- Поддержка виртуальной камеры на Windows 10 и Windows 11 сборках ниже 22000 (аудио при этом работает).
- Аккаунты, облако, шифрование, интернет-соединение, автозапуск Windows, ручной выбор языка, выбор устройства воспроизведения для «Звука ПК».

## Документация

| Файл | О чём |
|---|---|
| `../AGENTS.md` | обязательные инструкции для агента: чтение документации в начале сессии и после компакции, немедленное обновление, правила работы |
| `architecture.md` | компоненты, потоки данных, виртуальный микрофон, обратный звук, защита от эха, виртуальная камера, обновления, ограничения |
| `protocol.md` | сетевой протокол v1, расширение `pcAudio`, видео-протокол MBV1, рукопожатие, кадры, QR-формат |
| `webcam.md` | виртуальная веб-камера v2.0.0: media source, разделяемая память, видео-протокол, Android-камера, установщик, ограничения |
| `virtual-microphone.md` | собственный виртуальный микрофон: встроенный драйвер UnitraMic, установщик, guard default playback, приоритет бэкендов, ограничения, план своего драйвера |
| `updates.md` | обновления из GitHub Releases: API, контракт ассетов, SHA-256, поведение Windows/Android |
| `windows.md` | Windows-приложение: трей, панель, бэкенды, фикс эха, видео/камера, апдейтер, локализация, сборка, тесты |
| `android.md` | Android-приложение: экраны (включая «Камера»), сервис, сеть, аудио, видео, апдейтер, локализация, сборка |
| `localization.md` | поддерживаемые языки, правила выбора и перевода |
| `testing.md` | команды сборки, матрица проверок, фактические результаты, известные ограничения |
| `roadmap.md` | текущее состояние и планы, включая собственный драйвер и развитие камеры |
| `user-guide.md` | инструкция пользователю: установка, обновление, подключение, камера, проверка, диагностика |

## Быстрый старт для пользователя

1. Windows: один раз запустить `MicBridge.Setup.exe` 2.0.0 и подтвердить UAC — установится виртуальный микрофон MicBridge и зарегистрируется media source виртуальной камеры. Затем запускать `MicBridge.exe`: в трее появится иконка, клик открывает меню с QR-кодом, адресом, статусом камеры и блоком «Обновления».
2. Android: установить `MicBridge.apk` (2.0.0).
3. На телефоне нажать «Сканировать QR-код» и навести камеру на QR в меню Windows либо ввести IP и порт вручную; нажать «Подключиться», разрешить микрофон и уведомления.
4. В приложениях Windows выбрать микрофон **`Microphone Array (Unitra Virtual Audio Cable)`** — в панели MicBridge он называется MicBridge Virtual Microphone.
5. На телефоне удерживать Push-to-talk, включить микрофон переключателем или на странице «Звук ПК» включить звук компьютера на телефоне.
6. Для камеры: на экране «Подключено» нажать **«Камера»**, разрешить доступ к камере, нажать «Включить камеру»; в Zoom/Discord/OBS/браузере выбрать **`MicBridge Virtual Camera`**. Камера видна, пока запущен `MicBridge.exe`; нужны Windows 11 build 22000+ и включённый доступ к камере в Windows.
7. Обновления — в панели Windows («Обновления» → «Проверить обновления») и на экране подключения Android («Проверить обновления»).
8. Для выхода из Windows-приложения нажать «Выход» в меню; удалить виртуальный микрофон и камеру можно в `MicBridge.Setup.exe` кнопкой «Удалить».

Подробнее — в `docs/user-guide.md`.

## Быстрый старт для разработчика

```powershell
# Windows: 431 unit-тест + публикация dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Media source камеры: .NET 10 NativeAOT + unit/COM smoke-тесты (RGB32/NV12) + dist\vcam\MicBridge.VCam.Source.dll
powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1

# Установщик (микрофон + COM камеры): 152 теста + dist\windows\MicBridge.Setup.exe (нужна собранная DLL камеры)
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1

# Android: 117 unit-тестов + сборка dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Проверка полноты локализации Android (171 ключ × 14 файлов)
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Точные команды, окружение (включая поиск .NET 8/.NET 10 SDK) и результаты проверок — в `docs/testing.md`.
