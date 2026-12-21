# MicBridge

**Turn your Android phone into a wireless microphone and virtual webcam for your Windows PC — with its own virtual microphone, a camera that appears only while your phone is connected, PC sound on the phone, optional Windows autostart, no Steam required, and built-in GitHub updates.**

MicBridge is a pair of apps working together: a Windows tray application with a one-time virtual microphone installer and camera media source, and an Android app. The phone captures microphone audio and camera video, streams them over TCP to your PC, and the Windows app feeds the audio into a virtual microphone and publishes the video as a virtual webcam that Discord, Zoom, OBS, Telegram, browsers, games and any other Windows application can use. Both apps update themselves from GitHub Releases, and microphone audio is not echoed back through PC sound.

[**Download the latest release (v2.1.0)**](https://github.com/ghzcool/MicBridge/releases/latest)

## Features

- **MicBridge Virtual Microphone** — bundled, Microsoft-signed virtual audio driver (UnitraMic v0.1.0, MIT) installed once by `MicBridge.Setup.exe` with one UAC prompt. It stays present as a normal Windows recording device (`Microphone Array (Unitra Virtual Audio Cable)`) and carries silence whenever no phone is connected. No dependency on Steam or VB-Cable.
- **MicBridge Virtual Camera** — the phone's camera is streamed as MJPEG (JPEG q65, target ~30 fps; single-pass rotated YUV→NV21 conversion on Android) over a dedicated TCP port and exposed on Windows 11 as a Media Foundation virtual camera (`MicBridge Virtual Camera`) for Zoom, Discord, OBS, browsers and Windows Camera. **The camera exists only while `MicBridge.exe` is running and a phone is connected**; it is created after the phone connects and removed on disconnect, server stop or app exit. A waiting placeholder (`MicBridge Virtual Camera` / `Waiting for phone...`) is shown while the phone is connected but not streaming. On Windows, the pipeline decodes with a reused GDI+ decode session (~3.6 ms at 1280×720, ~6.5 ms at 720×1280), publishes non-blockingly at 30 ms, and repeats the last frame (keepalive ~5 times/s) during stream pauses, so the placeholder does not flicker once video has started.
- **Android Camera screen** — open **Camera** from the connected screen, allow camera access, tap **Turn on camera**. The front camera is selected by default; switch between front and back cameras without dropping the video/audio session, and rotate the frame in 90° steps (0° → 90° → 180° → 270° → 0°) with the current angle shown on the button. Orientation follows the portrait activity (`ROTATION_0`, `rotationDegrees` + manual rotation); `YuvConverter.convertRotated` converts YUV_420_888 straight to rotated NV21 into a reused buffer (no intermediate NV21/Nv21Rotator pass), JPEG quality 65 is encoded into a reused stream, throttle is 33 ms (~30 fps). The camera stops when you leave the screen, background the app, lock the screen or disconnect; audio keeps working.
- **Windows autostart** — a **Start with Windows** toggle in the tray panel, plus `MicBridge.exe --autostart on|off` and `--autostart-status`. It manages the per-user `MicBridge` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (command = quoted full path to `MicBridge.exe`), keeps `startWithWindows` in `settings.json` (off by default), syncs at startup, and rolls back on registry/settings errors. Uninstalling removes the autostart value.
- **No echo loop** — the installer and the Windows app make sure the virtual microphone is never left as the default playback device, and PC-sound capture excludes virtual-microphone render endpoints. With the phone microphone and PC sound active at the same time, your voice is not played back through PC sound.
- **Built-in updates from GitHub Releases** — both apps check the latest release, download the new version, verify SHA-256 and install it (Windows: helper script replaces the executables and restarts the app; Android: APK through the system installer via `FileProvider`).
- **Windows tray app** — click the tray icon (or run `MicBridge.exe --show`) to open a compact panel with server on/off, phone and microphone status, **Phone speaker** switch, virtual microphone info, **Virtual camera** status, **Start with Windows** toggle, LAN IP/port, QR code, an **Updates** block and Exit.
- **Android app** — connect by scanning the QR code or entering IP/port; three swipeable pages: **Push-to-talk** (page swipes disabled while held), **Microphone** toggle, and **PC sound**; **Camera** screen; background foreground-service operation with a Disconnect notification action; update card on the connection screen.
- **PC → phone audio** — optional, off by default: WASAPI loopback of the default playback device → 20 ms PCM frames → `AudioTrack`. Controlled from the phone or the Windows panel, always in sync.
- **13 UI languages** — follows the system language, falls back to English (see [Supported languages](#supported-languages)).

## Screenshot

<img src="artifacts/windows/loc_en.png" width="360" alt="MicBridge Windows tray panel with MicBridge Virtual Microphone, Virtual camera status and Updates block">

The Windows tray panel in English (screenshots are from v2.0.0 and do not yet show the 2.1.0 **Start with Windows** row; the new row and translations are covered by unit tests). The panel is available in 12 more languages; screenshots are in `artifacts/windows/loc_<code>.png`.

## Download and requirements

Grab the files from [Releases](https://github.com/ghzcool/MicBridge/releases/latest) (or build from source).

| Component | File | Requirements |
|---|---|---|
| Windows x64 | `MicBridge-2.1.0-windows-x64.zip` (full package) or individual `MicBridge.exe` + `MicBridge.Setup.exe` | Windows 10/11 x64 for audio and autostart; **Windows 11 build 22000+ and camera access enabled** for the virtual camera; administrator rights once for the driver and camera media source |
| Android | `MicBridge-2.1.0-android.apk` (debug-signed, sideload) | Android 8.0 (API 26) or newer |

`SHA256SUMS.txt` lists SHA-256 hashes for all assets. The phone and PC must be on the same local network; inbound TCP port `47800` (configurable in the Windows panel, 1024–65535) and the video port `port + 1` (default `47801`) must be reachable from the phone.

### Windows notes

1. Extract the ZIP. Run **`MicBridge.Setup.exe` 2.1.0** once and confirm UAC. Click **Install**: it verifies the embedded driver package (SHA-256 and Microsoft signature), installs it, creates `ROOT\VirtualAudioDriver`, waits for the audio endpoints and makes sure the virtual microphone is **not** left as the default playback device (a physical device such as speakers/TV is restored). It also copies `MicBridge.VCam.Source.dll` to `%ProgramFiles%\MicBridge\VirtualCamera\` and registers its COM class (`HKLM\Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32`, `ThreadingModel=Both`); a camera registration problem is a warning and does not break audio.
2. Run **`MicBridge.exe`**. Allow access to **private networks** in the Windows Firewall prompt. The virtual camera appears only after a phone connects (when the audio session is established) and is removed when the phone disconnects, the server stops or the app exits; it requires Windows 11 build 22000+.
3. The panel shows **MicBridge Virtual Microphone** and `Microphone Array (Unitra Virtual Audio Cable)`, the **Virtual camera** line (`Waiting for phone` / `Video from phone` / `Unavailable (run MicBridge.Setup.exe)` / `Not supported on Windows`), and the **Start with Windows** toggle.
4. **Camera access in Windows:** enable Settings → Privacy & security → Camera → **Camera access** (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam = Allow`). If access is denied, starting the virtual camera returns `0x80070005` (`E_ACCESSDENIED`) and the panel shows it as unavailable while audio still works.
5. **Virtual camera:** connect the phone; while it is not streaming, the camera shows the dark placeholder with `MicBridge Virtual Camera` / `Waiting for phone...`. Start the camera on the phone, then choose **MicBridge Virtual Camera** in Zoom, Discord, OBS, your browser or Windows Camera (Windows may list it as `MicBridge Virtual Camera (Windows Virtual Camera)`). DirectShow tools may list the device but cannot capture from it; capture uses Media Foundation/WinRT. Diagnostics: `MicBridge.exe --vcam-status` (temporary create-check-remove diagnostic; exit 0 when available) and `MicBridge.Setup.exe --status --json` (fields `virtualCameraDllPresent`, `virtualCameraDllPath`, `virtualCameraDllValid`, `virtualCameraComRegistered`, `virtualCameraClsid`, `virtualCameraStatus`, `virtualCameraWarning`).
6. **Autostart:** enable **Start with Windows** in the tray panel (or run `MicBridge.exe --autostart on`). `--autostart-status` prints `Autostart: enabled|disabled` and `Command: ...`. The setting is stored in `%APPDATA%\MicBridge\settings.json` as `startWithWindows` (default `false`) and applied to the current user's HKCU Run key; uninstalling removes the value.
7. **Updates:** the tray panel has an **Updates** block; it auto-checks in the background and has a **Check for updates** button. When a newer release exists, click **Install** — the app downloads `MicBridge.exe` and `MicBridge.Setup.exe`, verifies SHA-256, exits, replaces the files via a helper script and restarts. If the program folder is not writable, it shows an error with an **Open release** action. If a release changes the driver, release notes will ask you to run `MicBridge.Setup.exe` after updating. CLI diagnostic: `MicBridge.exe --check-updates`.

- **Bundled driver provenance:** [Unitra.Mic.Driver v0.1.0](https://github.com/unitra-ai/Unitra.Mic.Driver/releases/tag/v0.1.0), MIT license, redistributed unmodified. `VirtualAudioDriver.sys` and its catalog are signed by **Microsoft Windows Hardware Compatibility Publisher** (verified with `signtool verify /kp`); pinned SHA-256 hashes are in `third_party/unitra-mic-driver/v0.1.0/SOURCE.md`.
- The driver is third-party kernel code, not a MicBridge-authored driver. Windows lists the endpoints as `Unitra Virtual Audio Cable`; MicBridge shows the microphone as **MicBridge Virtual Microphone** in its own panel. A branded MicBridge driver requires Microsoft attestation signing and is on the roadmap.
- The camera media source is a user-mode Media Foundation virtual camera (no kernel driver or attestation needed); its source and MIT/third-party notices are in `vcam/`.
- If another driver already owns hardware ID `ROOT\VirtualAudioDriver`, `MicBridge.Setup.exe` detects the conflict (exit code 20) and changes nothing. Uninstalling removes the device, endpoints and OEM package, unregisters/removes the camera DLL and its CLSID key, and clears the `MicBridge` autostart value; it waits up to 10 s for the audio endpoints/device to disappear before final verification. A `VirtualAudioDriver` service entry may remain until reboot and does not block reinstall. A problematic existing Unitra device (not started or non-zero problem code) is removed and recreated by the installer.

### Android notes

- On first connect allow microphone access and (on Android 13+) notification access; camera permission is requested when scanning a QR code and when opening the **Camera** screen (or enabling the camera there).
- **Camera (2.1.0):** the **Camera** row on the connected screen opens the **Camera** screen (inactive with "Camera is not supported by the server" on an older Windows server). Grant `CAMERA`, tap **Turn on camera**; the front camera is selected by default, and the CameraX preview/analysis uses `ROTATION_0` plus `rotationDegrees` compensation. Use the two compact buttons above the main button to **switch cameras** (front ↔ back) and **rotate** 0° → 90° → 180° → 270° → 0°; the rotation button shows the current angle. Switching rebinds CameraX without dropping the MBV1 video/audio session. If the selected camera is missing or fails, the screen shows "Camera is unavailable on this device" and you can switch back and retry. Leaving the screen, pressing Back, backgrounding the app or locking the screen stops the camera and video, while the microphone/PC-sound session keeps running in the foreground service.
- **Updates:** the connection screen has an update card (auto-check once + **Check for updates**). **Download and install** fetches the APK, verifies SHA-256 and opens the system installer. If "install unknown apps" is not allowed for MicBridge, the app opens the corresponding system setting and retries when you return. Updates are not installed during an active session.
- The APK is debug-signed for sideloading; it is not distributed through Google Play.

## Quick start

1. On Windows run **`MicBridge.Setup.exe` 2.1.0** once (UAC → Install), enable Windows camera access, then start **`MicBridge.exe`** and allow private networks in the firewall.
2. Ensure the LAN IP address of your PC is selected in the panel (for example `192.168.1.35`); the default audio port is `47800` (video `47801`).
3. Install and open **MicBridge 2.1.0** on your Android phone.
4. Tap **Scan QR code** and point the camera at the QR code in the panel (or type IP/port); tap **Connect** and allow microphone access (and notifications). Only after connecting does `MicBridge Virtual Camera` appear on the PC.
5. In Discord, OBS, Zoom, your game or another Windows app, choose **`Microphone Array (Unitra Virtual Audio Cable)`** as the input device. Fallback on PCs without the bundled driver: `Microphone (Steam Streaming Microphone)` or `CABLE Output (VB-Audio Virtual Cable)`.
6. Hold **Push-to-talk** while speaking, or switch to **Microphone** and tap the big button. Switch to **PC sound** (or use **Phone speaker** in the panel) to hear PC audio on the phone — with no digital echo of your microphone.
7. For video: on the phone open **Camera**, allow camera access and tap **Turn on camera**; switch front/back or rotate if needed. In your Windows app choose **`MicBridge Virtual Camera`**; expect the `Waiting for phone...` placeholder whenever video is not streaming, and the device disappears when you disconnect.
8. Autostart: toggle **Start with Windows** in the tray panel (or run `MicBridge.exe --autostart on`).
9. Updates: use the **Updates** block in the Windows panel or the update card on the Android connection screen. Updating from 2.0.0 to 2.1.0 replaces the executables; no manual Setup is needed for the already-registered camera (running `MicBridge.Setup.exe` 2.1.0 once is recommended for the uninstall/reinstall fixes and autostart cleanup). Updating from 1.3.0 to 2.1.0 still needs running the new `MicBridge.Setup.exe` 2.0.0+ once to register the camera.
10. Quit the Windows app with **Exit** in the tray panel. Remove the virtual microphone and camera via `MicBridge.Setup.exe` → **Uninstall** (or `--uninstall --silent`), which also clears the autostart value.

## Selecting the microphone and camera in Windows apps

Select **`Microphone Array (Unitra Virtual Audio Cable)`** — this is the MicBridge Virtual Microphone (some apps show it as `Unitra Virtual Audio Cable`). You can also set it as the default input device in Windows Settings → System → Sound → Input. For video select **`MicBridge Virtual Camera`** (some apps show `MicBridge Virtual Camera (Windows Virtual Camera)`) while `MicBridge.exe` is running **and the phone is connected**; refresh the device list after connecting. The Windows app log (`%LOCALAPPDATA%\MicBridge\logs\micbridge.log`) records the selected backend, default-playback guard actions, video/camera lifecycle events, autostart changes and every real microphone on/off transition; the installer log is `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log`.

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
- **Updating from 2.0.0 to 2.1.0:** the in-app update replaces `MicBridge.exe` and copies the new `MicBridge.Setup.exe`; the already-registered camera keeps working, so no manual Setup is required for it. Running `MicBridge.Setup.exe` 2.1.0 once is recommended for the uninstall/reinstall fixes and autostart cleanup. On first start with `startWithWindows=false` (the default), the stale `MicBridge` HKCU Run value is removed until the toggle is enabled.
- **Updating from 1.3.0 to 2.1.0:** run the new **`MicBridge.Setup.exe` 2.0.0+** once (UAC → Install) after updating to register the camera media source, then restart `MicBridge.exe` (or reconnect the phone); until then the panel shows the camera as unavailable while audio and PC sound work.
- The live Windows self-update (2.0.0 → 2.1.0, and 1.3.0 → 2.1.0) has not been exercised yet; the updater logic is covered by 57 unit tests with a substituted HTTP handler, and `--check-updates` works against the real API.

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

- **Windows app:** 113 keys in 13 built-in dictionaries (including the Virtual camera line, 9 `video.*` messages and `autostart.title` "Start with Windows"); language from `CultureInfo.CurrentUICulture` (e.g. `de-AT` → `de`, unknown → `en`); diagnostic override `MICBRIDGE_LANG=<code>`.
- **Android app:** 174 keys in 14 resource files (including 28 camera/video keys: switch/rotate buttons, rotation label and the generalized camera-unavailable message); `zh-Hant` maps to English rather than Simplified Chinese.
- **Installer:** English and Russian (including camera status/warning strings and autostart cleanup messages), chosen from the system language, fallback English (`MICBRIDGE_LANG=en|ru`).
- No in-app language picker yet.

## How it works

```
Android phone                                      Windows PC
┌────────────────────────────────────┐  TCP :47800  ┌─────────────────────────────────────────┐
│ Compose UI: Connect / QR / Connected│              │ MicBridge.exe - tray app (WinForms)      │
│  + Camera screen (front/back, rotate)│ ─ HELLO ───► │ TCP server, one client at a time        │
│ MicBridgeController (app-scoped)    │ ◄ HELLO_ACK ─│ DefaultPlaybackGuard (physical output)   │
│ MicBridgeService (foreground)       │ ─ AUDIO ───► │ VirtualMicBackend:                       │
│ AudioRecord 48 kHz mono PCM16       │ ─ STATE ───► │  1. MicBridge Virtual Microphone         │
│ PcAudioPlayer (AudioTrack 48 kHz)   │ ◄ PC_AUDIO ── │  2. Steam Streaming Microphone (fallback)│
│ CameraX Preview + ImageAnalysis     │ ─ SPEAKER ──► │  3. VB-Audio Virtual Cable (fallback)    │
│ single-pass rotated NV21 + JPEG q65 │ ◄ STATUS ──── │ PcAudioCapture: WASAPI loopback of a     │
│ ~30 fps target, VideoSession MBV1   │ ◄ PING/PONG ─ │  physical playback device                │
│ (TCP :47801)                        │              │ VideoServer (MBV1, TCP :47801)           │
│ UpdateManager (APK + SHA-256)       │              │  (-) reused GDI+ decode session          │
└────────────────────────────────────┘              │  (-) pipeline throttle 30 ms + keepalive │
        │ MBV1 HELLO/ACK/FRAME/BYE                   │  (-) shared memory Global\MicBridge.VCam.Frame
        └───────────────────────────────────────────►│ VirtualCameraCoordinator                 │
                                                     │  (creates camera only after phone connect)
                                                     │  (-) VirtualCameraHost (MFCreateVirtualCamera)
                                                     │  (-) MicBridge.VCam.Source.dll in        │
                                                     │      FrameServer → RGB32/NV12 1280x720   │
                                                     │ AutostartManager (HKCU Run per-user)     │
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
- **Virtual camera transport:** audio `HELLO` negotiates `"video"` (`features:["pcAudio","video"]`); `HELLO_ACK` returns `"video"` and `"videoPort": audioPort + 1` (default `47801`). The video socket accepts one client and only while an audio session is established (`busy` / `not_connected` / `unsupported_video` otherwise). MBV1 uses a 16-byte header (`MBV1`, type, flags, reserved, seq, length ≤ 4 000 000); types 1 `HELLO`, 2 `ACK`, 3 `FRAME`, 5 `PING`, 6 `PONG`, 7 `ERROR`, 8 `BYE`. Each `FRAME` payload is a 16-byte frame header (`PtsMs` u64, `Width`/`Height` u16 in 16..1920, `JpegLength` u32 in 100..3 000 000) followed by a baseline JPEG. Frame sizes can be 1280×720 or 720×1280 after rotation. Full specification: [`docs/protocol.md`](docs/protocol.md) section 8 and [`docs/webcam.md`](docs/webcam.md).
- **Video pipeline:** the Windows `VideoServer` decodes JPEG with a reused GDI+ (`System.Drawing`) session (one `Bitmap` 1280×720 + `Graphics`; 1:1 `NearestNeighbor` for exact 1280×720, `Bilinear` + `#15171C` letterbox otherwise, ~3.6/6.5 ms per frame) and publishes BGRA32 1280×720 to the shared section `Global\MicBridge.VCam.Frame` (4096-byte header, three BGRA32 slots of 3 686 400 bytes each, total 11 063 296 bytes, seqlock, heartbeat 1000 ms) at most every 30 ms. **Keepalive:** once a video session is active and has decoded a first frame, if no new frame arrives for >200 ms the last BGRA frame is republished with an updated heartbeat/sequence/generation (keeping the frame timestamp) up to ~5 times/s; keepalive stops immediately on `BYE`/error/disconnect/server stop, never starts before the first frame, and never leaks an old frame into a new session. The NativeAOT COM media source `MicBridge.VCam.Source.dll` runs inside FrameServer, reads the latest frame, converts BGRA32 to RGB32/NV12 on the CPU and exposes `MicBridge Virtual Camera`; stale/missing frames are replaced by the placeholder.
- **Camera lifetime (2.1.0):** `VirtualCameraCoordinator` starts `VirtualCameraHost` in the background only when `ClientChanged` reports a connected client (after `HELLO_ACK`), and stops/removes it on disconnect, server stop/restart and app exit. Before the phone connects the camera is absent from Windows; rapid connect/disconnect/connect sequences collapse to the latest desired state, and startup errors never break audio. `--vcam-status` remains a temporary create-check-remove diagnostic.
- **Android orientation, rotation and 30 fps target:** CameraX Preview/ImageAnalysis use `setTargetRotation(Surface.ROTATION_0)`; `VideoFrameAnalyzer` throttles to 33 ms (~30 fps, `VIDEO_FPS = 30`), rotates by `(imageInfo.rotationDegrees + manualRotation) % 360` (manual 0/90/180/270° via a thread-safe `AtomicInteger` + `rotationProvider`) and calls single-pass `YuvConverter.convertRotated` into a reused NV21 buffer (Y/U/V read with rowStride/pixelStride, written directly at rotated coordinates; `Nv21Rotator` remains for tests/reference), then encodes JPEG quality 65 into a reused stream. Defensive fallback to an unrotated frame/Bitmap rotation and `FrameSizing` for >1920 limits are logged with tag `MicBridge`. The front camera is the default; switching to the back camera (or back) rebinds CameraX without dropping MBV1 video or audio.
- **Autostart:** `AutostartManager` writes/removes the `MicBridge` string value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` with the quoted full path to `MicBridge.exe`; `AppSettings.StartWithWindows` (`startWithWindows` in `%APPDATA%\MicBridge\settings.json`, default `false`) is synced at app startup; errors are logged and rolled back without crashing.
- **Heartbeat:** `PING` every 2 seconds on both audio and video sockets; idle sessions close after 6 seconds without a client frame; clients answer `PONG`.
- **Compatibility:** 1.0.0 clients (no `features`) receive no frames 9–11; 1.1.0–1.3.0 apps interoperate with Windows 2.x for audio and PC sound. 1.3.0 Android lacks the camera screen and does not request `video`; 2.0.0 and 2.1.0 Android/Windows clients interoperate over the unchanged MBV1 format (2.1.0 adds manual rotation/back-camera frames of 720×1280 or 1280×720). A client against an older Windows server without `video`/`videoPort` has the Camera row disabled with "Camera is not supported by the server".

## Build from source

Prerequisites: Windows 10/11 x64 with PowerShell, .NET SDK 8 (Windows app and installer), **.NET SDK 10** (camera media source, NativeAOT); for Android — JDK 17+ (tested JDK 21), Android SDK platform `android-35`, build-tools `35.0.0`, Gradle 8.9.

```powershell
# Camera media source (unchanged in 2.1.0): .NET 10 NativeAOT + unit/COM smoke tests (RGB32/NV12) + dist\vcam\MicBridge.VCam.Source.dll
powershell -ExecutionPolicy Bypass -File scripts\build-vcam.ps1

# Windows app: 471 unit tests + self-contained dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Installer: 190 unit tests + dist\windows\MicBridge.Setup.exe (requires built camera DLL; embeds it)
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1

# Android app: 141 unit tests + dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Verify Android localization resource completeness (174 keys x 14 files)
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

- `build-vcam.ps1` searches .NET SDK 10 in `DOTNET10_DOTNET`, `%USERPROFILE%\dotnet10\dotnet.exe`, then a temporary SDK copy (copying it to `%USERPROFILE%\dotnet10` if needed). `build-windows.ps1` and `build-installer.ps1` search .NET SDK 8 in `DOTNET8_DOTNET`, `PATH`, `C:\Program Files\dotnet\dotnet.exe`, then a local portable SDK. Close any running `dist\windows\MicBridge.exe` before republishing it (or use `-OutDir` for the Windows build).
- `build-installer.ps1` checks `dist\vcam\MicBridge.VCam.Source.dll` and its SHA-256 (`536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`) before building and writes only `MicBridge.Setup.exe`. The media source tests are `UNIT_RESULT=PASS`, `AOT_COM_RESULT=PASS` for RGB32 and NV12.
- `build-android.ps1` uses `C:\Android\jdk21`, `C:\Android\Sdk`, `C:\Android\gradle-8.9`; adjust for another machine or run Gradle directly.
- Never modify files in `third_party/unitra-mic-driver/v0.1.0/` — any change invalidates the Microsoft signature.
- **Release asset contract:** every release must include `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk` and `SHA256SUMS.txt` (see [`docs/updates.md`](docs/updates.md)).

## Verification status (v2.1.0)

- **Windows app:** 471/471 unit tests (including `DefaultPlaybackGuardTests` 36, `UpdateTests` 57, `VideoProtocolTests` 24, `JpegAndSharedFrameTests` 7, `VideoFramePipelineTests` 6, `VirtualCameraHostTests` 12, `VirtualCameraCoordinatorTests` 12, `AutostartTests` 10, `LocalizationTests` 82 for 113 keys × 13). Mock MBV1 video harness 9/9 (handshake errors, audio ACK with `features:["pcAudio","video"]` and `videoPort`, JPEG decode, shared-memory publish BGRA32 1280×720, audio/video session coupling) and keepalive/30 fps harness 14/14 (30 FRAME in 990 ms → 30 published, 30.3 fps; 1.3 s pause → fresh heartbeat and byte-identical frame; keepalive stops after `BYE`; stats 32/32/32, 0 errors). Real microphone E2E through the bundled driver 15/15; PC-sound E2E 25/25; capture-error scenario 6/6. `--check-updates` against the real GitHub API reports up to date for 2.1.0 (last published release is v2.0.0). `--version` → `MicBridge 2.1.0`. Decoder benchmark: ~3.6 ms/frame at 1280×720 and ~6.5 ms/frame at 720×1280. No-feedback echo protection was verified 8/8 in three scenarios on 1.3.0; the guard code is unchanged and the scenario was not rerun. Tray panel/UI/localization screenshots and the 15/15 UI / 7/7 panel / 13/13 localization runs remain from v2.0.0 (GUI automation is not used in 2.1.0).
- **Live camera lifecycle and keepalive (Windows 11 Enterprise 22000 x64, `artifacts/vcam/live_result.json`):** before the phone connects WinRT video `DeviceInformation` = 0 and `MediaFrameSourceGroup` = 0; after a mock MBV1 sender connects (audio 47830 + video 47831, 1280×720 JPEG) there is 1 device `MicBridge Virtual Camera (Windows Virtual Camera)` and the frame reaches WinRT `MediaCapture` (`live21_frame.png`, SHA-256 `8E51EB16…`); after disconnect there are 0 devices again. With a 2000 ms pause in the 30 fps mock stream, the frame on the camera stays live (`live21b_pause.png`, same SHA-256, not the placeholder) with 9 keepalive publishes and no placeholder flash. `MicBridge.exe --vcam-status` → `Available, 0x00000000` (exit 0), and the camera is removed after exit. Windows camera access must be enabled (`ConsentStore\webcam = Allow`; `Deny` returns `0x80070005`).
- **Autostart:** live CLI cycle with an isolated `MICBRIDGE_SETTINGS_DIR`: `--autostart-status` → `Autostart: disabled`, `Command: (none)`; `--autostart on` → `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\MicBridge = "C:\fun\btmic\dist\windows\MicBridge.exe"`, `startWithWindows:true`; `--autostart off` → value removed, `startWithWindows:false`. The isolated run did not change user settings; the user enabled autostart in the normal profile (`startWithWindows:true`, Run value pointing to `dist\windows\MicBridge.exe`). Actual launch after logoff/logon and the panel toggle were not exercised live.
- **Camera media source:** unchanged in 2.1.0 (v2.0.0.0, 4 344 832 bytes, SHA-256 `536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89`); shared-memory unit tests and COM smoke tests PASS for RGB32 and NV12; depends only on system libraries. Shared memory layout: 4096-byte header + 3 slots × 3 686 400 bytes = 11 063 296 bytes.
- **Installer:** 190/190 unit tests (including 22 virtual-camera tests, 6 autostart-cleanup tests on a fake registry, 32 endpoint-settle/repair-policy tests). Live with UAC on Windows 11 22000 x64 (`install_cycle_21b.log`): `--uninstall --silent` → exit 0, `MicBridge` HKCU Run value removed, camera DLL and CLSID key removed; immediately `--install --silent` → exit 0, DLL/CLSID restored, autostart not recreated; `--status --json` → exit 0, `installed:true`, device `ROOT\VIRTUALAUDIODRIVER\0000` with `deviceProblem:0`, both Unitra endpoints active, `virtualCameraStatus:"Installed"`; default playback restored to `Mi TV (NVIDIA High Definition Audio)` (guard `SwitchToPrevious`, verified); audio E2E after reinstall 15/15 (`e2e_unitra_2.1.0_result.json`).
- **Android app:** 141/141 unit tests (`ProtocolTest` 26, `QrParserTest` 17, `LocalizationTest` 15, `PcSpeakerStateTest` 16, `UpdateModelsTest` 19, `VideoProtocolTest` 14, `VideoStateTest` 6, `YuvConverterTest` 5, `YuvConverterRotatedTest` 6, `Nv21RotatorTest` 10, `FrameSizingTest` 7); localization check 174 keys × 14 files OK; APK 19 464 946 bytes, SHA-256 `9C38283333E8EF7391571A69723DD6ABD740C90A7BE8359D7AF5A914D38775D9`, versionCode 5 / versionName 2.1.0 with `CAMERA`, `REQUEST_INSTALL_PACKAGES` and `FileProvider`. 30 fps target (`VIDEO_FPS = 30`), single-pass `YuvConverter.convertRotated`, JPEG q65.
- **Not yet verified:** a physical Android phone after the 30 fps/single-pass optimization (actual frame rate, preview/analysis, `rotationDegrees` and manual 0°–270° rotation, front/back camera switching, YUV→NV21→JPEG, MBV1 over Wi-Fi, end-to-end video into `MicBridge Virtual Camera`, APK update flow, background/permission behavior; the user is testing on a real phone); the live Windows self-update from 2.0.0 to 2.1.0; visual tray panel with the autostart toggle and regenerated screenshots; Windows autostart after logoff/logon; manual GUI checks; Windows 10 (camera unavailable, audio works); other Windows 11 builds. The Android emulator was not used.

See [`docs/testing.md`](docs/testing.md) and `artifacts/` for evidence.

## Project structure

```
AGENTS.md                 mandatory documentation rules for AI agents working on the project
README.md                 this file (English)
docs/                     developer and user documentation (Russian)
  README.md               documentation index and current state
  architecture.md         components, data flow, virtual microphone, echo guard, virtual camera lifecycle, autostart, updates
  protocol.md             MicBridge v1 protocol, pcAudio extension, MBV1 video protocol and QR format
  webcam.md               virtual webcam: media source, shared memory, video protocol, Android camera (rotation/switch), installer
  virtual-microphone.md   bundled signed driver, installer, default-playback guard, endpoint settle/repair, own-driver plan
  updates.md              GitHub Releases update contract (Windows and Android)
  windows.md              Windows app internals, autostart, camera coordinator, localization, build, tests
  android.md              Android app internals, Camera screen (rotation/switch), foreground service, updater, tests
  localization.md         supported languages, fallback rules, translation guidelines
  testing.md              build commands, test matrix, latest results, limitations
  roadmap.md              current state and plans (own signed driver, camera background/quality, security)
  user-guide.md           end-user guide (Russian)
windows/                  .NET 8 WinForms tray app + xUnit tests
  MicBridge.Windows/Core/AutostartManager.cs       per-user HKCU Run autostart
  MicBridge.Windows/Core/Video/VirtualCameraCoordinator.cs  camera lifecycle tied to phone connection
  MicBridge.Windows/Core/Video/VideoFramePipeline.cs  keepalive, 30 ms publish throttle, session stats
  MicBridge.Windows/Core/Video/JpegFrameDecoder.cs    reused Bitmap/Graphics decode session
vcam/                     .NET 10 NativeAOT media source (MicBridge.VCam.Source.dll) + COM smoke tests + licenses
installer/                .NET 8 WinForms/CLI installer for UnitraMic, camera COM registration, autostart cleanup + tests
third_party/unitra-mic-driver/v0.1.0/  unmodified MIT-licensed, Microsoft-signed driver package + licenses
android/                  Kotlin / Jetpack Compose app
  app/src/main/java/com/micbridge/app/video/YuvConverter.kt  single-pass rotated YUV_420_888 -> NV21
  app/src/main/java/com/micbridge/app/video/VideoFrameAnalyzer.kt  ~30 fps, JPEG q65, fallbacks
scripts/                  build-vcam.ps1, build-windows.ps1, build-installer.ps1, build-android.ps1, verify-android-localization.ps1
artifacts/                screenshots, logs, WAV/PNG files, live camera/autostart logs, mock harnesses and sources
dist/                     local build output (not tracked; released binaries are on GitHub Releases)
```

## Roadmap

- **Virtual camera next:** background camera on Android via a `camera`-type foreground service; camera/resolution/FPS selection; lower-bandwidth codec or hardware encoding; optional permanent camera lifetime (System/CurrentUser) only if explicitly chosen; multiple video clients; validation on Windows 10 (currently unavailable) and more Windows 11 builds.
- **Own branded MicBridge driver with Microsoft attestation signing:** replace the bundled UnitraMic kernel driver with `MicBridge Virtual Audio Device` once an EV code-signing certificate and Microsoft Partner Center hardware-dev attestation are available.
- Choosing the virtual microphone and PC-sound playback device, level meters, Opus compression for weak Wi-Fi, auto-connect to the last PC, in-app language picker; Android OEM battery-optimization robustness; optional pairing token/PIN and channel encryption.

See [`docs/roadmap.md`](docs/roadmap.md) for details (Russian).

## Known limitations

- **Camera lifecycle and requirements:** the virtual camera needs Windows 11 build 22000+ and enabled Windows camera access; it exists only while `MicBridge.exe` is running **and a phone is connected**, accepts one video client during an active audio session, and disappears on disconnect/exit. Video is front or back camera, MJPEG (JPEG q65) with a ~30 fps target and manual 0°–270° rotation, and no camera audio or hardware H.264; frames of 1280×720 or 720×1280 are letterboxed into 1280×720. Once the first frame arrives, keepalive republishes it during pauses so the placeholder does not flicker. The Android camera works only on the Camera screen in the foreground and stops when the app is backgrounded or the screen is locked. DirectShow capture is not supported (use Media Foundation/WinRT apps). Actual fps on a physical phone has not been measured yet.
- **The bundled kernel driver is third-party code:** UnitraMic v0.1.0 (Unitra), MIT-licensed, Microsoft-signed. Windows lists the endpoints as `Unitra Virtual Audio Cable`; a MicBridge-branded own driver requires Microsoft attestation signing. The hardware ID `ROOT\VirtualAudioDriver` conflicts with another open-source test-signed virtual audio driver; the installer refuses to touch an existing foreign device.
- **One-time administrator action is required** to install or repair the virtual microphone and to register the camera media source (`MicBridge.Setup.exe`, UAC). The tray app cannot install a kernel driver or register the COM server without elevation.
- **Autostart:** per-user only (HKCU Run, no elevation, no system service/task); the actual launch after Windows sign-in and the tray toggle were not exercised live. On upgrade from 2.0.0, a stale `MicBridge` value is removed at startup while `startWithWindows` is false. In the test profile the user enabled it (`startWithWindows:true`, Run value pointing to `dist\windows\MicBridge.exe`).
- **Updater:** in-app updates replace `MicBridge.exe`/`MicBridge.Setup.exe` (Windows) or the APK (Android), but the driver and camera COM registration are not updated silently. Updating from 1.3.0 to 2.1.0 requires running `MicBridge.Setup.exe` 2.0.0+ once for the camera; updating from 2.0.0 to 2.1.0 does not require Setup for the camera. Android updates require allowing "install unknown apps" for MicBridge. The live Windows self-replacement and the Android installer/update flow still need real-world verification.
- No authentication or encryption: anyone who can reach TCP ports 47800/47801 on your PC while the server is running can occupy the single client slot, send audio to the virtual microphone, enable PC → phone audio or publish video to the virtual camera. Use only on a trusted local network.
- One connected phone and one video client at a time.
- PC → phone audio captures a physical default playback device; there is no device picker yet, and extra buffers make it unsuitable for lip-synced video monitoring. Digital microphone echo is fixed, but acoustic feedback through the phone speaker is still possible — use headphones or enable only one mode.
- The Android app is debug-signed for sideloading only. Background operation depends on the foreground service and may be restricted by aggressive OEM battery management. The phone's system microphone indicator stays on for the whole session because `AudioRecord` runs continuously.
- The real-phone round trip with Android 2.1.0 and Windows 2.1.0 (including camera rotation/switching and video) still needs verification.

## Documentation

Developer and user documentation lives in [`docs/`](docs/README.md) and is currently written in Russian. Key documents: [`docs/webcam.md`](docs/webcam.md), [`docs/updates.md`](docs/updates.md), [`docs/virtual-microphone.md`](docs/virtual-microphone.md), [`docs/protocol.md`](docs/protocol.md), [`docs/testing.md`](docs/testing.md). Rules for AI agents are in [`AGENTS.md`](AGENTS.md).

## License

No license has been specified for MicBridge itself yet. The bundled UnitraMic driver is distributed under the MIT License; its license and third-party notices are included in the release archive and in `third_party/unitra-mic-driver/v0.1.0/`. The virtual camera media source is derived from MIT-licensed projects; its license and third-party notices are in `vcam/LICENSE` and `vcam/THIRD_PARTY_NOTICES.md`, and are included in the Windows release archive and installer.
