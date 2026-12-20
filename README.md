# MicBridge

**Turn your Android phone into a wireless microphone and virtual webcam for your Windows PC — with its own virtual microphone, PC sound on the phone, no Steam required, and built-in GitHub updates.**

MicBridge is a pair of apps working together: a Windows tray application with a one-time virtual microphone installer and camera media source, and an Android app. The phone captures microphone audio and front-camera video, streams them over TCP to your PC, and the Windows app feeds the audio into a virtual microphone and publishes the video as a virtual webcam that Discord, Zoom, OBS, Telegram, browsers, games and any other Windows application can use. Both apps update themselves from GitHub Releases, and microphone audio is not echoed back through PC sound.

[**Download the latest release (v2.0.0)**](https://github.com/ghzcool/MicBridge/releases/latest)

## Features

- **MicBridge Virtual Microphone** — bundled, Microsoft-signed virtual audio driver (UnitraMic v0.1.0, MIT) installed once by `MicBridge.Setup.exe` with one UAC prompt. It stays present as a normal Windows recording device (`Microphone Array (Unitra Virtual Audio Cable)`) and carries silence whenever no phone is connected. No dependency on Steam or VB-Cable.
- **MicBridge Virtual Camera (v2.0.0)** — the phone's front camera is streamed as MJPEG (1280×720, ~15 fps) over a dedicated TCP port and exposed on Windows 11 as a Media Foundation virtual camera (`MicBridge Virtual Camera`) for Zoom, Discord, OBS, browsers and Windows Camera. A waiting placeholder (`MicBridge Virtual Camera` / `Waiting for phone...`) is shown whenever no video is arriving.
- **Android Camera screen (v2.0.0)** — open **Camera** from the connected screen, allow camera access, tap **Turn on camera**; CameraX preview and analysis send frames to the Windows virtual camera. The camera stops when you leave the screen, background the app, lock the screen or disconnect; audio keeps working.
- **No echo loop** — the installer and the Windows app make sure the virtual microphone is never left as the default playback device, and PC-sound capture excludes virtual-microphone render endpoints. With the phone microphone and PC sound active at the same time, your voice is not played back through PC sound.
- **Built-in updates from GitHub Releases** — both apps check the latest release, download the new version, verify SHA-256 and install it (Windows: helper script replaces the executables and restarts the app; Android: APK through the system installer via `FileProvider`).
- **Windows tray app** — click the tray icon (or run `MicBridge.exe --show`) to open a compact panel with server on/off, phone and microphone status, **Phone speaker** switch, virtual microphone info, **Virtual camera** status, LAN IP/port, QR code, an **Updates** block and Exit.
- **Android app** — connect by scanning the QR code or entering IP/port; three swipeable pages: **Push-to-talk** (page swipes disabled while held), **Microphone** toggle, and **PC sound**; **Camera** screen; background foreground-service operation with a Disconnect notification action; update card on the connection screen.
- **PC → phone audio** — optional, off by default: WASAPI loopback of the default playback device → 20 ms PCM frames → `AudioTrack`. Controlled from the phone or the Windows panel, always in sync.
- **13 UI languages** — follows the system language, falls back to English (see [Supported languages](#supported-languages)).

## Screenshot

<img src="artifacts/windows/loc_en.png" width="360" alt="MicBridge Windows tray panel with MicBridge Virtual Microphone, Virtual camera status and Updates block">

The Windows tray panel in English (using `MicBridge Virtual Microphone`, with the Virtual camera status line and the Updates block). The panel is available in 12 more languages; screenshots are in `artifacts/windows/loc_<code>.png`.

## Download and requirements

Grab the files from [Releases](https://github.com/ghzcool/MicBridge/releases/latest) (or build from source).

| Component | File | Requirements |
|---|---|---|
| Windows x64 | `MicBridge-2.0.0-windows-x64.zip` (full package) or individual `MicBridge.exe` + `MicBridge.Setup.exe` | Windows 10/11 x64 for audio; **Windows 11 build 22000+ and camera access enabled** for the virtual camera; administrator rights once for the driver and camera media source |
| Android | `MicBridge-2.0.0-android.apk` (debug-signed, sideload) | Android 8.0 (API 26) or newer |

`SHA256SUMS.txt` lists SHA-256 hashes for all assets. The phone and PC must be on the same local network; inbound TCP port `47800` (configurable in the Windows panel, 1024–65535) and the video port `port + 1` (default `47801`) must be reachable from the phone.

### Windows notes

1. Extract the ZIP. Run **`MicBridge.Setup.exe`** once and confirm UAC. Click **Install**: it verifies the embedded driver package (SHA-256 and Microsoft signature), installs it, creates `ROOT\VirtualAudioDriver`, waits for the audio endpoints and makes sure the virtual microphone is **not** left as the default playback device (a physical device such as speakers/TV is restored). It also copies `MicBridge.VCam.Source.dll` to `%ProgramFiles%\MicBridge\VirtualCamera\` and registers its COM class (`HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32`, `ThreadingModel=Both`); a camera registration problem is a warning and does not break audio.
2. Run **`MicBridge.exe`**. Allow access to **private networks** in the Windows Firewall prompt. The virtual camera `MicBridge Virtual Camera` exists only while `MicBridge.exe` is running and only on Windows 11 build 22000+; it disappears when the app exits.
3. The panel shows **MicBridge Virtual Microphone** and `Microphone Array (Unitra Virtual Audio Cable)`, plus the **Virtual camera** line (`Waiting for phone` / `Video from phone` / `Unavailable (run MicBridge.Setup.exe)` / `Not supported on Windows`). Steam Streaming Microphone and VB-Audio Virtual Cable are only fallbacks if the bundled driver is not installed.
4. **Camera access in Windows:** enable Settings → Privacy & security → Camera → **Camera access** (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam = Allow`). If access is denied, starting the virtual camera returns `0x80070005` (`E_ACCESSDENIED`) and the panel shows it as unavailable while audio still works.
5. **Virtual camera:** while the phone is not streaming, the camera shows the dark placeholder with `MicBridge Virtual Camera` / `Waiting for phone...`. Start the camera on the phone, then choose **MicBridge Virtual Camera** in Zoom, Discord, OBS, your browser or Windows Camera (Windows may list it as `MicBridge Virtual Camera (Windows Virtual Camera)`). DirectShow tools may list the device but cannot capture from it; capture uses Media Foundation/WinRT. Diagnostics: `MicBridge.exe --vcam-status` (exit 0 when available) and `MicBridge.Setup.exe --status --json` (fields `virtualCameraDllPresent`, `virtualCameraDllPath`, `virtualCameraDllValid`, `virtualCameraComRegistered`, `virtualCameraClsid`, `virtualCameraStatus`, `virtualCameraWarning`).
6. **Updates:** the tray panel has an **Updates** block; it auto-checks in the background and has a **Check for updates** button. When a newer release exists, click **Install** — the app downloads `MicBridge.exe` and `MicBridge.Setup.exe`, verifies SHA-256, exits, replaces the files via a helper script and restarts. If the program folder is not writable, it shows an error with an **Open release** action. If a release changes the driver, release notes will ask you to run `MicBridge.Setup.exe` after updating. CLI diagnostic: `MicBridge.exe --check-updates`.

- **Bundled driver provenance:** [Unitra.Mic.Driver v0.1.0](https://github.com/unitra-ai/Unitra.Mic.Driver/releases/tag/v0.1.0), MIT license, redistributed unmodified. `VirtualAudioDriver.sys` and its catalog are signed by **Microsoft Windows Hardware Compatibility Publisher** (verified with `signtool verify /kp`); pinned SHA-256 hashes are in `third_party/unitra-mic-driver/v0.1.0/SOURCE.md`.
- The driver is third-party kernel code, not a MicBridge-authored driver. Windows lists the endpoints as `Unitra Virtual Audio Cable`; MicBridge shows the microphone as **MicBridge Virtual Microphone** in its own panel. A branded MicBridge driver requires Microsoft attestation signing and is on the roadmap.
- The camera media source is a user-mode Media Foundation virtual camera (no kernel driver or attestation needed); its source and MIT/third-party notices are in `vcam/`.
- If another driver already owns hardware ID `ROOT\VirtualAudioDriver`, `MicBridge.Setup.exe` detects the conflict (exit code 20) and changes nothing. Uninstalling removes the device, endpoints and OEM package, and unregisters/removes the camera DLL and its CLSID key; a `VirtualAudioDriver` service entry may remain until reboot and does not block reinstall.

### Android notes

- On first connect allow microphone access and (on Android 13+) notification access; camera permission is requested when scanning a QR code and when opening the **Camera** screen (or enabling the camera there).
- **Camera:** the **Camera** row on the connected screen opens the **Camera** screen (inactive with "Camera is not supported by the server" on an older Windows server). Grant `CAMERA`, tap **Turn on camera**; the preview uses the front camera. Leaving the screen, pressing Back, backgrounding the app or locking the screen stops the camera and video, while the microphone/PC-sound session keeps running in the foreground service.
- **Updates:** the connection screen has an update card (auto-check once + **Check for updates**). **Download and install** fetches the APK, verifies SHA-256 and opens the system installer. If "install unknown apps" is not allowed for MicBridge, the app opens the corresponding system setting and retries when you return. Updates are not installed during an active session.
- The APK is debug-signed for sideloading; it is not distributed through Google Play.

## Quick start

1. On Windows run **`MicBridge.Setup.exe`** once (UAC → Install), enable Windows camera access, then start **`MicBridge.exe`** and allow private networks in the firewall.
2. Ensure the LAN IP address of your PC is selected in the panel (for example `192.168.1.35`); the default audio port is `47800` (video `47801`).
3. Install and open **MicBridge 2.0.0** on your Android phone.
4. Tap **Scan QR code** and point the camera at the QR code in the panel (or type IP/port); tap **Connect** and allow microphone access (and notifications).
5. In Discord, OBS, Zoom, your game or another Windows app, choose **`Microphone Array (Unitra Virtual Audio Cable)`** as the input device. Fallback on PCs without the bundled driver: `Microphone (Steam Streaming Microphone)` or `CABLE Output (VB-Audio Virtual Cable)`.
6. Hold **Push-to-talk** while speaking, or switch to **Microphone** and tap the big button. Switch to **PC sound** (or use **Phone speaker** in the panel) to hear PC audio on the phone — with no digital echo of your microphone.
7. For video: on the phone open **Camera**, allow camera access and tap **Turn on camera**; in your Windows app choose **`MicBridge Virtual Camera`**. Expect the `Waiting for phone...` placeholder whenever video is not streaming.
8. Updates: use the **Updates** block in the Windows panel or the update card on the Android connection screen. From 1.3.0 onward new releases can be installed from inside the apps; after updating from 1.3.0 to 2.0.0, run the new `MicBridge.Setup.exe` 2.0.0 once to register the camera.
9. Quit the Windows app with **Exit** in the tray panel. Remove the virtual microphone and camera via `MicBridge.Setup.exe` → **Uninstall** (or `--uninstall --silent`).

## Selecting the microphone and camera in Windows apps

Select **`Microphone Array (Unitra Virtual Audio Cable)`** — this is the MicBridge Virtual Microphone (some apps show it as `Unitra Virtual Audio Cable`). You can also set it as the default input device in Windows Settings → System → Sound → Input. For video select **`MicBridge Virtual Camera`** (some apps show `MicBridge Virtual Camera (Windows Virtual Camera)`) while `MicBridge.exe` is running. The Windows app log (`%LOCALAPPDATA%\MicBridge\logs\micbridge.log`) records the selected backend, default-playback guard actions, video/camera events and every real microphone on/off transition; the installer log is `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log`.

## PC sound on your phone (without echo)

- **Where to control it:** the **Phone speaker** switch in the Windows panel or the **PC sound** page in the Android app. The server owns the state and confirms it to both sides.
- **What is captured:** a physical playback device via WASAPI loopback (the default playback device; if the default is a virtual microphone render endpoint, the app picks a physical device). Audio is converted to PCM16 mono 48 kHz; silence is filled with zero frames.
- **Echo prevention:** `Speakers (Unitra Virtual Audio Cable)` must never be the default playback device. The installer restores a physical default playback after driver installation; the Windows app's `DefaultPlaybackGuard` repairs the default at server start / PC-sound enable; the capture selector skips virtual-microphone render endpoints. If no physical playback device exists, PC sound fails cleanly with `pc_audio_unavailable` instead of looping the microphone.
- **Acoustic echo:** using the phone microphone and PC sound together can still feed the phone speaker into the phone microphone. Use headphones or enable only one of them.
- **On the phone:** `AudioTrack` at media volume on the default media output; a "PC sound on" chip appears in the header while active.

## Background operation on Android

When you tap Connect, MicBridge starts a microphone-type foreground service with an ongoing notification ("Connecting…" / "Connected: <PC name>") and a **Disconnect** action. Leaving the app, switching apps, turning the screen off or swiping the task from Recents does not stop the microphone/PC-sound session. **Disconnect**, **Back** on the connected screen, the notification action, or a connection error stops the session and releases the microphone, audio track and socket. The camera and video stream are separate from the audio session and stop whenever the app goes to the background (`onStop`), the screen is left or the session ends. Some OEMs aggressively stop background services; disable battery optimization for MicBridge if needed.

## Automatic updates from GitHub Releases

- Both apps call `GET https://api.github.com/repos/ghzcool/MicBridge/releases/latest`, compare semantic versions and offer the newer release. Details and the asset contract are in [`docs/updates.md`](docs/updates.md) (Russian).
- Release assets: `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk`, `SHA256SUMS.txt`. The apps verify the downloaded file against the GitHub asset `digest` (`sha256:<hex>`) or, if absent, `SHA256SUMS.txt`; a download without a verifiable checksum is never installed.
- The Windows self-update helper waits for the current PID, replaces `MicBridge.exe` and `MicBridge.Setup.exe` next to the current executable, restarts the app and deletes itself. The audio driver and camera COM registration are not updated silently.
- **Updating from 1.3.0 to 2.0.0:** the in-app update replaces `MicBridge.exe` and copies `MicBridge.Setup.exe`, but does not register the camera media source. Run the new **`MicBridge.Setup.exe` 2.0.0** once (UAC → Install) after updating, then restart `MicBridge.exe`; until then the panel shows the camera as unavailable while audio and PC sound work. The live Windows 1.3.0 → 2.0.0 self-update has not been exercised yet; the updater logic is covered by unit tests with a substituted HTTP handler, and `--check-updates` works against the real API.

## Supported languages

The interface follows the **system language** automatically; unsupported languages fall back to **English**.

| Language | Code | Language | Code |
|---|---|---|---|
| English (default / fallback) | `en` | Русский | `ru` |
| Español | `es` | Português (Brasil) | `pt` |
| Deutsch | `de` | Français | `fr` |
| Italiano | `it` | Türkçe | `tr` |
| 简体中文 | `zh` | 日本語 | `ja` |
| 한국어 | `ko` | हिन्दी | `hi` |
| Bahasa Indonesia | `id` | | |

- **Windows app:** 112 keys in 13 built-in dictionaries (including the Virtual camera line and 9 `video.*` messages); language from `CultureInfo.CurrentUICulture` (e.g. `de-AT` → `de`, unknown → `en`); diagnostic override `MICBRIDGE_LANG=<code>`.
- **Android app:** 171 keys in 14 resource files (including the Camera screen and 25 camera/video keys); `zh-Hant` maps to English rather than Simplified Chinese.
- **Installer:** English and Russian (including camera status/warning strings), chosen from the system language, fallback English (`MICBRIDGE_LANG=en|ru`).
- No in-app language picker yet.

## How it works

```
Android phone                                      Windows PC
┌────────────────────────────────────┐  TCP :47800  ┌─────────────────────────────────────────┐
│ Compose UI: Connect / QR / Connected│              │ MicBridge.exe - tray app (WinForms)      │
│  + Camera screen + update card      │ ─ HELLO ───► │ TCP server, one client at a time        │
│ MicBridgeController (app-scoped)    │ ◄ HELLO_ACK ─│ DefaultPlaybackGuard (physical output)   │
│ MicBridgeService (foreground)       │ ─ AUDIO ───► │ VirtualMicBackend:                       │
│ AudioRecord 48 kHz mono PCM16       │ ─ STATE ───► │  1. MicBridge Virtual Microphone         │
│ PcAudioPlayer (AudioTrack 48 kHz)   │ ◄ PC_AUDIO ── │  2. Steam Streaming Microphone (fallback)│
│ CameraX Preview + ImageAnalysis     │ ─ SPEAKER ──► │  3. VB-Audio Virtual Cable (fallback)    │
│ VideoSession (MBV1, TCP :47801)     │ ◄ STATUS ──── │ PcAudioCapture: WASAPI loopback of a     │
│ UpdateManager (APK + SHA-256)       │ ◄ PING/PONG ─ │  physical playback device                │
└────────────────────────────────────┘              │ VideoServer (MBV1, TCP :47801)           │
        │ MBV1 HELLO/ACK/FRAME/BYE                   │  (-) GDI+ JPEG → BGRA32 1280x720         │
        └───────────────────────────────────────────►│  (-) shared memory Global\MicBridge.VCam.Frame
                                                     │ VirtualCameraHost (MFCreateVirtualCamera)│
                                                     │  (-) MicBridge.VCam.Source.dll in        │
                                                     │      FrameServer → RGB32/NV12 1280x720   │
                                                     │ UpdateService (GitHub Releases)          │
                                                     └───────────────────┬─────────────────────┘
                                                                         ▼
                                                   Discord / OBS / Zoom / browser capture from
                                                   "Microphone Array (Unitra Virtual Audio Cable)"
                                                   and "MicBridge Virtual Camera"
```

- **Audio transport:** one TCP connection, 12-byte binary header (`MB`, version 1, type, sequence, payload length), little-endian. Binary protocol version is 1; reverse audio is the optional negotiated `pcAudio` extension (`features:["pcAudio"]`): frame types 9 `SPEAKER`, 10 `PC_AUDIO`, 11 `SPEAKER_STATUS`. Full specification: [`docs/protocol.md`](docs/protocol.md).
- **Audio:** PCM16 signed little-endian, mono, 48 kHz, 960 samples (1920 bytes, 20 ms) per `AUDIO`/`PC_AUDIO` frame. No compression or encryption.
- **Virtual microphone:** MicBridge writes float stereo samples into `Speakers (Unitra Virtual Audio Cable)`; Windows apps capture from `Microphone Array (Unitra Virtual Audio Cable)`. Muted/disconnected/silent phone input results in silence in the virtual microphone.
- **PC sound:** the server confirms `SPEAKER_STATUS`; `PC_AUDIO` flows only after `enabled:true` and stops before `enabled:false`. Default playback is kept away from the virtual microphone and the loopback selector excludes it.
- **Virtual camera transport:** audio `HELLO` negotiates `"video"` (`features:["pcAudio","video"]`); `HELLO_ACK` returns `"video"` and `"videoPort": audioPort + 1` (default `47801`). The video socket accepts one client and only while an audio session is established (`busy` / `not_connected` / `unsupported_video` otherwise). MBV1 uses a 16-byte header (`MBV1`, type, flags, reserved, seq, length ≤ 4 000 000); types 1 `HELLO`, 2 `ACK`, 3 `FRAME`, 5 `PING`, 6 `PONG`, 7 `ERROR`, 8 `BYE`. Each `FRAME` payload is a 16-byte frame header (`PtsMs` u64, `Width`/`Height` u16 in 16..1920, `JpegLength` u32 in 100..3 000 000) followed by a baseline JPEG. Full specification: [`docs/protocol.md`](docs/protocol.md) section 8 and [`docs/webcam.md`](docs/webcam.md).
- **Video pipeline:** the Windows `VideoServer` decodes JPEG with GDI+ (`System.Drawing`) into BGRA32 1280×720 (aspect-preserving letterbox), publishes to the shared section `Global\MicBridge.VCam.Frame` (4096-byte header, three BGRA32 slots, seqlock, heartbeat 1000 ms). The NativeAOT COM media source `MicBridge.VCam.Source.dll` runs inside FrameServer, reads the latest frame, converts BGRA32 to RGB32/NV12 on the CPU and exposes `MicBridge Virtual Camera`; stale/missing frames are replaced by the placeholder.
- **Camera lifetime:** `VirtualCameraHost` calls `MFCreateVirtualCamera` with lifetime `Session` and access `CurrentUser` at app start and `Stop`/`Remove` at exit, so the camera is present only while `MicBridge.exe` is running.
- **Heartbeat:** `PING` every 2 seconds on both audio and video sockets; idle sessions close after 6 seconds without a client frame; clients answer `PONG`.
- **Compatibility:** 1.0.0 clients (no `features`) receive no frames 9–11; 1.1.0–1.3.0 apps interoperate with Windows 2.0.0 for audio and PC sound; 1.3.0 Android lacks the camera screen and does not request `video`. A 2.0.0 Android client against an older Windows server has the Camera row disabled with "Camera is not supported by the server".

## Build from source

Prerequisites: Windows 10/11 x64 with PowerShell, .NET SDK 8 (Windows app and installer), **.NET SDK 10** (camera media source, NativeAOT); for Android — JDK 17+ (tested JDK 21), Android SDK platform `android-35`, build-tools `35.0.0`, Gradle 8.9.

```powershell
# Camera media source: .NET 10 NativeAOT + unit/COM smoke tests (RGB32/NV12) + dist\vcam\MicBridge.VCam.Source.dll
powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1

# Windows app: 431 unit tests + self-contained dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Installer: 152 unit tests + dist\windows\MicBridge.Setup.exe (requires built camera DLL; embeds it)
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1

# Android app: 117 unit tests + dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Verify Android localization resource completeness (171 keys x 14 files)
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

- `build-vcam.ps1` searches .NET SDK 10 in `DOTNET10_DOTNET`, `%USERPROFILE%\dotnet10\dotnet.exe`, then a temporary SDK copy (copying it to `%USERPROFILE%\dotnet10` if needed). `build-windows.ps1` and `build-installer.ps1` search .NET SDK 8 in `DOTNET8_DOTNET`, `PATH`, `C:\Program Files\dotnet\dotnet.exe`, then a local portable SDK. Close any running `dist\windows\MicBridge.exe` before republishing it (or use `-OutDir` for the Windows build).
- `build-installer.ps1` checks `dist\vcam\MicBridge.VCam.Source.dll` and its SHA-256 (`536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`) before building and writes only `MicBridge.Setup.exe`. The media source tests are `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` for RGB32 and NV12.
- `build-android.ps1` uses `C:\Android\jdk21`, `C:\Android\Sdk`, `C:\Android\gradle-8.9`; adjust for another machine or run Gradle directly.
- Never modify files in `third_party/unitra-mic-driver/v0.1.0/` — any change invalidates the Microsoft signature.
- **Release asset contract:** every release must include `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk` and `SHA256SUMS.txt` (see [`docs/updates.md`](docs/updates.md)).

## Verification status (v2.0.0)

- **Windows app:** 431/431 unit tests (including `DefaultPlaybackGuardTests` 36, `UpdateTests` 56, `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 5, `VirtualCameraHostTests` 12, `LocalizationTests` 81 for 112 keys × 13). Mock video harness 9/9: MBV1 handshake errors (`unsupported_video`, `not_connected`, `busy`), audio ACK with `features:["pcAudio","video"]` and `videoPort`, JPEG decode, shared-memory publish (BGRA32 1280×720) and audio/video session coupling. Real microphone E2E through the bundled driver 15/15; PC-sound E2E 25/25; capture-error scenario 6/6; tray panel 7/7; UI scenarios 15/15; 13-language screenshots 13/13 (112 keys). `--check-updates` against the real GitHub API reports up to date for 2.0.0. No-feedback echo protection was verified 8/8 in three scenarios on 1.3.0; the guard code is unchanged in 2.0.0 and the scenario was not rerun.
- **Camera media source:** built as .NET 10 NativeAOT (`MicBridge.VCam.Source.dll`, 4 344 832 bytes, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`); shared-memory unit tests and COM smoke tests PASS for RGB32 and NV12; depends only on system libraries.
- **Installer:** 152/152 unit tests (including 22 virtual-camera tests). Live with UAC on Windows 11 22000 x64: install copies the camera DLL and creates the CLSID key (`InprocServer32`, `ThreadingModel=Both`); `--uninstall --silent` removes driver, OEM package, camera DLL and CLSID; `--status --json` reports `installed:false`, `virtualCameraStatus:"NotFound"` after uninstall; reinstalling restores both with exit 0, `virtualCameraStatus:"Installed"`, active Unitra endpoints and default playback restored to `Mi TV (NVIDIA High Definition Audio)`; audio E2E after reinstall 15/15. Default-playback guard live check (forced Unitra default → physical `Mi TV`) passed.
- **Live virtual camera (Windows 11 Enterprise 22000 x64):** Windows camera access enabled (`ConsentStore\webcam = Allow`; `Deny` returns `0x80070005`). `MicBridge.exe --vcam-status` → `Available, 0x00000000` (exit 0). While `MicBridge.exe` runs, WinRT `MediaFrameSourceGroup` and `MFEnumDeviceSources` list one device `MicBridge Virtual Camera (Windows Virtual Camera)`; `ffmpeg -f dshow` lists it but cannot capture from it. Headless WinRT `MediaCapture` + `MediaFrameReader` (RGB32 1280×720) returns the placeholder (`live_placeholder.png`, SHA-256 `0B8AABD8…`), the test frame when a mock MBV1 sender streams a 1280×720 JPEG (`live_frame.png`, SHA-256 `8E51EB16…`), and the placeholder again after `BYE` (`live_after.png` matches the placeholder). The camera disappears after `MicBridge.exe` exits. Full pipeline MBV1 → GDI+ JPEG → shared memory → FrameServer media source → MediaCapture works.
- **Android app:** 117/117 unit tests (`ProtocolTest` 26, `QrParserTest` 17, `LocalizationTest` 15, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19, `VideoProtocolTest` 14, `VideoStateTest` 6, `YuvConverterTest` 4); localization check 171 keys × 14 files OK; APK versionCode 4 / versionName 2.0.0 with `CAMERA`, `REQUEST_INSTALL_PACKAGES` and `FileProvider`.
- **Not yet verified:** a physical Android phone (camera preview/CameraX analysis, YUV→JPEG, MBV1 over Wi-Fi, end-to-end video into `MicBridge Virtual Camera`, APK update flow, background/permission behavior); the live Windows self-update from 1.3.0 to 2.0.0; manual GUI checks; Windows 10 (camera unavailable, audio works); other Windows 11 builds. The Android emulator was not used.

See [`docs/testing.md`](docs/testing.md) and `artifacts/` for evidence.

## Project structure

```
AGENTS.md                 mandatory documentation rules for AI agents working on the project
README.md                 this file (English)
docs/                     developer and user documentation (Russian)
  README.md               documentation index and current state
  architecture.md         components, data flow, virtual microphone, echo guard, virtual camera, updates
  protocol.md             MicBridge v1 protocol, pcAudio extension, MBV1 video protocol and QR format
  webcam.md               virtual webcam v2.0.0: media source, shared memory, video protocol, Android camera, installer
  virtual-microphone.md   bundled signed driver, installer, default-playback guard, own-driver plan
  updates.md              GitHub Releases update contract (Windows and Android)
  windows.md              Windows app internals, localization, build, tests
  android.md              Android app internals, Camera screen, foreground service, updater, tests
  localization.md         supported languages, fallback rules, translation guidelines
  testing.md              build commands, test matrix, latest results, limitations
  roadmap.md              current state and plans (own signed driver, camera lifetime/background, security)
  user-guide.md           end-user guide (Russian)
windows/                  .NET 8 WinForms tray app + xUnit tests
vcam/                     .NET 10 NativeAOT media source (MicBridge.VCam.Source.dll) + COM smoke tests + licenses
installer/                .NET 8 WinForms/CLI installer for UnitraMic and camera COM registration + xUnit tests
third_party/unitra-mic-driver/v0.1.0/  unmodified MIT-licensed, Microsoft-signed driver package + licenses
android/                  Kotlin / Jetpack Compose app
scripts/                  build-vcam.ps1, build-windows.ps1, build-installer.ps1, build-android.ps1, verify-android-localization.ps1
artifacts/                screenshots, logs, WAV/PNG files, live camera/mock harnesses and test harness sources
dist/                     local build output (not tracked; released binaries are on GitHub Releases)
```

## Roadmap

- **Virtual camera next:** permanent camera lifetime (System/CurrentUser registered by the installer) so the camera stays present without `MicBridge.exe`; background camera on Android via a `camera`-type foreground service; camera/resolution/FPS selection; lower-bandwidth codec or hardware encoding; multiple video clients; validation on Windows 10 (currently unavailable) and more Windows 11 builds.
- **Own branded MicBridge driver with Microsoft attestation signing:** replace the bundled UnitraMic kernel driver with `MicBridge Virtual Audio Device` once an EV code-signing certificate and Microsoft Partner Center hardware-dev attestation are available.
- Windows autostart, choosing the virtual microphone and PC-sound playback device, level meters, Opus compression for weak Wi-Fi, auto-connect to the last PC, in-app language picker; Android OEM battery-optimization robustness; optional pairing token/PIN and channel encryption.

See [`docs/roadmap.md`](docs/roadmap.md) for details (Russian).

## Known limitations

- **Camera requirements and lifetime:** the virtual camera needs Windows 11 build 22000+ and enabled Windows camera access; it exists only while `MicBridge.exe` is running and only accepts one video client during an active audio session. Video is front camera only, MJPEG 1280×720 at ~15 fps with no camera audio and no hardware H.264. The Android camera works only on the Camera screen in the foreground and stops when the app is backgrounded or the screen is locked. DirectShow capture is not supported (use Media Foundation/WinRT apps).
- **The bundled kernel driver is third-party code:** UnitraMic v0.1.0 (Unitra), MIT-licensed, Microsoft-signed. Windows lists the endpoints as `Unitra Virtual Audio Cable`; a MicBridge-branded own driver requires Microsoft attestation signing. The hardware ID `ROOT\VirtualAudioDriver` conflicts with another open-source test-signed virtual audio driver; the installer refuses to touch an existing foreign device.
- **One-time administrator action is required** to install or repair the virtual microphone and to register the camera media source (`MicBridge.Setup.exe`, UAC). The tray app cannot install a kernel driver or register the COM server without elevation.
- **Updater:** in-app updates replace `MicBridge.exe`/`MicBridge.Setup.exe` (Windows) or the APK (Android), but the driver and camera COM registration are not updated silently. Updating from 1.3.0 to 2.0.0 requires running `MicBridge.Setup.exe` 2.0.0 once for the camera. Android updates require allowing "install unknown apps" for MicBridge. The live Windows self-replacement and the Android installer/update flow still need real-world verification.
- No authentication or encryption: anyone who can reach TCP ports 47800/47801 on your PC while the server is running can occupy the single client slot, send audio to the virtual microphone, enable PC → phone audio or publish video to the virtual camera. Use only on a trusted local network.
- One connected phone and one video client at a time.
- PC → phone audio captures a physical default playback device; there is no device picker yet, and extra buffers make it unsuitable for lip-synced video monitoring. Digital microphone echo is fixed, but acoustic feedback through the phone speaker is still possible — use headphones or enable only one mode.
- The Android app is debug-signed for sideloading only. Background operation depends on the foreground service and may be restricted by aggressive OEM battery management. The phone's system microphone indicator stays on for the whole session because `AudioRecord` runs continuously.
- The real-phone round trip with Android 2.0.0 and Windows 2.0.0 (including camera/video) still needs verification.

## Documentation

Developer and user documentation lives in [`docs/`](docs/README.md) and is currently written in Russian. Key documents: [`docs/webcam.md`](docs/webcam.md), [`docs/updates.md`](docs/updates.md), [`docs/virtual-microphone.md`](docs/virtual-microphone.md), [`docs/protocol.md`](docs/protocol.md), [`docs/testing.md`](docs/testing.md). Rules for AI agents are in [`AGENTS.md`](AGENTS.md).

## License

No license has been specified for MicBridge itself yet. The bundled UnitraMic driver is distributed under the MIT License; its license and third-party notices are included in the release archive and in `third_party/unitra-mic-driver/v0.1.0/`. The virtual camera media source is derived from MIT-licensed projects; its license and third-party notices are in `vcam/LICENSE` and `vcam/THIRD_PARTY_NOTICES.md`, and are included in the Windows release archive and installer.
