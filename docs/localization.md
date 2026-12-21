# Локализация MicBridge

## 1. Поддерживаемые языки

Язык интерфейса выбирается автоматически по языку системы (UI-локаль пользователя). Если язык системы не входит в список поддерживаемых, используется **английский**. Встроенного ручного переключателя языка нет; для диагностики Windows-приложение допускает переменную окружения `MICBRIDGE_LANG=<код>` (см. `docs/windows.md`).

Объём строк в v2.1.0: **Windows-приложение — 113 ключей × 13 языков** (строка панели «Звук на телефон», статусы/ошибки захвата, подсказки об установке виртуального микрофона, блок «Обновления», строка «Виртуальная камера» и 9 ключей `video.*`, подпись тумблера `autostart.title` «Запуск с Windows»); **Android-приложение — 174 ключа × 14 файлов** (`values` — английская база, 12 переводов и `values-b+zh+Hant` с английским fallback; включая страницу «Звук ПК», уведомления foreground service, ошибки `pcAudio`/протокола, карточку обновлений, 28 ключей экрана «Камера» и ошибок видео — включая `camera_switch_to_back`, `camera_switch_to_front`, `camera_rotate_degrees` и обобщённую `error_video_camera_unavailable`); **установщик `MicBridge.Setup.exe` (2.1.0)** — собственные встроенные словари `en`/`ru` (любой другой язык системы → `en`), переопределение `MICBRIDGE_LANG=en|ru`, включая шаги guard default playback, строки виртуальной камеры (`status.camera`, `camera.status.*`, `step.camera*`, `msg.camera.warning`) и очистки автозапуска. Имена устройств Windows (`Unitra Virtual Audio Cable`, `MicBridge Virtual Microphone`, `MicBridge Virtual Camera`), `GitHub`, `APK`, `vX.Y.Z` не переводятся.

| Код | Язык | Android-ресурсы | Windows |
|---|---|---|---|
| `en` | English (по умолчанию и fallback) | `res/values/strings.xml` | встроенный словарь `en` |
| `ru` | Русский | `res/values-ru/strings.xml` | `ru` |
| `es` | Español | `res/values-es/strings.xml` | `es` |
| `pt` | Português (Brasil) | `res/values-pt/strings.xml` | `pt` |
| `de` | Deutsch | `res/values-de/strings.xml` | `de` |
| `fr` | Français | `res/values-fr/strings.xml` | `fr` |
| `it` | Italiano | `res/values-it/strings.xml` | `it` |
| `tr` | Türkçe | `res/values-tr/strings.xml` | `tr` |
| `zh` | 简体中文 (упрощённый китайский) | `res/values-zh/strings.xml` | `zh` |
| `ja` | 日本語 | `res/values-ja/strings.xml` | `ja` |
| `ko` | 한국어 | `res/values-ko/strings.xml` | `ko` |
| `hi` | हिन्दी | `res/values-hi/strings.xml` | `hi` |
| `id` | Bahasa Indonesia | `res/values-id/strings.xml` | `id` |

## 2. Правила выбора языка

- **Android**: стандартный механизм ресурсов Android. Базовый `values/strings.xml` содержит английские строки; при отсутствии перевода для языка системы Android берёт базовый английский. Для каждого поддерживаемого языка есть отдельный `values-<код>/strings.xml` с полным набором ключей. Язык системы `pt-BR`/`pt-PT` → `values-pt`; `zh-CN`/`zh-Hans`/`zh-SG` → `values-zh`; `zh-TW`/`zh-Hant` при отсутствии перевода также уходит в английский fallback (упрощённый китайский не подставляется намеренно).
- **Windows**: код языка берётся из `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` (например, `de-AT` → `de`, `pt-BR` → `pt`, `zh-CN` → `zh`). Если код есть в словаре — используется он, иначе `en`. Переменная `MICBRIDGE_LANG` (непустой код из списка) переопределяет выбор для тестов/диагностики.
- **Сообщения протокола**: сервер (Windows) формирует `ERROR.message`, `HELLO_ACK.message` и `SPEAKER_STATUS.message` на своём языке, а также сообщения видео-`ACK`/`ERROR` (`video.error.notConnected`, `video.error.unsupported`, `video.error.protocol`); Android для известных кодов ошибок (`busy`, `unsupported_audio`, `virtual_mic_unavailable`, `bad_hello`, `protocol_error`, `timeout`, `internal_error`, `unsupported_feature`, `pc_audio_unavailable`, а также ошибок видео `busy`, `not_connected`, `unsupported_video`, `protocol_error`) показывает собственный локализованный текст по коду, а `message` сервера использует только для неизвестных кодов. Это гарантирует, что язык телефона не зависит от языка ПК.
- **Строки уведомления Android** (название канала, статус подключения, действие «Отключиться») локализуются системой по тем же ресурсам; уведомление обновляется при смене статуса.
- Язык не влияет на протокол, формат QR, имена устройств, имя виртуального микрофона и технические идентификаторы.

## 3. Требования к переводам

- Переводится весь пользовательский текст: заголовки, подписи, кнопки, подсказки, ошибки, описания для специальных возможностей (contentDescription), уведомления/статусы, тексты диалогов разрешений (системные диалоги локализует сама ОС).
- Не переводятся: `MicBridge`, `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge Virtual Microphone`, `MicBridge Virtual Camera`, `Steam Streaming Microphone`, `VB-Audio Virtual Cable`, `Steam`, `VB-CABLE`, `CABLE Input`, `CABLE Output`, `PC` в составе имён устройств, `QR` в составе технических путей, IP-адреса, порты, образцы команд, JSON-ключи и коды ошибок.
- «Push-to-talk» может оставаться как общеупотребительный термин или переводиться кратко; вкладки «Push-to-talk», «Микрофон», «Звук ПК», строка «Камера» и экран «Камера» (включая кнопки переключения камеры `camera_switch_to_back`/`camera_switch_to_front`, подпись угла `camera_rotate_degrees` с `%1$d°` и строку «Запуск с Windows» в панели Windows), заголовки и подписи кнопок должны быть понятны и не обрезаться на узком экране (Android — три компактные вкладки в одну строку; строка «Камера» под вкладками; компактный ряд кнопок на экране «Камера»; Windows — панель 400 логических px).
- Единая терминология внутри языка: «сервер», «микрофон», «подключиться/отключиться», «виртуальный микрофон». Форматные плейсхолдеры (`{0}`, `%1$s`, `%1$d` и т. п.) должны совпадать с исходной строкой по смыслу и количеству.
- Строки должны быть валидными для Android (`strings.xml`: экранирование апострофов `\'`, кавычек, `%` как `%%` при использовании `String.format`, `&amp;` и т. п.) и компилироваться без ошибок.
- Для языков с длинными словами (de, fr, es, pt, id) избегать переполнения кнопок; при необходимости использовать более короткие формулировки.
- В Windows-панели переносы строк в сообщениях об ошибках должны учитываться; в Android — `stringResource` с аргументами.

## 4. Добавление нового языка

1. Добавить код и название в таблицу выше.
2. Android: создать `res/values-<код>/strings.xml` с полным набором ключей (тот же набор, что в `res/values/strings.xml`).
3. Windows: добавить словарь переводов в `Core/Localization` (или где реализовано по `docs/windows.md`) с полным набором ключей.
4. Обновить тесты: количество языков/ключей, fallback, выбор по системной локали, форматирование.
5. Собрать обе платформы, проверить отсутствие пропущенных ключей и обновить `docs/testing.md`.
