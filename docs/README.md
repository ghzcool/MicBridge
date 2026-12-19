# MicBridge — документация проекта

**MicBridge** — пара приложений для Android и Windows, работающая в локальной сети. Телефон становится беспроводным микрофоном для компьютера, а системный звук ПК можно опционально передавать на телефон. С версии 1.2.0 Windows-приложение использует **собственный виртуальный микрофон MicBridge**, устанавливаемый один раз отдельным установщиком, — Steam Streaming Microphone больше не обязателен (остаётся резервом).

## Текущее состояние

Версия **1.2.0** (Windows-приложение и установщик — 1.2.0; Android-приложение — 1.1.0, без изменений и без необходимости обновлять телефон).

| Компонент | Состояние | Где лежит |
|---|---|---|
| Windows-приложение 1.2.0 (трей, сервер, свой виртуальный микрофон, «Звук на телефон») | реализовано, собрано, проверено: 271 unit-тест, реальный E2E через UnitraMic 15/15, E2E `pcAudio` 25/25, ошибки 6/6, панель 7/7, UI 15/15, локализация 13/13 | `windows/`, `dist/windows/MicBridge.exe` |
| MicBridge Virtual Microphone (встроенный подписанный драйвер UnitraMic v0.1.0, MIT) | установщик 1.2.0: 80 unit-тестов, **реальная установка/удаление/повторная установка проверены** на Windows 11 с UAC; драйвер в системе установлен, звук через него проходит | `installer/`, `third_party/unitra-mic-driver/v0.1.0/`, `dist/windows/MicBridge.Setup.exe`, `docs/virtual-microphone.md` |
| Android-приложение 1.1.0 (QR/IP, PTT, микрофон-переключатель, «Звук ПК», foreground service) | реализовано, собрано: 71 unit-тест, локализация 127 ключей × 14 файлов; на реальном устройстве после v1.1 не проверялось (эмулятор не запускался) | `android/`, `dist/android/MicBridge.apk` |
| Сквозной тест Android ↔ Windows | Android 1.0.0 подключался к Windows 1.1.0; полный сквозной тест Android 1.1.0 с Windows 1.2.0 (включая работу без Steam-драйвера) ещё нужен на реальном телефоне | `docs/testing.md`, раздел 4 |
| Локализация | 13 языков: Windows — 87 ключей × 13; Android — 127 ключей × 14 файлов; установщик — en/ru | `docs/localization.md` |
| Сборки в `dist/` | `MicBridge.exe` — 66 283 092 байта, SHA-256 `9DB49304280BE8BB42634A795B04A099F4C1A9346B7B7A985B25C311F68C22E8`; `MicBridge.Setup.exe` — 66 214 588 байт, SHA-256 `E6A30708F7C582B98FACA0D8753064677D109B01FD2C30FDEAA7FA127C139EEE`; `MicBridge.apk` — 19 132 984 байта | `dist/` |
| Документация | актуальна; ключевые документы — `docs/windows.md`, `docs/virtual-microphone.md`, `docs/android.md`, `docs/testing.md` | `docs/` |

**Статус:** Windows-версия 1.2.0 с собственным виртуальным микрофоном собрана, установщик и драйвер проверены на живой системе; Android-приложение 1.1.0 готово. Осталась проверка связки на реальном телефоне.

## Публикация

- Публичный репозиторий: https://github.com/ghzcool/MicBridge (ветка `main`, `README.md` на английском).
- Релиз `v1.2.0`: https://github.com/ghzcool/MicBridge/releases/tag/v1.2.0 (release notes на английском).
- Предыдущие релизы: `v1.1.0` — https://github.com/ghzcool/MicBridge/releases/tag/v1.1.0, `v1.0.0` — https://github.com/ghzcool/MicBridge/releases/tag/v1.0.0.
- Ассеты v1.2.0: `MicBridge-1.2.0-windows-x64.zip` (121 337 479 байт, SHA-256 `40e15a9931c03fa432faad49c17e38e706616892efc86f1012557ae977cbbd3c`; содержит `MicBridge.exe`, `MicBridge.Setup.exe`, `README.txt`, `THIRD_PARTY_NOTICES.txt`, `LICENSE-UnitraMic.txt`), `MicBridge-1.1.0-android.apk` (19 132 984 байта, SHA-256 `70932cf2530c24e2ab28bd0074c7e582d78c84a6a1ed9f77fe085d6749cef342` — тот же APK 1.1.0), `SHA256SUMS.txt`.
- В git не входят `dist/`, `bin/`, `obj/`, Gradle-кэши и `android/local.properties`; исходники, документация, `third_party/`, `installer/` и `artifacts/` (без `bin/`/`obj/`) опубликованы.

> Для работы MicBridge нужны только `MicBridge.exe` + `MicBridge.Setup.exe` на ПК (один раз установить виртуальный микрофон) и `MicBridge.apk` на телефоне. Android-эмулятор в продукт не входит, остановлен и никаких виртуальных дисплеев в системе не создаёт. Виртуальный дисплей в планы не входит; в v2 запланирована только виртуальная веб-камера (`docs/roadmap.md`).

## Что входит в версию 1.2.0

- **Свой виртуальный микрофон MicBridge**: `MicBridge.Setup.exe` с одним UAC устанавливает встроенный подписанный MIT-драйвер UnitraMic v0.1.0 (проверка SHA-256, Microsoft WHCP-подпись), создаёт постоянное устройство `Speakers (Unitra Virtual Audio Cable)` → `Microphone Array (Unitra Virtual Audio Cable)`. В MicBridge оно отображается как **MicBridge Virtual Microphone**. Устройство всегда присутствует в системе; без подключённого телефона передаёт тишину. Установщик умеет показывать статус (`--status`), удалять драйвер (`--uninstall`), ставит заново после удаления.
- **Windows-приложение 1.2.0**: приоритет бэкендов `MicBridge Virtual Microphone (UnitraMic) → Steam Streaming Microphone → VB-Audio Virtual Cable`; при установленном драйвере Steam не используется. Панель показывает `MicBridge Virtual Microphone` и фактическое устройство `Microphone Array (Unitra Virtual Audio Cable)`. Ошибка при отсутствии всех пар подсказывает запустить `MicBridge.Setup.exe`.
- **Всё из 1.1.0**: `pcAudio` («Звук на телефон» / «Звук ПК»), фоновая работа Android через foreground service, защита Push-to-talk от свайпа, локализация на 13 языков.

## Что НЕ входит в версию 1.2.0

- Собственный kernel-mode драйвер MicBridge с брендированием (для публикации нужна аттестационная подпись Microsoft; план — в `docs/roadmap.md` и `docs/virtual-microphone.md`).
- Виртуальная веб-камера и передача изображения с фронтальной камеры телефона (план v2).
- Аккаунты, облако, шифрование, интернет-соединение, автозапуск Windows, ручной выбор языка, выбор устройства воспроизведения для «Звука ПК».

## Документация

| Файл | О чём |
|---|---|
| `../AGENTS.md` | обязательные инструкции для агента: чтение документации в начале сессии и после компакции, немедленное обновление, правила работы |
| `architecture.md` | компоненты, потоки данных, виртуальный микрофон, обратный звук, фоновая работа, ограничения |
| `protocol.md` | сетевой протокол v1 и расширение `pcAudio`, рукопожатие, кадры, QR-формат |
| `virtual-microphone.md` | собственный виртуальный микрофон: встроенный драйвер UnitraMic, установщик, приоритет бэкендов, проверка, ограничения, план своего драйвера |
| `windows.md` | Windows-приложение: трей, панель, бэкенды, аудио, локализация, сборка, тесты |
| `android.md` | Android-приложение: экраны, сервис, разрешения, сеть, аудио, локализация, сборка |
| `localization.md` | поддерживаемые языки, правила выбора и перевода |
| `testing.md` | команды сборки, матрица проверок, фактические результаты, известные ограничения |
| `roadmap.md` | текущее состояние и планы, включая собственную подпись драйвера и виртуальную веб-камеру |
| `user-guide.md` | инструкция пользователю: установка виртуального микрофона, подключение, проверка, диагностика |

## Быстрый старт для пользователя

1. Windows: один раз запустить `dist/windows/MicBridge.Setup.exe` и подтвердить UAC — установится виртуальный микрофон MicBridge. Затем запускать `dist/windows/MicBridge.exe`: в трее появится иконка, клик открывает меню с QR-кодом и адресом. При первом запуске разрешить доступ в частных сетях.
2. Android: установить `dist/android/MicBridge.apk`, приложение называется **MicBridge**.
3. На телефоне нажать «Сканировать QR-код» и навести камеру на QR в меню Windows либо ввести IP и порт вручную; нажать «Подключиться», разрешить микрофон (и уведомления).
4. В приложениях Windows (Discord, Zoom, OBS, игра и т. п.) выбрать микрофон **Microphone Array (Unitra Virtual Audio Cable)** — он же отображается в MicBridge как MicBridge Virtual Microphone.
5. На телефоне удерживать кнопку Push-to-talk, включить микрофон переключателем или на странице «Звук ПК» включить звук компьютера на телефоне.
6. Для выхода из Windows-приложения нажать «Выход» в меню; удалить виртуальный микрофон можно в `MicBridge.Setup.exe` кнопкой «Удалить».

Подробнее — в `docs/user-guide.md`.

## Быстрый старт для разработчика

```powershell
# Windows: 271 unit-тест + публикация dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Установщик виртуального микрофона: 80 тестов + dist\windows\MicBridge.Setup.exe
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1

# Android: unit-тесты + сборка dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Проверка полноты локализации Android
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

Точные команды, окружение и результаты проверок — в `docs/testing.md`.
