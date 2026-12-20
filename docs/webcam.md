# Веб-камера MicBridge (v2.0.0)

## 1. Обзор

MicBridge 2.0.0 передаёт изображение с фронтальной камеры Android-телефона на Windows-ПК и публикует его как **виртуальную веб-камеру** `MicBridge Virtual Camera` для Zoom, Discord, браузеров, OBS, Windows Camera и других приложений.

- **Windows-камера — user-mode Media Foundation Virtual Camera** (API `MFCreateVirtualCamera`, Windows 11 build 22000+). Kernel-драйвер и аттестационная подпись не требуются.
- **Регистрация:** `MicBridge.Setup.exe` 2.0.0 (UAC) копирует `MicBridge.VCam.Source.dll` в `%ProgramFiles%\MicBridge\VirtualCamera\` и регистрирует COM-сервер в HKLM (`regsvr32 /s`, fallback — прямая запись ключа). Без регистрации COM виртуальная камера недоступна, но приложение продолжает работать (голосовой микрофон и звук ПК не зависят от камеры).
- **Создание камеры:** `MicBridge.exe` при старте создаёт камеру с lifetime `Session` и доступом `CurrentUser` (без UAC) и удаляет её при выходе. Пока телефон не передаёт видео или приложение не запущено, media source показывает заглушку `MicBridge Virtual Camera` / `Waiting for phone...`. Если `MicBridge.exe` не запущен, камера в списке устройств отсутствует.
- **Требование доступа к камере Windows:** в системе должен быть разрешён доступ к камере (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam = Allow`; Настройки → Конфиденциальность → Камера → «Доступ к камере» включён). При `Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` (`E_ACCESSDENIED`), приложение показывает статус «Недоступна», аудио работает.
- **Android-приложение 2.0.0:** отдельный экран «Камера» (открывается с экрана «Подключено»), предпросмотр фронтальной камеры через CameraX, кнопка «Включить камеру»/«Выключить камеру», передача MJPEG-кадров 1280×720 с частотой ~15 кадров/с по отдельному TCP-порту `audioPort + 1` (по умолчанию 47801) протоколом MBV1. При уходе с экрана/сворачивании приложения/отключении камера останавливается; аудиосессия при этом не прерывается.

## 2. Компоненты Windows

### 2.1. Media source `MicBridge.VCam.Source.dll`

- Исходники: `vcam/MicBridge.VCam.Source/` (.NET 10, NativeAOT, `win-x64`; основа — MIT-проект `smourier/VCamNetSample`, DirectNAot, AotNetComHost и Microsoft Windows-Camera VirtualCamera sample; тексты лицензий и уведомления — `vcam/LICENSE`, `vcam/THIRD_PARTY_NOTICES.md`, описание — `vcam/README.md`).
- CLSID media source: `{637020d5-4c0c-458f-a398-da7cfd406771}`; `sourceId` при создании камеры — строка `{637020d5-4c0c-458f-a398-da7cfd406771}`; friendly name: `MicBridge Virtual Camera` (Windows может добавить суффикс `(Windows Virtual Camera)`). CLSID прописан в `Shared.cs`, `[Guid]` класса `Activator` и `AssemblyInfo.cs`; версия сборки DLL — 2.0.0.0.
- Поток: один видео-поток, форматы **NV12** и **RGB32** (оба зарегистрированы в дескрипторе потока, по умолчанию RGB32), разрешение **1280×720**, номинально 30 fps (`MF_DEVICESTREAM_FRAMESERVER_SHARED=1`, поддержка нескольких потребителей через FrameServer). Если приложение-потребитель запросило RGB32 — отдаётся RGB32, иначе NV12; конвертация CPU (`CColorConvertDMO`) из BGRA32, D3D-менеджер игнорируется.
- Media source работает в процессе FrameServer/FrameServerMonitor, поэтому кадры получает через разделяемую память (см. 2.2), а не напрямую от MicBridge.exe.
- При отсутствии свежего кадра (heartbeat старше 1000 мс), до первого кадра или при недоступной секции рисуется заглушка: тёмный фон RGB(40,42,46), красная рамка 8 px, две центрированные надписи `MicBridge Virtual Camera` / `Waiting for phone...` (статичная BGRA-картинка 1280×720, генерируется в памяти встроенным растровым шрифтом 5×7, масштаб 8).
- Сборка AOT: `scripts/build-vcam.ps1` ищет .NET 10 SDK в порядке `DOTNET10_DOTNET` → `%USERPROFILE%\dotnet10\dotnet.exe` → `%USERPROFILE%\AppData\Local\Temp\opencode\vcam-research\dotnet10\dotnet.exe` (при наличии temp-копии и отсутствии `%USERPROFILE%\dotnet10` скрипт копирует SDK туда). Публикация: `dotnet publish vcam/MicBridge.VCam.Source/MicBridge.VCam.Source.csproj -c Release -r win-x64 -p:Platform=x64` (self-contained NativeAOT DLL, `StackTraceSupport=false`, `DebugType=none`). Результат: `dist/vcam/MicBridge.VCam.Source.dll` (4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`), логи и отчёт — `artifacts/vcam/` (`publish.log`, `build-summary.txt`, `sha256.txt`, `dll-check.txt`, `test-rgb32.log`, `test-nv12.log`). Копию в `installer/MicBridge.Setup/Resources/` добавляет сборка установщика.
- Проверка DLL: зависит только от системных библиотек (`ADVAPI32`, `bcrypt`, `KERNEL32`, `ole32`, `OLEAUT32`, `USER32`, UCRT), .NET-рантайм на ПК не требуется; абсолютных путей к профилю/temp/исходникам в DLL нет (`artifacts/vcam/dll-check.txt`).
- Экспорт COM: `DllGetClassObject`, `DllCanUnloadNow` (`S_FALSE`), `DllRegisterServer`, `DllUnregisterServer`. `DllRegisterServer` пишет `HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` с путём к загруженному DLL и `ThreadingModel=Both`; `regsvr32 /s <dll>` и `/s /i <dll>` работают одинаково (`DllInstall`), `/s /u` удаляет ключи; `/i:user` (HKCU) — только для отладки, FrameServer требует HKLM.
- Тесты media source без регистрации COM: `vcam/MicBridge.VCam.AotTest/` — unit-проверка разделяемой памяти (заголовок, DACL, отсутствие кадра, смена кадра, torn read, устаревший heartbeat, `ActiveSlot=-1`) и smoke-тест загрузки AOT DLL через `DllGetClassObject` без `regsvr32` (экспорты, неверный CLSID, оба формата, заглушка → кадр → смена → таймаут). Запуск: `powershell -ExecutionPolicy Bypass -File scripts/build-vcam.ps1` (или вручную `vcam/MicBridge.VCam.AotTest/bin/x64/Release/net10.0-windows10.0.22621.0/MicBridge.VCam.AotTest.exe dist/vcam/MicBridge.VCam.Source.dll rgb32|nv12` с `DOTNET_ROOT=%USERPROFILE%\dotnet10`). Фактический результат: `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32 и NV12 (`artifacts/vcam/test-rgb32.log`, `artifacts/vcam/test-nv12.log`). Реальная регистрация DLL и работа внутри FrameServer подтверждены live-проверкой через установщик (раздел 6).

### 2.2. Разделяемая память кадров

- Имя секции по умолчанию: **`Global\MicBridge.VCam.Frame`**; переопределение для тестов/отладки — переменная окружения `MICBRIDGE_VCAM_SECTION` (например, `Local\MicBridge.VCam.Frame`). Создаёт секцию media source (в FrameServer, с правами сервиса) при первом обращении через `CreateFileMappingW` с `SECURITY_ATTRIBUTES`; DACL: `D:P(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GRGW;;;IU)` — полный доступ `SYSTEM`, `LOCAL SERVICE`, `BUILTIN\Administrators`, чтение/запись `INTERACTIVE`. MicBridge.exe (интерактивный пользователь) открывает существующую секцию (ожидание до 5 с, если media source ещё не создал её; заголовок инициализируется с Magic последним).
- Заголовок — 4096 байт (little-endian):

| Смещение | Размер | Поле |
|---:|---:|---|
| 0 | 4 | Magic `MVC1` (`0x3143564D`) |
| 4 | 4 | Version = 1 |
| 8 | 4 | HeaderSize = 4096 |
| 12 | 4 | SlotCount = 3 |
| 16 | 4 | Width = 1280 |
| 20 | 4 | Height = 720 |
| 24 | 4 | Format = 1 (BGRA32) |
| 28 | 4 | Stride = Width × 4 = 5120 |
| 32 | 4 | FrameBytes = Stride × Height = 3 686 400 |
| 36 | 4 | Fps = 30 |
| 40 | 8 | Sequence (seqlock: чётное — стабильно, нечётное — идёт запись) |
| 48 | 8 | HeartbeatMs (`GetTickCount64` писателя при публикации) |
| 56 | 4 | ActiveSlot (0..2, −1 до первого кадра) |
| 60 | 4 | DataLength (3 686 400) |
| 64 | 8 | FrameTimestampMs (время захвата кадра, `GetTickCount64`) |
| 72 | 4 | Generation |
| 76 | 4 | Reserved |

- Payload: 3 слота по 4 096-выровненному размеру слота (3 686 400 → 3 690 496 байт), начиная с offset 4096. Writer пишет в неактивный слот, обновляет Sequence (нечётный → чётный), ActiveSlot, HeartbeatMs, Generation (увеличивается на 1 при каждой публикации; при инициализации — 1). Reader читает активный слот с проверкой seqlock (до 3 попыток, при torn read — повтор и счётчик); при отсутствии кадра, `ActiveSlot=-1` или HeartbeatMs старше 1000 мс — заглушка.
- Writer (MicBridge.exe) публикует BGRA32 1280×720 (top-down, alpha=255) после декодирования JPEG; частота — по мере поступления кадров (не чаще 30 fps); при отсутствии новых кадров heartbeat не обновляется (через 1 с камера показывает заглушку).

### 2.3. Создание камеры в MicBridge.exe

- При старте приложения (после инициализации трея, в фоновом потоке) — `MFCreateVirtualCamera(MFVirtualCameraType_SoftwareCameraSource=0, MFVirtualCameraLifetime_Session=0, MFVirtualCameraAccess_CurrentUser=0, L"MicBridge Virtual Camera", L"{637020d5-4c0c-458f-a398-da7cfd406771}", nullptr, 0, &vcam)`, затем `IMFVirtualCamera::Start(nullptr)`. Интерфейс хранится до выхода; при выходе — `Stop()`/`Remove()` и освобождение.
- Ошибки (COM не зарегистрирован, Windows Camera Privacy запрещает доступ, API отсутствует) не роняют приложение: статус в панели «Недоступна (запустите MicBridge.Setup.exe)» или «Не поддерживается Windows»; голосовой микрофон и «Звук ПК» работают. При `NeedsSetup` подсказка — запустить `MicBridge.Setup.exe`; при `E_ACCESSDENIED` проверьте доступ к камере в Windows.
- Панель: в верхней карточке отображается строка «Виртуальная камера»: `Ожидание телефона` / `Видео с телефона` / `Недоступна (запустите MicBridge.Setup.exe)` / `Не поддерживается Windows` / `Камера недоступна` (не открылась разделяемая память). Диагностика: `MicBridge.exe --vcam-status` (код 0 при `Available`, иначе 1; выводит состояние, HRESULT и детали).
- При обновлении 1.3.0 → 2.0.0 без запуска нового Setup камера не зарегистрирована — нужно один раз запустить `MicBridge.Setup.exe` 2.0.0; приём и декодирование видео при этом работают.

### 2.4. Установщик 2.0.0

- Версия установщика — **2.0.0** (`FileVersion 2.0.0.0`), self-contained single-file win-x64, манифест `requireAdministrator`/`PerMonitorV2`/`supportedOS`; установка аудиодрайвера UnitraMic v0.1.0 и guard default playback сохранены. Сборка: `scripts\build-installer.ps1` — 152 unit-теста, `dist\windows\MicBridge.Setup.exe` (**68 075 135 байт**, SHA-256 `8162728CE36C2B1423303EC109DE03DA518DB8FCDE8456740E662D02F737947D`).
- **Встраивание DLL:** `scripts\build-installer.ps1` до сборки проверяет наличие `dist\vcam\MicBridge.VCam.Source.dll` и его SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89` (при отсутствии/несовпадении — понятная ошибка со ссылкой на `scripts\build-vcam.ps1`), копирует DLL в `installer\MicBridge.Setup\Resources\MicBridge.VCam.Source.dll`; csproj встраивает её как `EmbeddedResource` (`MicBridge.Setup.Resources.MicBridge.VCam.Source.dll`). Установщик сверяет SHA-256 встроенной DLL при общей проверке ресурсов (код 21 при повреждении) и после извлечения во временный каталог (`PackageStager`, как для файлов драйвера).
- **Установка/переустановка** (`--install`, `--install --silent`, GUI «Установить»/«Переустановить», а также `AlreadyInstalled` при уже установленном аудиодрайвере):
  1. Создаётся `%ProgramFiles%\MicBridge\VirtualCamera\`, извлечённая и проверенная DLL копируется в `%ProgramFiles%\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll` (сначала во временный `.new`, затем замена; если файл занят FrameServer — попытка переименовать старый в `MicBridge.VCam.Source.dll.old` и заменить, старый удаляется по возможности; если заменить не удалось — предупреждение, аудиоустановка не падает).
  2. Регистрация COM: скрытый запуск `%SystemRoot%\System32\regsvr32.exe /s "<dll>"` (через `ProcessRunner`, `ArgumentList`, без окна, ожидание до 30 с); проверяется код возврата 0 и ключ `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` (64-bit view): значение по умолчанию = путь к DLL, `ThreadingModel=Both`. Если `regsvr32` не подтвердил регистрацию — fallback: прямая запись этих значений в `HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` (64-bit) с повторной проверкой.
  3. Если DLL уже совпадает по SHA-256 и COM зарегистрирован — повторная запись/регистрация не требуется (идемпотентно). При `AlreadyInstalled` камера всё равно проверяется/доустанавливается, как и guard default playback; код возврата остаётся 0.
- **Политика ошибок камеры:** при успешной установке/проверке аудиодрайвера ошибка копирования/регистрации камеры не фатальна — код возврата остаётся **0**, но в `SetupOutcome.Warning` (выводится в CLI stdout и в UI отдельной строкой-предупреждением), в журнале и в `--status --json` (`virtualCameraStatus` ≠ `Installed`, `virtualCameraComRegistered:false`, `virtualCameraWarning`) отражается предупреждение. При конфликте HWID (20), ошибке ресурсов (21) и ошибке установки аудио до endpoints (22) камера не устанавливается/не изменяется.
- **Удаление** (`--uninstall`, `--uninstall --silent`, GUI «Удалить»): если аудиодрайвер не установлен, но камера присутствует — удаляется только камера, код 0. Снятие регистрации: `regsvr32.exe /s /u "<dll>"` (если DLL есть), проверка отсутствия ключа; при необходимости fallback удаляет только ключ `HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}` (если он указывает на наш путь DLL или путь пуст; чужой путь не удаляется). Затем удаляются `MicBridge.VCam.Source.dll` (и наш `.old`), пустой `%ProgramFiles%\MicBridge\VirtualCamera\` и пустой `%ProgramFiles%\MicBridge\` (только если пусты). Если DLL занята FrameServer — предупреждение, не фатальное для удаления аудио (остаточный файл виден в статусе); чужие файлы/ключи не затрагиваются.
- **Статус:** `--status --json` содержит поля `virtualCameraDllPresent` (bool), `virtualCameraDllPath` (string), `virtualCameraDllValid` (bool, SHA-256 = pin), `virtualCameraComRegistered` (bool: ключ InProcServer32 существует, default = путь DLL, `ThreadingModel=Both`), `virtualCameraClsid` (`{637020d5-4c0c-458f-a398-da7cfd406771}`), `virtualCameraStatus` (`NotFound` | `Invalid` | `NotRegistered` | `Installed`), `virtualCameraWarning` (string|null). Существующие поля и коды возврата не изменены (код `--status` — 0 только при установленном аудиодрайвере и валидных ресурсах; 1 — не установлен и т. п.). Текст `--status` и UI показывают строку «Virtual camera: installed / not registered / not found / file is corrupted — reinstall» (`Виртуальная камера: установлена / не зарегистрирована / не найдена / файл повреждён — переустановите`).
- **UI/локализация:** в карточке статуса окна Setup есть строка виртуальной камеры (обновляется после установки/удаления), кнопка «Удалить» активна и при наличии только камеры, подтверждение удаления упоминает камеру; шаги копирования/регистрации/удаления и предупреждения выводятся в журнал; строки en/ru (`status.camera`, `camera.status.*`, `step.camera*`, `msg.camera.warning`) покрыты тестом полноты словарей.
- **Тесты (152/152):** встроенный ресурс DLL (размер 4 344 832, SHA-256 `536C...`, побайтовое совпадение с `dist\vcam\MicBridge.VCam.Source.dll`), извлечение и проверка хэша в `PackageStager`, пути `%ProgramFiles%\MicBridge\VirtualCamera` и `regsvr32.exe`, аргументы `/s <dll>` и `/s /u <dll>`, нормализация путей, пути реестра/CLSID, классификатор `dllPresent/comRegistered/dllValid/installed` (Installed/NotRegistered/Invalid/NotFound, несовпадение пути/ThreadingModel, отсутствие DLL при наличии ключа), поля JSON/текста статуса и предупреждение, `SetupOutcome.Warning` без изменения кода, локализация en/ru, плюс прежние тесты аудиодрайвера/guard/ресурсов/CLI.
- **Live-проверка (UAC, Windows 11 22000 x64, `artifacts/vcam/`):** `MicBridge.Setup.exe --install --silent` → exit 0; DLL в `%ProgramFiles%\MicBridge\VirtualCamera\` с SHA-256, равным pin; ключ `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` с путём и `ThreadingModel=Both`. Цикл удаления/установки: `--uninstall --silent` → exit 0, DLL и ключ CLSID удалены, `--status --json` → exit 1, `installed:false`, `virtualCameraStatus:"NotFound"`; `--install --silent` → exit 0, DLL и CLSID восстановлены, `--status --json` → exit 0, `installed:true`, `virtualCameraStatus:"Installed"`, endpoints Unitra активны, default playback восстановлен на `Mi TV (NVIDIA High Definition Audio)` (guard, `verified=True`); после переустановки аудио E2E 15/15 (`e2e_unitra_after_reinstall_result.json`). Подробности цикла — `install_cycle.log`, `status1.out.txt`, `status_after_uninstall.out.txt`, `install2.out.txt`, `status2.out.txt`.

### 2.5. Видеосервер и декодирование (MicBridge.exe)

- Слушает `0.0.0.0:(audioPort + 1)` (по умолчанию **47801**), пока сервер включён; если `audioPort + 1 > 65535` — видео недоступно. В `HELLO_ACK` при согласованной возможности `video` добавляется поле `"videoPort": 47801`.
- Принимает одно видео-подключение и только при наличии активной аудиосессии (основного клиента); при завершении аудиосессии видео-соединение закрывается. Второй видео-клиент получает `ACK ok:false, error:"busy"`, подключение без аудиосессии — `not_connected`.
- Декодирует JPEG через **GDI+ (`System.Drawing`)** в BGRA32; если размеры JPEG отличаются от 1280×720 — масштабирует с сохранением пропорций и вписывает в 1280×720 (поля тёмные `#15171C`, alpha=255). Декодирование — в фоне; если приходит новый кадр, пока декодируется предыдущий, промежуточные кадры отбрасываются (всегда обрабатывается последний).
- Публикует BGRA в разделяемую память (2.2) и обновляет статус «Видео с телефона» в панели. При закрытии видео-соединения/остановке сервера публикация прекращается (камера через 1 с показывает заглушку).
- `VirtualCameraHost` и медиа-поток работают независимо от аудиосервера; видео-ошибки не завершают аудиосессию.

## 3. Протокол видео (TCP, порт audioPort + 1)

Полная спецификация — `docs/protocol.md`, раздел 8.

### 3.1. Согласование

- В аудио-`HELLO` Android добавляет `"video"` в `features` (например, `["pcAudio","video"]`). Сервер, поддерживающий видео, включает `"video"` в `HELLO_ACK.features` и добавляет `"videoPort": <audioPort+1>` (если видео-порт допустим). Клиент без `"video"` работает как раньше.
- Android открывает отдельное TCP-соединение на `videoPort` только когда пользователь включает камеру. Сервер принимает видео только при активной аудиосессии; иначе `ACK ok:false, error:"not_connected"` и закрытие.
- Один видео-клиент. При занятом слоте — `ACK ok:false, error:"busy"` и закрытие.

### 3.2. Формат кадра

Заголовок 16 байт (little-endian):

| Смещение | Размер | Поле |
|---:|---:|---|
| 0 | 4 | Magic `MBV1` (байты `0x4D 0x42 0x56 0x31`) |
| 4 | 1 | Type |
| 5 | 1 | Flags (бит 0 = 1 — камера активна; остальные 0) |
| 6 | 2 | Reserved (0) |
| 8 | 4 | Seq (uint32) |
| 12 | 4 | Length (uint32, ≤ 4 000 000) |

Типы: `1 HELLO` (Android→Windows, JSON), `2 ACK` (Windows→Android, JSON), `3 FRAME` (Android→Windows), `5 PING` (Windows→Android, пусто), `6 PONG` (Android→Windows, пусто, Seq = Seq PING), `7 ERROR` (Windows→Android, JSON `{"error":"...","message":"..."}`), `8 BYE` (в обе стороны, пусто). Неизвестный тип/magic/версия/длина > 4 000 000 — `ERROR protocol_error` и закрытие.

### 3.3. Рукопожатие и поток

1. Android → `HELLO` (Seq 0): `{"app":"MicBridge","version":"2.0.0","device":"Pixel 8","codec":"mjpeg","width":1280,"height":720,"fps":15}`.
2. Windows → `ACK` (Seq 0): `{"ok":true,"codec":"mjpeg","width":1280,"height":720,"fps":15}` либо `{"ok":false,"error":"busy|not_connected|unsupported_video","message":"..."}` и закрытие. Таймаут ожидания HELLO — 3 с; параметры `codec=mjpeg`, `width`/`height` 16..1920, `fps` 1..30.
3. Android → `FRAME` (Seq 1, 2, …): payload = 16-байтовый заголовок кадра + JPEG:

| Смещение | Размер | Поле |
|---:|---:|---|
| 0 | 8 | PtsMs (uint64, монотонные мс от начала захвата) |
| 8 | 2 | Width (uint16, 16..1920) |
| 10 | 2 | Height (uint16, 16..1920) |
| 12 | 4 | JpegLength (uint32, 100..3 000 000) |
| 16 | JpegLength | JPEG (baseline, YCbCr 4:2:0, без EXIF-поворотов — изображение уже ориентировано) |

   `Length` заголовка MBV1 = 16 + JpegLength. Сервер проверяет размеры/длину; при ошибке — `ERROR protocol_error` и закрытие. Сервер декодирует только последний кадр; промежуточные могут отбрасываться.
4. Windows → `PING` каждые 2 с (Seq увеличивается); Android отвечает `PONG` с тем же Seq. Видео-сессия закрывается, если от клиента 6 с нет ни одного валидного кадра/`PONG` (пока камера включена, кадры идут постоянно, поэтому таймаут срабатывает только при зависании/обрыве). `SO_TIMEOUT` чтения на Android — 6 с.
5. Выключение камеры: Android отправляет `BYE`, закрывает сокет, останавливает CameraX. Сервер прекращает публикацию кадров (заглушка). Аудиосессия не затрагивается.
6. При отключении аудиосессии/остановке сервера видео-соединение закрывается сервером; Android останавливает камеру и показывает сообщение.

## 4. Android-приложение 2.0.0

- Версия 2.0.0 (`versionCode 4`), `HELLO` c `features:["pcAudio","video"]`; парсинг `HELLO_ACK.videoPort`/`features`; при отсутствии `video`/`videoPort` видео недоступно.
- На экране «Подключено» — строка/кнопка **«Камера»** (под вкладками, над pager), открывающая отдельный экран `CameraScreen`. Кнопка активна, если сервер согласовал `video`; иначе строка неактивна и показывает «Камера не поддерживается сервером».
- `CameraScreen`: заголовок «Камера», кнопка «Назад» (останавливает камеру и возвращается на «Подключено»), предпросмотр фронтальной камеры (CameraX `PreviewView`), большая кнопка-переключатель «Включить камеру»/«Выключить камеру», статус («Камера выключена», «Подключение…», «Передача видео на ПК», ошибки), подсказка «Выберите MicBridge Virtual Camera в программе на ПК». Без вертикального скролла; тёмная тема; локализация на 13 языков + `zh-Hant` fallback.
- Захват: CameraX `Preview` + `ImageAnalysis` (селектор фронтальной камеры `DEFAULT_FRONT_CAMERA`, `STRATEGY_KEEP_ONLY_LATEST`, targetResolution 1280×720, `setTargetRotation(ROTATION_90)` для альбомной ориентации кадра), `YUV_420_888` → NV21 → `YuvImage.compressToJpeg(quality=70)` на фоновом executor; ограничение ~15 кадров/с; отправка FRAME в отдельном IO-потоке/очереди (если предыдущий кадр ещё отправляется — новый заменяет ожидающий, не копится очередь). Кадр может быть 1280×720 или иного размера (CameraX выбирает ближайший); Windows масштабирует.
- Разрешение `CAMERA` запрашивается при открытии экрана/включении камеры; при отказе — сообщение, камера не запускается. Если сервер не поддерживает видео — кнопка неактивна/пояснение.
- Камера останавливается при: нажатии «Выключить камеру», «Назад», уходе с экрана, `onStop` приложения, отключении от сервера, обрыве видео/аудио-соединения. Аудиосессия и foreground service продолжают работать при возврате на экран «Подключено»; в фоне камера не передаётся (v2.0.0).
- Тесты: `VideoProtocolTest` (14), `VideoStateTest` (6), `YuvConverterTest` (4), обновлённые `ProtocolTest` (26) и `LocalizationTest` (15); всего 117/117. Сборка APK; на реальном устройстве/эмуляторе не проверялось.

## 5. Ограничения v2.0.0

- Виртуальная камера доступна, только пока запущен `MicBridge.exe` (lifetime Session); при выходе приложения камера исчезает из списка устройств. Постоянное присутствие (lifetime System/CurrentUser) — план (`docs/roadmap.md`).
- Только Windows 11 build 22000+ (API `MFCreateVirtualCamera`); на Windows 10 камера недоступна (голосовой микрофон и звук ПК работают). Требуется включённый доступ к камере в Windows; при `Deny` — `E_ACCESSDENIED` и статус «Недоступна».
- Только видео (без звука в камере); MJPEG 1280×720, ~15 fps, без аппаратного кодирования H.264; при слабом Wi-Fi возможны задержки/пропуски кадров.
- Камера не работает в фоне Android и при заблокированном экране (останавливается при `onStop`); предпросмотр и передача только на экране «Камера».
- Один видео-клиент; видео принимается только при активной аудиосессии MicBridge.
- Для установки/обновления COM-компонента камеры требуется запуск `MicBridge.Setup.exe` 2.0.0 с UAC; автообновление 1.3.0 → 2.0.0 обновляет только exe/Setup, регистрация камеры выполняется запуском нового Setup.
- В DirectShow (например, `ffmpeg -f dshow`) устройство может перечисляться, но как DirectShow-источник не открывается: media source работает через Media Foundation/WinRT (`DeviceInformation`/`MediaFrameSourceGroup`, `MediaCapture`).

## 6. Проверено и не проверено

### 6.1. Проверено вживую (Windows 11 Enterprise 22000 x64, `artifacts/vcam/`)

- Установка `MicBridge.Setup.exe --install --silent` (UAC) → exit 0; DLL скопирована в `%ProgramFiles%\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll` с SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`; ключ `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` содержит путь к DLL и `ThreadingModel=Both`.
- Требование Windows: при `ConsentStore\webcam = Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` (`E_ACCESSDENIED`) даже для эталонного sample; на тестовом ПК доступ к камере включён (`Allow`).
- `MicBridge.exe --vcam-status` → `Available, 0x00000000` (exit 0). Пока `MicBridge.exe` запущен: WinRT `DeviceInformation`/`MediaFrameSourceGroup` и Media Foundation `MFEnumDeviceSources` находят 1 устройство `MicBridge Virtual Camera (Windows Virtual Camera)`; `ffmpeg -list_devices true -f dshow` перечисляет устройство, но открыть его как DirectShow-источник нельзя. После выхода `MicBridge.exe` камера исчезает.
- Headless-захват через WinRT `MediaCapture` + `MediaFrameReader` (RGB32 1280×720) без окон: заглушка `artifacts/vcam/live_placeholder.png` (1280×720, SHA-256 `0B8AABD8…`), при mock-клиенте `vidsend` (аудиосессия 47800 + видео 47801, MBV1 FRAME с тестовым JPEG 1280×720) `MicBridge.exe` открывает `Global\MicBridge.VCam.Frame` и камера отдаёт тестовый кадр (`live_frame.png`, SHA-256 `8E51EB16…`), после `BYE` и >1 с снова заглушка (`live_after.png` совпадает с `live_placeholder.png`). Итог — `artifacts/vcam/live_result.json`. Полный Windows-тракт (MBV1 → GDI+ JPEG → shared memory → FrameServer media source → MediaCapture) работает.
- Цикл установки/удаления/переустановки (UAC): `--uninstall --silent` → exit 0, DLL и ключ CLSID удалены, `--status --json` → exit 1, `installed:false`, `virtualCameraStatus:"NotFound"`; `--install --silent` → exit 0, DLL и CLSID восстановлены, `--status --json` → exit 0, `installed:true`, `virtualCameraStatus:"Installed"`, endpoints Unitra активны, default playback восстановлен на `Mi TV (NVIDIA High Definition Audio)`; аудио E2E после переустановки 15/15 (`e2e_unitra_after_reinstall_result.json`).

### 6.2. Проверено автоматически

- Windows-приложение: 431/431 unit-тестов (включая `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 5, `VirtualCameraHostTests` 12), mock-видео harness 9/9 (`artifacts/windows/video_server_result.json`).
- Media source: unit-тесты разделяемой памяти и COM smoke без регистрации — `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32 и NV12 (`test-rgb32.log`, `test-nv12.log`).
- Установщик: 152/152 unit-тестов, включая 22 теста виртуальной камеры; SHA-256 встроенной DLL.
- Android: 117/117 unit-тестов, локализация 171 ключ × 14 файлов (`verify-android-localization.ps1` — OK).

### 6.3. Не проверено

- Реальный Android-телефон: CameraX-предпросмотр и `ImageAnalysis`, YUV→NV21→JPEG, частота/размер кадров, MBV1 по Wi-Fi, сквозной тракт «камера телефона → `MicBridge Virtual Camera`», разрешение `CAMERA` и остановка камеры в фоне, обновление APK из приложения. Эмулятор не запускался.
- Живое Windows-самообновление 1.3.0 → 2.0.0 (юнит-тесты и `--check-updates` есть; реальная замена exe/Setup и последующий запуск Setup 2.0.0 не выполнялись).
- Ручные GUI-проверки (панель, окно установщика, экран «Камера»), Windows 10 (камера недоступна), другие сборки Windows 11.
