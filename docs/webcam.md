# Веб-камера MicBridge (v2.1.0)

## 1. Обзор

MicBridge передаёт изображение с камеры Android-телефона на Windows-ПК и публикует его как **виртуальную веб-камеру** `MicBridge Virtual Camera` для Zoom, Discord, браузеров, OBS, Windows Camera и других приложений.

- **Windows-камера — user-mode Media Foundation Virtual Camera** (API `MFCreateVirtualCamera`, Windows 11 build 22000+). Kernel-драйвер и аттестационная подпись не требуются.
- **Регистрация:** `MicBridge.Setup.exe` (UAC) копирует `MicBridge.VCam.Source.dll` в `%ProgramFiles%\MicBridge\VirtualCamera\` и регистрирует COM-сервер в HKLM (`regsvr32 /s`, fallback — прямая запись ключа). Без регистрации COM виртуальная камера недоступна, но приложение продолжает работать (голосовой микрофон и звук ПК не зависят от камеры).
- **Создание камеры (2.1.0):** `MicBridge.exe` **не создаёт камеру при запуске**. `VirtualCameraCoordinator` создаёт и запускает `VirtualCameraHost` в фоне только после подключения телефона (событие `ClientChanged` с не-null `ClientInfo`, т. е. после `HELLO_ACK`), и удаляет камеру при отключении телефона, остановке/перезапуске сервера и выходе. До подключения и после отключения `MicBridge Virtual Camera` отсутствует в списке устройств. Камера имеет lifetime `Session` и доступ `CurrentUser` (без UAC).
- **Заглушка:** пока телефон подключён, но не передаёт видео, media source показывает заглушку `MicBridge Virtual Camera` / `Waiting for phone...`. Если телефон не подключён или `MicBridge.exe` не запущен, камеры в системе нет.
- **Требование доступа к камере Windows:** в системе должен быть разрешён доступ к камере (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam = Allow`; Настройки → Конфиденциальность → Камера → «Доступ к камере» включён). При `Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` (`E_ACCESSDENIED`), приложение показывает статус «Недоступна», аудио работает.
- **Android-приложение 2.1.0:** отдельный экран «Камера» (открывается с экрана «Подключено»), предпросмотр CameraX, кнопка «Включить камеру»/«Выключить камеру», фронтальная камера по умолчанию с переключением на основную, ручной поворот кадра 0°→90°→180°→270°, передача MJPEG-кадров (однопроходная конвертация `YUV_420_888` → NV21 с поворотом, JPEG q65, целевая частота ~30 кадров/с) по отдельному TCP-порту `audioPort + 1` (по умолчанию 47801) протоколом MBV1 (`fps=30`). При уходе с экрана/сворачивании приложения/отключении камера останавливается; аудиосессия при этом не прерывается.

## 2. Компоненты Windows

### 2.1. Media source `MicBridge.VCam.Source.dll`

- Исходники: `vcam/MicBridge.VCam.Source/` (.NET 10, NativeAOT, `win-x64`; основа — MIT-проект `smourier/VCamNetSample`, DirectNAot, AotNetComHost и Microsoft Windows-Camera VirtualCamera sample; тексты лицензий и уведомления — `vcam/LICENSE`, `vcam/THIRD_PARTY_NOTICES.md`, описание — `vcam/README.md`). В v2.1.0 DLL не изменялась: версия 2.0.0.0, 4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`.
- CLSID media source: `{637020d5-4c0c-458f-a398-da7cfd406771}`; `sourceId` при создании камеры — строка `{637020d5-4c0c-458f-a398-da7cfd406771}`; friendly name: `MicBridge Virtual Camera` (Windows может добавить суффикс `(Windows Virtual Camera)`). CLSID прописан в `Shared.cs`, `[Guid]` класса `Activator` и `AssemblyInfo.cs`.
- Поток: один видео-поток, форматы **NV12** и **RGB32** (оба зарегистрированы в дескрипторе потока, по умолчанию RGB32), разрешение **1280×720**, номинально 30 fps (`MF_DEVICESTREAM_FRAMESERVER_SHARED=1`, поддержка нескольких потребителей через FrameServer). Если приложение-потребитель запросило RGB32 — отдаётся RGB32, иначе NV12; конвертация CPU (`CColorConvertDMO`) из BGRA32, D3D-менеджер игнорируется.
- Media source работает в процессе FrameServer/FrameServerMonitor, поэтому кадры получает через разделяемую память (см. 2.2), а не напрямую от MicBridge.exe.
- При отсутствии свежего кадра (heartbeat старше 1000 мс), до первого кадра или при недоступной секции рисуется заглушка: тёмный фон RGB(40,42,46), красная рамка 8 px, две центрированные надписи `MicBridge Virtual Camera` / `Waiting for phone...` (статичная BGRA-картинка 1280×720, генерируется в памяти встроенным растровым шрифтом 5×7, масштаб 8).
- Сборка AOT: `scripts/build-vcam.ps1` ищет .NET 10 SDK в порядке `DOTNET10_DOTNET` → `%USERPROFILE%\dotnet10\dotnet.exe` → `%USERPROFILE%\AppData\Local\Temp\opencode\vcam-research\dotnet10\dotnet.exe` (при наличии temp-копии и отсутствии `%USERPROFILE%\dotnet10` скрипт копирует SDK туда). Публикация: `dotnet publish vcam/MicBridge.VCam.Source/MicBridge.VCam.Source.csproj -c Release -r win-x64 -p:Platform=x64` (self-contained NativeAOT DLL, `StackTraceSupport=false`, `DebugType=none`). Результат: `dist/vcam/MicBridge.VCam.Source.dll` (4 344 832 байта, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`), логи и отчёт — `artifacts/vcam/` (`publish.log`, `build-summary.txt`, `sha256.txt`, `dll-check.txt`, `test-rgb32.log`, `test-nv12.log`). Копию в `installer/MicBridge.Setup/Resources/` добавляет сборка установщика.
- Проверка DLL: зависит только от системных библиотек (`ADVAPI32`, `bcrypt`, `KERNEL32`, `ole32`, `OLEAUT32`, `USER32`, UCRT), .NET-рантайм на ПК не требуется; абсолютных путей к профилю/temp/исходникам в DLL нет (`artifacts/vcam/dll-check.txt`).
- Экспорт COM: `DllGetClassObject`, `DllCanUnloadNow` (`S_FALSE`), `DllRegisterServer`, `DllUnregisterServer`. `DllRegisterServer` пишет `HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` с путём к загруженному DLL и `ThreadingModel=Both`; `regsvr32 /s <dll>` и `/s /i <dll>` работают одинаково (`DllInstall`), `/s /u` удаляет ключи; `/i:user` (HKCU) — только для отладки, FrameServer требует HKLM.
- Тесты media source без регистрации COM: `vcam/MicBridge.VCam.AotTest/` — unit-проверка разделяемой памяти (заголовок, DACL, отсутствие кадра, смена кадра, torn read, устаревший heartbeat, `ActiveSlot=-1`) и smoke-тест загрузки AOT DLL через `DllGetClassObject` без `regsvr32` (экспорты, неверный CLSID, оба формата, заглушка → кадр → смена → таймаут). Запуск: `powershell -ExecutionPolicy Bypass -File scripts/build-vcam.ps1`. Фактический результат: `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32 и NV12 (`artifacts/vcam/test-rgb32.log`, `artifacts/vcam/test-nv12.log`).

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

- Payload: 3 слота по **3 686 400 байт** (размер кадра 3 686 400 уже кратен 4096: 900 × 4096, поэтому `SlotBytes = Align(3 686 400, 4096) = 3 686 400`), начиная с offset 4096; общий размер секции — **11 063 296 байт** (4096 + 3 × 3 686 400). Writer пишет в неактивный слот, обновляет Sequence (нечётный → чётный), ActiveSlot, HeartbeatMs, Generation (увеличивается на 1 при каждой публикации; при инициализации — 1). Reader читает активный слот с проверкой seqlock (до 3 попыток, при torn read — повтор и счётчик); при отсутствии кадра, `ActiveSlot=-1` или HeartbeatMs старше 1000 мс — заглушка.
- Writer (MicBridge.exe) публикует BGRA32 1280×720 (top-down, alpha=255) после декодирования JPEG; новые кадры публикуются с неблокирующим троттлингом не чаще 30 мс (`PublishMinIntervalMs = 30`). **Keepalive (2.1.0):** после первого успешно декодированного кадра в активной видео-сессии при паузе >200 мс последний BGRA-кадр повторно публикуется с обновлением `HeartbeatMs`/`Sequence`/`Generation` (сохраняя `FrameTimestampMs`), не чаще ~5 раз/с; при закрытии сессии (`BYE`/ошибка/обрыв/остановка сервера) keepalive немедленно прекращается, до первого кадра не запускается, старый кадр в новой сессии не публикуется. Благодаря keepalive заглушка `Waiting for phone...` не мигает при паузах потока дольше 1 с; если кадров нет дольше 1 с после остановки keepalive, media source показывает заглушку.

### 2.3. Создание камеры в MicBridge.exe и `VirtualCameraCoordinator` (2.1.0)

- `VirtualCameraCoordinator` — потокобезопасный координатор: `SetConnected(bool)` меняет желаемое состояние и будит фоновый поток `MicBridge.VirtualCamera`, который последовательно вызывает `VirtualCameraHost.Start()` / `Dispose()`.
- `TrayApplicationContext` передаёт в координатор `ClientChanged`: при не-null `ClientInfo` (после `HELLO_ACK`) → `SetConnected(true)`; при `ClientChanged(null)`, остановке/перезапуске сервера (`PhaseChanged != Listening`) и выходе → `SetConnected(false)`/`DisposeAsync()`.
- `VirtualCameraHost.Start()`: проверка Windows build ≥ 22000, `MFStartup(MF_VERSION=0x00020070)`, `MFCreateVirtualCamera(MFVirtualCameraType_SoftwareCameraSource=0, MFVirtualCameraLifetime_Session=0, MFVirtualCameraAccess_CurrentUser=0, L"MicBridge Virtual Camera", L"{637020d5-4c0c-458f-a398-da7cfd406771}", nullptr, 0, &vcam)`, затем `IMFVirtualCamera::Start(nullptr)`; при удалении — `Stop()`, `Remove()`, `Release()`, `MFShutdown()`.
- Быстрые connect → disconnect → connect схлопываются до актуального желаемого состояния; если отключение/выход пришлось на старт, камера удаляется сразу после возврата `Start`; повторное подключение создаёт новый хост. `DisposeAsync()`/`Dispose()` идемпотентны.
- Ошибки (COM не зарегистрирован, Windows Camera Privacy запрещает доступ, API отсутствует, исключение фабрики) не роняют приложение и не ломают аудио/видео: `NeedsSetup` → статус «Недоступна (запустите MicBridge.Setup.exe)»; `Unsupported` → «Не поддерживается Windows». При `E_ACCESSDENIED` проверьте доступ к камере в Windows.
- Панель: в верхней карточке строка «Виртуальная камера»: пока телефон не подключён — `Ожидание телефона` (камера в системе отсутствует); при подключённом телефоне и ошибке старта — `Недоступна (запустите MicBridge.Setup.exe)` / `Не поддерживается Windows`; при активной публикации — `Видео с телефона`; при недоступной разделяемой памяти — `Камера недоступна`. `VirtualCameraUiStateResolver` учитывает `phoneConnected`.
- `MicBridge.exe --vcam-status`: **временная диагностика** — игнорирует подключение телефона, создаёт `VirtualCameraHost`, проверяет, выводит локализованный статус, состояние (`Available`/`NeedsSetup`/`Unsupported`), HRESULT и детали, затем освобождает/удаляет камеру; код 0 при `Available`, иначе 1.
- При обновлении 1.3.0 → 2.0.0/2.1.0 без запуска нового Setup камера не зарегистрирована — нужно один раз запустить `MicBridge.Setup.exe` 2.0.0+; приём и декодирование видео при этом работают. После запуска Setup камера создаётся при следующем подключении/переподключении телефона (без обязательного перезапуска приложения).

### 2.4. Установщик 2.1.0

- Версия установщика — **2.1.0** (`FileVersion 2.1.0.0`), self-contained single-file win-x64, манифест `requireAdministrator`/`PerMonitorV2`/`supportedOS`. Сборка: `scripts\build-installer.ps1` — **190 unit-тестов**, `dist\windows\MicBridge.Setup.exe` (**68 080 168 байт**, SHA-256 `6C3A6F9CF150657010264586F874465BA569F0AAEB5F7F64DB61695A04ACBDB0`). Установка аудиодрайвера UnitraMic v0.1.0 и guard default playback сохранены; регистрация/удаление media source камеры и `--status --json` (`virtualCamera*`) без изменений.
- **Встраивание DLL:** `scripts\build-installer.ps1` до сборки проверяет `dist\vcam\MicBridge.VCam.Source.dll` и его SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89` (при отсутствии/несовпадении — ошибка со ссылкой на `scripts\build-vcam.ps1`), копирует DLL в `installer\MicBridge.Setup\Resources\MicBridge.VCam.Source.dll`; csproj встраивает её как `EmbeddedResource`. Установщик сверяет SHA-256 встроенной DLL при общей проверке ресурсов (код 21 при повреждении) и после извлечения во временный каталог.
- **Установка/переустановка** (`--install`, `--install --silent`, GUI «Установить»/«Переустановить», `AlreadyInstalled`):
  1. Создаётся `%ProgramFiles%\MicBridge\VirtualCamera\`, проверенная DLL копируется в `MicBridge.VCam.Source.dll` (`.new` → замена; занятый FrameServer файл — `.old`/предупреждение, аудиоустановка не падает).
  2. Регистрация COM: `regsvr32.exe /s "<dll>"`, проверка кода 0 и ключа `HKLM\SOFTWARE\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32` (default = путь DLL, `ThreadingModel=Both`); fallback — прямая запись ключа с повторной проверкой. Если DLL уже совпадает по SHA-256 и COM зарегистрирован — повторная запись не требуется.
  3. **Repair path:** если существующий Unitra-девайс проблемный (`ProblemCode != 0` или не Started, например `ROOT\VIRTUALAUDIODRIVER\0001`, problem=10), он удаляется (`DIF_REMOVE`, fallback `pnputil /remove-device`, ожидание до 5 с), создаётся новый root-девайс и выполняется привязка; если после обычной привязки endpoints не появились за 20 с и девайс проблемный (без reboot), делается одна попытка repair: удалить проблемный девайс, пересоздать и перепривязать. Здоровый существующий девайс и чужие девайсы не пересоздаются; HWID-конфликт (20) отсекается до установки.
- **Политика ошибок камеры:** ошибка копирования/регистрации камеры не фатальна — код возврата остаётся **0**, предупреждение в `SetupOutcome.Warning` (CLI/UI/журнал) и поля `virtualCameraStatus`/`virtualCameraComRegistered`/`virtualCameraWarning` в `--status --json`. При конфликте HWID (20), ошибке ресурсов (21) и ошибке установки до endpoints (22) камера не трогается.
- **Удаление** (`--uninstall`, `--uninstall --silent`, GUI «Удалить»):
  1. Best-effort удаляется значение `MicBridge` в `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (если есть); доступ абстрагирован (`IStartupRegistry`/`HkcuRunRegistry`), отсутствие значения или ошибка/нет доступа логируются и не фатальны, код возврата не меняется; при установке/статусе автозапуск не трогается; при конфликте HWID (20) удаление ничего не меняет.
  2. Удаляются Unitra-устройства и OEM INF; после удаления установщик **ждёт фактического исчезновения endpoints/устройства/Unitra INF** — опрос каждые 400 мс до 10 с (`UninstallAudioSettle.WaitUntilSettled`), чтобы исключить гонку удаления. Остаточная служба `VirtualAudioDriver` до перезагрузки ошибкой не считается. Если остатки не исчезли за таймаут без reboot → `UninstallError` (код 22); если остатков нет → 0 (при запросе перезагрузки — 10).
  3. Снимается COM-регистрация камеры (`regsvr32 /s /u`, fallback — удаление только своего CLSID), удаляются `MicBridge.VCam.Source.dll`/`.old` и пустые каталоги `%ProgramFiles%\MicBridge\VirtualCamera\`/`%ProgramFiles%\MicBridge\` (чужие файлы/ключи не трогаются); занятая FrameServer DLL — предупреждение, не ломающее удаление аудио.
- **Статус:** `--status --json` содержит `virtualCameraDllPresent`, `virtualCameraDllPath`, `virtualCameraDllValid`, `virtualCameraComRegistered`, `virtualCameraClsid`, `virtualCameraStatus` (`NotFound`/`Invalid`/`NotRegistered`/`Installed`), `virtualCameraWarning`; коды возврата прежние (`0` только при установленном и здоровом аудиодрайвере и валидных ресурсах; `1` — не установлен/ошибка).
- **Тесты (190/190):** прежние тесты аудиодрайвера/guard/ресурсов/CLI/камеры (22 теста виртуальной камеры), 6 тестов очистки автозапуска на fake-`IStartupRegistry` без реального HKCU (`AutoStartCleanupTests`), 32 новых теста `UninstallSettleTests` (ожидание исчезновения endpoints/устройства/INF, таймаут → ошибка/22, остаточная служба не ошибка, reboot-коды) и `DeviceRepairPolicyTests` (проблемный/не Started Unitra-девайс → удалить и пересоздать, здоровый → оставить, чужой не трогать, одна попытка repair после таймаута только без reboot) на fake-пробах/задержках без реальных PnP-вызовов.
- **Живая проверка 2.1.0 (UAC, Windows 11 22000 x64, `artifacts/vcam/`):** `--uninstall --silent` → exit 0, значение `MicBridge` в HKCU Run удалено, DLL и ключ CLSID удалены; **сразу** `--install --silent` → exit 0, DLL и CLSID восстановлены, автозапуск не пересоздан; `--status --json` → exit 0, `installed:true`, `deviceInstanceId:"ROOT\\VIRTUALAUDIODRIVER\\0000"`, `deviceProblem:0`, endpoints оба `true`, `virtualCameraStatus:"Installed"`, `virtualCameraWarning:null`; default playback восстановлен на `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); аудио E2E после переустановки 15/15 (`e2e_unitra_2.1.0_result.json`). Логи: `install_cycle_21b.log`, `i21b_*.out.txt`.

### 2.5. Видеосервер и декодирование (MicBridge.exe)

- Слушает `0.0.0.0:(audioPort + 1)` (по умолчанию **47801**), пока сервер включён; если `audioPort + 1 > 65535` — видео недоступно. В `HELLO_ACK` при согласованной возможности `video` добавляется поле `"videoPort": 47801`.
- Принимает одно видео-подключение и только при наличии активной аудиосессии; при завершении аудиосессии видео-соединение закрывается. Второй видео-клиент получает `ACK ok:false, error:"busy"`, подключение без аудиосессии — `not_connected`. Видеосервер не управляет камерой: её созданием/удалением занимается `VirtualCameraCoordinator`.
- Декодирует JPEG через **GDI+ (`System.Drawing`)** в BGRA32. `JpegFrameDecodeSession` переиспользует один `Bitmap` 1280×720 и `Graphics` на всю сессию; JPEG читается из `byte[]` без лишней копии, для точного 1280×720 — 1:1 `NearestNeighbor` без масштабирования, для остальных размеров (включая повёрнутые кадры 720×1280) — `Bilinear` с сохранением пропорций и letterbox `#15171C` (`SourceCopy`, alpha=255 без отдельного цикла; `LockBits` одной операцией при совпадении stride). Замер: ~3,6 мс/кадр для 1280×720 и ~6,5 мс/кадр для 720×1280 — декодирование не является узким местом при 30 fps. Декодирование — в фоне; промежуточные кадры при занятом декодировании отбрасываются (всегда обрабатывается последний).
- Публикует BGRA в разделяемую память (2.2) с неблокирующим троттлингом 30 мс и keepalive последнего кадра при активной видео-сессии (`VideoServer` вызывает `SetSessionActive(true)` после `ACK` и `SetSessionActive(false)` при закрытии), обновляет статус «Видео с телефона» в панели и пишет статистику сессии в журнал (получено/декодировано/опубликовано/keepalive/ошибок/длительность/fps при закрытии и раз в 5 с). При закрытии видео-соединения/остановке сервера keepalive и публикация немедленно прекращаются (через 1 с заглушка). Видео-ошибки не завершают аудиосессию.

## 3. Протокол видео (TCP, порт audioPort + 1)

Полная спецификация — `docs/protocol.md`, раздел 8. В v2.1.0 формат MBV1 не менялся.

### 3.1. Согласование

- В аудио-`HELLO` Android добавляет `"video"` в `features` (`["pcAudio","video"]`). Сервер включает `"video"` в `HELLO_ACK.features` и добавляет `"videoPort": <audioPort+1>` (если видео-порт допустим). Клиент без `"video"` работает как раньше.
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

Типы: `1 HELLO` (Android→Windows, JSON), `2 ACK` (Windows→Android, JSON), `3 FRAME` (Android→Windows), `5 PING` (Windows→Android, пусто), `6 PONG` (Android→Windows, пусто, Seq = Seq PING), `7 ERROR` (Windows→Android, JSON `{"error":"...","message":"..."}`), `8 BYE` (в обе стороны, пусто). Неизвестный тип/magic/длина > 4 000 000 — `ERROR protocol_error` и закрытие.

### 3.3. Рукопожатие и поток

1. Android → `HELLO` (Seq 0): `{"app":"MicBridge","version":"2.1.0","device":"Pixel 8","codec":"mjpeg","width":1280,"height":720,"fps":30}`.
2. Windows → `ACK` (Seq 0): `{"ok":true,"codec":"mjpeg","width":1280,"height":720,"fps":30}` либо `{"ok":false,"error":"busy|not_connected|unsupported_video","message":"..."}` и закрытие. Таймаут ожидания HELLO — 3 с; параметры `codec=mjpeg`, `width`/`height` 16..1920, `fps` 1..30; Android запрашивает `fps=30` (`VideoProtocol.VIDEO_FPS = 30`; при разборе ACK значение вне 1..30 откатывается к 30).
3. Android → `FRAME` (Seq 1, 2, …): payload = 16-байтовый заголовок кадра + JPEG:

| Смещение | Размер | Поле |
|---:|---:|---|
| 0 | 8 | PtsMs (uint64, монотонные мс от начала захвата) |
| 8 | 2 | Width (uint16, 16..1920) |
| 10 | 2 | Height (uint16, 16..1920) |
| 12 | 4 | JpegLength (uint32, 100..3 000 000) |
| 16 | JpegLength | JPEG (baseline, YCbCr 4:2:0, качество 65, без EXIF-поворотов — изображение уже ориентировано) |

   `Length` заголовка MBV1 = 16 + JpegLength. `Width`/`Height` — итоговые размеры повёрнутого кадра (например, 1280×720 или 720×1280); Windows масштабирует в 1280×720. Сервер проверяет размеры/длину; при ошибке — `ERROR protocol_error` и закрытие. Сервер декодирует только последний кадр.
4. Windows → `PING` каждые 2 с (Seq увеличивается); Android отвечает `PONG` с тем же Seq. Видео-сессия закрывается, если от клиента 6 с нет ни одного валидного кадра/`PONG`. `SO_TIMEOUT` чтения на Android — 6 с.
5. Выключение камеры: Android отправляет `BYE`, закрывает сокет, останавливает CameraX. Сервер прекращает публикацию кадров (через 1 с заглушка). Аудиосессия не затрагивается.
6. При отключении аудиосессии/остановке сервера видео-соединение закрывается сервером, камера удаляется координатором; Android останавливает камеру и показывает сообщение.

## 4. Android-приложение 2.1.0

- Версия 2.1.0 (`versionCode 5`), `HELLO` c `features:["pcAudio","video"]` и версией `2.1.0`; парсинг `HELLO_ACK.videoPort`/`features`; при отсутствии `video`/`videoPort` видео недоступно.
- На экране «Подключено» — строка/кнопка **«Камера»** (под вкладками, над pager), открывающая отдельный экран `CameraScreen`. Строка активна, если сервер согласовал `video`; иначе неактивна и показывает «Камера не поддерживается сервером».
- `CameraScreen`: заголовок «Камера», кнопка «Назад» (останавливает камеру и возвращается на «Подключено»), область предпросмотра (CameraX `PreviewView`), компактный ряд из двух кнопок между превью и статусом/основной кнопкой: переключение камеры (`camera_switch_to_back` «Основная камера» / `camera_switch_to_front` «Фронтальная камера») и поворот (`Rotate90DegreesCw`, `camera_rotate_degrees` «Поворот: `<угол>`°», 0→90→180→270→0), статус, большая кнопка «Включить камеру»/«Выключить камеру», подсказка «Выберите MicBridge Virtual Camera в программе на ПК». Без вертикального скролла; тёмная тема; локализация 174 ключа × 14 файлов.
- **Выбор камеры:** `useFrontCamera = true` по умолчанию (фронтальная камера), при повторном открытии экрана сбрасывается на фронтальную. Кнопка переключения меняет `CameraSelector` (`DEFAULT_FRONT_CAMERA`/`DEFAULT_BACK_CAMERA`) и перепривязывает CameraX без разрыва видео-сессии MBV1; при выключенной камере меняет выбор для следующего включения. При отсутствии выбранной камеры или ошибке привязки — `Error(CameraUnavailable)` с обобщённым `error_video_camera_unavailable` («Камера недоступна на этом устройстве»), можно переключиться обратно и повторить запуск; аудио не затрагивается.
- **Ориентация, поворот и однопроходная конвертация:** `Preview` и `ImageAnalysis` используют `setTargetRotation(Surface.ROTATION_0)` (Activity портретная). `VideoFrameAnalyzer` (`STRATEGY_KEEP_ONLY_LATEST`, targetResolution 1280×720, throttle `FRAME_INTERVAL_NS = 33_000_000L` ≈ 30 fps) читает `YUV_420_888` и вызывает однопроходную `YuvConverter.convertRotated`: Y/U/V читаются напрямую из `ByteBuffer` с учётом `rowStride`/`pixelStride`, Y и VU сразу пишутся в итоговые координаты для угла `(imageInfo.rotationDegrees + manualRotation) % 360` (0/90/180/270, для 90/270 ширина и высота меняются местами, нечётные размеры округляются до чётных) в переиспользуемый NV21-буфер — без промежуточного NV21 и второго прохода `Nv21Rotator` (он оставлен для тестов/эталона). Ручной угол хранится в потокобезопасном `AtomicInteger` и читается через `rotationProvider` без перепривязки CameraX. Повёрнутый кадр сжимается `YuvImage.compressToJpeg(Rect, quality=65)` в переиспользуемый `ByteArrayOutputStream` (`reset()`); в `onFrame`/`FRAME` передаются итоговые ширина/высота. При ошибке поворота/сжатия — защитный fallback на неповёрнутый кадр/Bitmap-поворот, лог с тегом `MicBridge`; при превышении лимитов MBV1 кадр масштабируется `FrameSizing` (JPEG 65/50/40/30); watchdog 6 с без кадров → `Error(CameraFailed)`. Ошибки анализатора/сжатия игнорируются, `image.close()` в `finally`.
- Разрешение `CAMERA` запрашивается при открытии экрана/включении камеры; при отказе — сообщение, камера не запускается.
- Камера останавливается при: нажатии «Выключить камеру», «Назад», уходе с экрана, `onStop` приложения, отключении от сервера, обрыве видео/аудио-соединения. Аудиосессия и foreground service продолжают работать при возврате на «Подключено»; в фоне камера не передаётся.
- Тесты: `VideoProtocolTest` (14), `VideoStateTest` (6), `YuvConverterTest` (5), `YuvConverterRotatedTest` (6), `Nv21RotatorTest` (10), `FrameSizingTest` (7), `ProtocolTest` (26), `LocalizationTest` (15), `PcSpeakerStateTest` (16), `UpdateModelsTest` (19), `QrParserTest` (17) — всего **141/141**; локализация 174 ключа × 14 файлов. Сборка APK; на реальном устройстве/эмуляторе не проверялось.

## 5. Ограничения v2.1.0

- Виртуальная камера доступна, только пока запущен `MicBridge.exe` **и подключён телефон** (lifetime Session); при отключении телефона/остановке сервера/выходе камера исчезает из списка устройств. Постоянное присутствие (lifetime System/CurrentUser) — план (`docs/roadmap.md`).
- Только Windows 11 build 22000+ (API `MFCreateVirtualCamera`); на Windows 10 камера недоступна (голосовой микрофон и звук ПК работают). Требуется включённый доступ к камере в Windows; при `Deny` — `E_ACCESSDENIED` и статус «Недоступна».
- Только видео (без звука в камере); MJPEG (JPEG q65), целевая частота ~30 fps, без аппаратного кодирования H.264; при слабом Wi-Fi возможны задержки/пропуски кадров. При паузе потока после первого кадра Windows повторяет последний кадр (keepalive, ~5 раз/с), поэтому заглушка не мигает; фактическая частота на реальном телефоне после перехода на 30 fps не измерялась.
- Камера не работает в фоне Android и при заблокированном экране (останавливается при `onStop`); предпросмотр и передача только на экране «Камера».
- Один видео-клиент; видео принимается только при активной аудиосессии MicBridge.
- Для регистрации COM-компонента камеры при обновлении 1.3.0 → 2.0.0/2.1.0 требуется запуск `MicBridge.Setup.exe` 2.0.0+ (UAC). При обновлении 2.0.0 → 2.1.0 камера уже зарегистрирована, ручной Setup для неё не нужен; `MicBridge.Setup.exe` 2.1.0 несёт очистку автозапуска и исправления удаления/повторной установки.
- В DirectShow (например, `ffmpeg -f dshow`) устройство может перечисляться, но как DirectShow-источник не открывается: media source работает через Media Foundation/WinRT (`DeviceInformation`/`MediaFrameSourceGroup`, `MediaCapture`).

## 6. Проверено и не проверено

### 6.1. Проверено вживую в v2.1.0 (Windows 11 Enterprise 22000 x64, `artifacts/vcam/live_result.json`)

- **Жизненный цикл камеры и keepalive:** до подключения телефона WinRT `DeviceInformation` (video) = 0, `MediaFrameSourceGroup` = 0; после подключения mock-клиента (`vidsend`, аудио 47830 + видео 47831, MBV1 FRAME с тестовым JPEG 1280×720) — 1 устройство `MicBridge Virtual Camera (Windows Virtual Camera)`, кадр дошёл до `MediaCapture` (`live21_frame.png`, 1280×720, SHA-256 `8E51EB16…`); после отключения телефона — снова 0 устройств. `MicBridge.exe --vcam-status` → `Available, 0x00000000` (exit 0), после выхода камера удалена. **Живая проверка keepalive (2.1.0):** mock-поток 30 fps с паузой 2000 мс на 5-й секунде; во время паузы кадр на камере остался живым (`live21b_pause.png`, SHA-256 `8E51EB16…`, не заглушка), в журнале — keepalive 9 публикаций, мигания заглушки нет (`artifacts/vcam/live21b_sender.log`, `artifacts/vcam/live_result.json`).
- **Автозапуск CLI:** `--autostart-status` → `Autostart: disabled`, `Command: (none)` (exit 0); `--autostart on` (изолированный `MICBRIDGE_SETTINGS_DIR`) → `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\MicBridge = "C:\fun\btmic\dist\windows\MicBridge.exe"`, `startWithWindows:true`; `--autostart off` → значение удалено, `startWithWindows:false`; настройки пользователя в `%APPDATA%\MicBridge\settings.json` не изменялись; после теста автозапуск выключен.
- **Установщик 2.1.0 (UAC):** `--uninstall --silent` → exit 0, значение `MicBridge` в HKCU Run удалено, DLL и ключ CLSID удалены; сразу `--install --silent` → exit 0, DLL/CLSID восстановлены, автозапуск не пересоздан; `--status --json` → exit 0, `installed:true`, `deviceInstanceId:"ROOT\\VIRTUALAUDIODRIVER\\0000"`, `deviceProblem:0`, endpoints оба `true`, `virtualCameraStatus:"Installed"`; default playback `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); аудио E2E после переустановки 15/15 (`e2e_unitra_2.1.0_result.json`). Логи: `install_cycle_21b.log`, `i21b_*.out.txt`.
- **Требование Windows:** при `ConsentStore\webcam = Deny` `IMFVirtualCamera.Start` возвращает `0x80070005` (`E_ACCESSDENIED`); на тестовом ПК доступ включён (`Allow`).

### 6.2. Проверено автоматически

- Windows-приложение: **471/471** unit-тестов (включая `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 7 — в т.ч. переиспользуемая сессия декодера/alpha/letterbox/портрет, `VideoFramePipelineTests` 6 — keepalive/троттлинг 30 мс/остановка после сессии/статистика, `VirtualCameraHostTests` 12, `VirtualCameraCoordinatorTests` 12, `AutostartTests` 10, `UpdateTests` 57, `LocalizationTests` 82 для 113 ключей × 13); mock-видео harness 9/9 (`artifacts/windows/video_server_result.json`) и keepalive/30 fps harness 14/14 (`artifacts/windows/video_keepalive_result.json`: 30 FRAME за 990 мс → опубликовано 30, 30,3 fps; пауза 1,3 с → heartbeat свежий и кадр побайтово совпал; keepalive остановлен после BYE; 32/32/32/0).
- Media source: unit-тесты разделяемой памяти и COM smoke без регистрации — `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` для RGB32 и NV12 (`test-rgb32.log`, `test-nv12.log`); DLL не изменялась (2.0.0.0, SHA-256 `536C0B8B…`).
- Установщик: **190/190** unit-тестов (22 теста виртуальной камеры, 6 очистки автозапуска, 32 ожидания исчезновения endpoints/repair path).
- Android: **141/141** unit-тестов (`YuvConverterRotatedTest` 6, `FrameSizingTest` 7, `Nv21RotatorTest` 10, `YuvConverterTest` 5, `VideoProtocolTest` 14, `VideoStateTest` 6 и др.), локализация **174 ключа × 14 файлов** (`verify-android-localization.ps1` — OK).

### 6.3. Не проверено

- Реальный Android-телефон: CameraX-предпросмотр/`ImageAnalysis`, `rotationDegrees` и ручной поворот 0–270°, переключение фронтальная/основная, однопроходная конвертация YUV→NV21 с поворотом, JPEG q65, фактическая частота/размер кадров после перехода на 30 fps, MBV1 по Wi-Fi, сквозной тракт «камера телефона → `MicBridge Virtual Camera`», разрешение `CAMERA` и остановка камеры в фоне, обновление APK из приложения. Эмулятор не запускался.
- Живое Windows-самообновление 2.0.0 → 2.1.0 (юнит-тесты 57 и `--check-updates` есть; реальная замена exe/Setup не выполнялась).
- Визуальная проверка панели 2.1.0 (строка «Запуск с Windows» с тумблером, расчётная высота ~979,3 логических px): скриншоты `panel*.png`/`loc_*.png` остались от 2.0.0, GUI-автоматизация запрещена.
- Автозапуск после перезагрузки/выхода и входа в Windows, ручные GUI-проверки окна установщика и экрана «Камера», Windows 10 (камера недоступна, аудио работает), другие сборки Windows 11.
