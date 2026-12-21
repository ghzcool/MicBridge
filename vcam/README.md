# Media source виртуальной камеры MicBridge (`MicBridge.VCam.Source.dll`)

AOT-COM-сервер Media Foundation Virtual Camera для Windows 11 (build 22000+). Работает внутри
FrameServer/FrameServerMonitor, читает BGRA32-кадры из разделяемой памяти и отдаёт потребителям
(Windows Camera, Zoom, Discord, OBS, браузеры) поток **1280×720**, 30 fps в форматах **RGB32** и **NV12**.

Контракт и формат разделяемой памяти — в `docs/webcam.md` (разделы 2.1–2.2).

## Параметры

- CLSID media source: `{637020d5-4c0c-458f-a398-da7cfd406771}` (совпадает с `sourceId` камеры в `MicBridge.exe`).
- Friendly name / описание: `MicBridge Virtual Camera`.
- Разделяемая память: **`Global\MicBridge.VCam.Frame`** (переопределение для тестов — переменная
  окружения `MICBRIDGE_VCAM_SECTION`, например `Local\MicBridge.VCam.Frame`).
- Секцию создаёт media source при старте потока (`CreateFileMappingW` + `SECURITY_ATTRIBUTES`),
  DACL: `D:P(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GRGW;;;IU)` — полный доступ `SYSTEM`,
  `LOCAL SERVICE`, `BUILTIN\Administrators`, чтение/запись `INTERACTIVE`.
- Заголовок 4096 байт, 3 слота BGRA32 1280×720 (stride 5120, frame 3 686 400 байт, слот 3 686 400 байт — размер уже выровнен по 4096; общий размер секции 11 063 296 байт),
  seqlock `Sequence`, `HeartbeatMs` (`GetTickCount64`, таймаут 1000 мс), `ActiveSlot`, `FrameTimestampMs`,
  `Generation` (инкрементируется при каждой публикации).
- Поток: один видео-поток, форматы RGB32 (по умолчанию) и NV12; конвертация BGRA32 → NV12 на CPU через
  Media Foundation Color Converter DSP (CColorConvertDMO), D3D-менеджер игнорируется.
- Заглушка «нет сигнала»: тёмный фон RGB(40,42,46), красная рамка 8 px, центрированные надписи
  `MicBridge Virtual Camera` / `Waiting for phone...` (встроенный растровый шрифт 5×7, масштаб 8,
  генерируется в памяти; читаема в 1280×720).
- Читатель переживает torn read (повтор до 3 попыток), отсутствие кадра (`ActiveSlot=-1`/нулевой
  heartbeat) и устаревший heartbeat (заглушка).

## Структура

```
vcam/
  MicBridge.VCam.Source/        AOT-проект media source (.NET 10, win-x64)
    Shared.cs                   CLSID и friendly name
    SharedFrame.cs              SharedFrameLayout, SharedFramePublisher, SharedFrameReader
    FrameGenerator.cs           чтение кадров, заглушка с текстом, CPU-конвертация
    MediaSource.cs, MediaStream.cs, Activator.cs   COM-объекты Media Foundation
    Hosting/                    DllGetClassObject/DllRegisterServer/DllUnregisterServer
    External/                   AotNetComHost.*.dll (thunk только для DEBUG-сборки)
    Properties/                 AssemblyInfo (Guid, заголовок), версия 2.0.0.0
  MicBridge.VCam.AotTest/       unit/smoke-тесты (без регистрации COM)
  LICENSE                       MIT-лицензия проекта и upstream-компонентов
  THIRD_PARTY_NOTICES.md        перечень и полные тексты лицензий upstream
```

## Сборка и тесты

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1
```

Скрипт ищет .NET 10 SDK: `DOTNET10_DOTNET` → `%USERPROFILE%\dotnet10\dotnet.exe` →
`%USERPROFILE%\AppData\Local\Temp\opencode\vcam-research\dotnet10\dotnet.exe` (если SDK есть только
во временном пути, копирует его в `%USERPROFILE%\dotnet10`). Публикация:
`dotnet publish vcam/MicBridge.VCam.Source/MicBridge.VCam.Source.csproj -c Release -r win-x64 -p:Platform=x64`
(self-contained NativeAOT DLL, `StackTraceSupport=false`, `DebugType=none`).

Результат: `dist/vcam/MicBridge.VCam.Source.dll` (4 344 832 байта, SHA-256
`536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`), логи и проверки — в
`artifacts/vcam/` (`publish.log`, `test-build.log`, `test-rgb32.log`, `test-nv12.log`,
`dll-check.txt`, `sha256.txt`, `build-summary.txt`). DLL зависит только от системных библиотек
(ADVAPI32, bcrypt, KERNEL32, ole32, OLEAUT32, USER32, UCRT), .NET на ПК не требуется; абсолютных путей
к профилю/temp/исходникам в DLL нет.

Параметры скрипта: `-SkipTests`, `-SkipPublish`, `-Configuration Release`, `-OutDir <каталог>`.

### Тесты `vcam/MicBridge.VCam.AotTest`

- Unit-тесты разделяемой памяти: заголовок, DACL, отсутствие кадра, публикация/смена кадра,
  ротация слотов и `Generation`, torn read (нечётный `Sequence`), устаревший heartbeat (заглушка),
  `ActiveSlot=-1`, неверный размер кадра.
- Smoke-тест COM без `regsvr32` и без реестра: загрузка AOT DLL через `NativeLibrary.Load` +
  `DllGetClassObject`, проверка экспортов (`DllGetClassObject`, `DllCanUnloadNow` = `S_FALSE`,
  `DllRegisterServer`, `DllUnregisterServer`), неверный CLSID → ошибка, создание `IMFActivate` →
  `IMFMediaSourceEx`, наличие обоих форматов, запрос кадров RGB32/NV12: заглушка (рамка, фон, текст) →
  кадр от отдельного процесса-писателя → смена кадра → таймаут 1 с → заглушка.

Ручной запуск (после `dotnet build vcam\MicBridge.VCam.AotTest -c Release -p:Platform=x64`):

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\dotnet10"
vcam\MicBridge.VCam.AotTest\bin\x64\Release\net10.0-windows10.0.22621.0\MicBridge.VCam.AotTest.exe dist\vcam\MicBridge.VCam.Source.dll rgb32
vcam\MicBridge.VCam.AotTest\bin\x64\Release\net10.0-windows10.0.22621.0\MicBridge.VCam.AotTest.exe dist\vcam\MicBridge.VCam.Source.dll nv12
```

Ожидаемые строки: `UNIT_RESULT=PASS` и `AOT_COM_RESULT=PASS format=RGB32|NV12`. Тесты используют
`Local\...`-секции через `MICBRIDGE_VCAM_SECTION`; продакшн-код по умолчанию создаёт `Global\...`.

## Регистрация COM (только администратор / установщик)

Выполняется оркестратором или `MicBridge.Setup.exe` (UAC); тесты и сборка реестр не меняют.

```powershell
regsvr32.exe /s "C:\Program Files\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll"
regsvr32.exe /s /u "C:\Program Files\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll"
```

`DllRegisterServer` создаёт `HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InprocServer32`
со значением по умолчанию — путём к загруженному DLL и `ThreadingModel=Both`; `/s /i` работает через
`DllInstall` так же (`/i:user` пишет в HKCU только для отладки — FrameServer загружает DLL из HKLM).
DLL должна быть читаема службами FrameServer/FrameServerMonitor (установка в `%ProgramFiles%`).

## Ограничения

- Только CPU-путь (без D3D/GPU), Windows 11 build 22000+.
- Заглушка статична и генерируется в памяти; текст — фиксированный набор глифов для двух строк.
- `Global\`-секцию может создать процесс с соответствующими правами (FrameServer / администратор);
  интерактивные тесты без повышения прав используют `MICBRIDGE_VCAM_SECTION=Local\...`.
- Регистрация `regsvr32` и работа внутри FrameServer проверены вживую через `MicBridge.Setup.exe` 2.0.0 и захват через WinRT `MediaCapture` на Windows 11 22000 x64 (`docs/webcam.md`, раздел 6); в 2.1.0 DLL не изменялась (2.0.0.0). Keepalive/троттлинг публикации и ускоренный декодер реализованы в `MicBridge.exe` (не в media source). Ручные GUI-проверки, Windows 10 и реальный Android-телефон не проверялись.
