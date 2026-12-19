# MicBridge

**Turn your Android phone into a wireless microphone for your Windows PC — and optionally a wireless speaker for it — over your local network.**

MicBridge is a pair of apps working together: a lightweight Windows tray application and an Android app. The phone captures microphone audio, streams it over TCP to your PC, and the Windows app feeds it into a virtual microphone that Discord, Zoom, OBS, Telegram, games and any other Windows application can use. In version 1.1 the direction can also be reversed: your PC's system sound can be played on the phone, so the phone doubles as wireless headphones or a speaker.

[**Download the latest release (v1.1.0)**](https://github.com/ghzcool/MicBridge/releases/latest)

## Features

- **Windows tray app** — no main window; click the tray icon (or run `MicBridge.exe --show`) to open a compact panel with:
  - server on/off switch;
  - phone connection and microphone status, input level;
  - **Phone speaker** switch ("sound to phone") with live transfer status;
  - virtual microphone backend status;
  - LAN IP selector, editable port, `IP:port` with Copy;
  - a QR code for instant pairing;
  - Exit button.
- **Android app** — connect by scanning the Windows QR code with the camera or by entering IP and port manually.
- **Three swipeable pages** on the phone (swipe left/right or tap a tab):
  - **Push-to-talk** — hold the big round button to talk, release to mute. Horizontal page swipes are disabled while the button is held, so a moving finger cannot cancel PTT;
  - **Microphone** — tap once to turn the microphone on, tap again to turn it off, no need to hold the button;
  - **PC sound** — tap to play or stop the PC's system sound on the phone.
- **Background operation on Android** — the session lives in an app-scoped controller and a foreground service with an ongoing notification and a Disconnect action. Home, app switching, screen off or swiping the task away no longer drops the microphone or PC sound. Explicit Disconnect, Back on the connected screen, the notification action, or a connection error ends the session cleanly.
- **Reverse audio (PC → phone)** — optional, off by default. Windows captures the default playback device with WASAPI loopback and streams 20 ms PCM frames to the phone, which plays them through `AudioTrack`. Controlled from the phone page or from the Windows panel; either side stays in sync.
- **Virtual microphone** — audio from the phone is played into an existing virtual audio loopback pair: **Steam Streaming Microphone** (primary) or **VB-Audio Virtual Cable** (fallback).
- **Uncompressed low-latency audio** — PCM 16-bit mono, 48 kHz, 20 ms frames in both directions over one TCP port (default `47800`).
- **13 UI languages** — follows the system language, falls back to English (see [Supported languages](#supported-languages)).

## Screenshot

<img src="artifacts/windows/loc_en.png" width="360" alt="MicBridge Windows tray panel (English)">

The Windows tray panel in English. The same panel is available in 12 more languages; screenshots for every language are in `artifacts/windows/loc_<code>.png`.

## Download and requirements

Grab the files from [Releases](https://github.com/ghzcool/MicBridge/releases/latest) (or build from source).

| Component | File | Requirements |
|---|---|---|
| Windows x64 | `MicBridge-1.1.0-windows-x64.zip` (contains self-contained single-file `MicBridge.exe` and `README.txt`) | Windows 10/11 x64; Steam Streaming Microphone (installed with Steam) or VB-Audio Virtual Cable |
| Android | `MicBridge-1.1.0-android.apk` (debug-signed, sideload) | Android 8.0 (API 26) or newer |

### Windows notes

- A virtual audio loopback device is required:
  - **Steam Streaming Microphone** (primary): the pair `Speakers (Steam Streaming Microphone)` → `Microphone (Steam Streaming Microphone)` is used.
  - **VB-Audio Virtual Cable** (fallback): `CABLE Input` → `CABLE Output`, if installed.
- On the first run allow MicBridge access to **private networks** in the Windows Firewall prompt.
- When the server starts, MicBridge unmutes the devices of the selected virtual microphone pair and sets their volume to `0 dB`, so the virtual microphone actually passes audio. Other audio devices are not changed.
- MicBridge cannot install a kernel audio driver by itself; it uses the signed virtual audio driver already installed on the PC. If neither pair is present, the panel shows a clear error and the server does not start.
- **PC → phone audio** captures the current default playback device (multimedia role). The device is selected at the moment "Phone speaker" is switched on.

### Android notes

- On first connect allow microphone access and (on Android 13+) notification access. Notification permission is optional for the connection itself, but without it the foreground-service notification is hidden. Camera permission is requested when you tap **Scan QR code**.
- The APK is debug-signed for sideloading; it is not distributed through Google Play.

### Network

- The phone and the PC must be on the same local network (Wi-Fi/LAN, or another network that routes between them, such as Tailscale).
- Inbound TCP port **47800** (configurable in the Windows panel, 1024–65535) must be reachable from the phone.
- No internet connection or cloud account is required. Traffic is unencrypted and has no authentication in 1.1.0 (see [Known limitations](#known-limitations)).

## Quick start

1. Start **`MicBridge.exe`** on Windows. A microphone icon appears in the notification area (system tray). Allow access to private networks when Windows Firewall asks.
2. Ensure the LAN IP address of your PC is selected in the panel (for example `192.168.1.35`); the default port is `47800`. Click the tray icon to open the panel if it is not visible.
3. Install and open **MicBridge 1.1.0** on your Android phone.
4. Tap **Scan QR code**, allow camera access and point the camera at the QR code in the Windows panel. Alternatively, type the IP address and port shown in the panel.
5. Tap **Connect** and allow microphone access (and notifications on Android 13+).
6. In Discord, OBS, Zoom, your game or any other Windows app, choose **`Microphone (Steam Streaming Microphone)`** as the input device (or `CABLE Output (VB-Audio Virtual Cable)` if you use VB-Cable).
7. On the phone, hold **Push-to-talk** while speaking, or switch to the **Microphone** page and tap the big button to toggle the microphone on/off.
8. To listen to PC sound on the phone, switch to the **PC sound** page and tap the big button, or turn on **Phone speaker** in the Windows panel. Tap again to stop.
9. To quit the Windows app, open the tray panel and click **Exit** — closing the panel only hides it. On the phone use **Disconnect**, Back on the connected screen, or **Disconnect** in the notification.

## Selecting the microphone in Windows apps

Open the audio/video settings of your application and select **`Microphone (Steam Streaming Microphone)`** (or **`CABLE Output (VB-Audio Virtual Cable)`**). You can also set it as the default input device in Windows Settings → System → Sound → Input. To check that audio is flowing, open Windows Sound settings, select the virtual microphone and watch its input level while holding Push-to-talk. The Windows app log (`%LOCALAPPDATA%\MicBridge\logs\micbridge.log`) records every real microphone on/off transition.

## PC sound on your phone

- **Where to control it:** the **Phone speaker** switch in the Windows panel, or the **PC sound** page in the Android app. The server owns the state and confirms it to both sides; either control updates the other.
- **What is captured:** the PC's default playback device via WASAPI loopback — music, videos, calls, game audio. The audio format is converted to PCM16 mono 48 kHz; when the system is silent, zero-filled frames are sent so playback stays smooth.
- **On the phone:** played through `AudioTrack` at media volume on the default media output (speaker, wired or Bluetooth headphones). A small "PC sound on" chip in the header shows that playback is active while you are on other pages.
- **Independence and echo:** PC sound is independent of the microphone and keeps playing when you swipe pages or background the app. Using the phone microphone and PC sound at the same time may cause acoustic feedback — use headphones or enable only one of them.
- **Errors:** if loopback capture cannot start (no playback device, device failure), the PC sends an error, both UIs show a localized message and the mode switches off. On an older Windows app (1.0.0) the Android page shows that PC sound is not supported.

## Background operation on Android

When you tap Connect, MicBridge starts a microphone-type foreground service with an ongoing notification ("Connecting…" / "Connected: <PC name>") and a **Disconnect** action. Leaving the app, switching apps, turning the screen off or swiping the task from Recents does not stop the session. The notification is updated as the state changes. Pressing **Disconnect**, **Back** on the connected screen, the notification action, or a connection error stops the session and releases the microphone, audio track and socket. Some Android OEMs aggressively stop background services; if the session stops when the screen is off, disable battery optimization for MicBridge.

## Supported languages

The interface follows the **system language** automatically. If the system language is not supported, the app falls back to **English**.

| Language | Code | Language | Code |
|---|---|---|---|
| English (default / fallback) | `en` | Русский | `ru` |
| Español | `es` | Português (Brasil) | `pt` |
| Deutsch | `de` | Français | `fr` |
| Italiano | `it` | Türkçe | `tr` |
| 简体中文 | `zh` | 日本語 | `ja` |
| 한국어 | `ko` | हिन्दी | `hi` |
| Bahasa Indonesia | `id` | | |

- On **Android**, the language comes from the standard Android resource system (`values-<language>`), with English in the base `values` folder as the fallback. `zh-Hant` (Traditional Chinese) intentionally maps to English instead of Simplified Chinese. In 1.1.0 Android has 127 string keys in 14 resource files (base + 12 translations + `zh-Hant`).
- On **Windows**, the language is selected from `CultureInfo.CurrentUICulture` (for example `de-AT` → `de`, `pt-BR` → `pt`, unknown → `en`). For diagnostics you can override it with the environment variable `MICBRIDGE_LANG=<code>`, e.g. `set MICBRIDGE_LANG=de` before starting `MicBridge.exe`. Windows has 87 keys in 13 built-in dictionaries.
- There is no in-app language picker in 1.1.0; the system language is always used by default.

## How it works

```
Android phone                                      Windows PC
┌────────────────────────────────────┐  TCP :47800  ┌─────────────────────────────────────────┐
│ Compose UI: Connect / QR / Connected│              │ Tray app (WinForms, .NET 8)             │
│ MicBridgeController (app-scoped)    │ ─ HELLO ───► │ TCP server, one client at a time        │
│ MicBridgeService (foreground)       │ ◄ HELLO_ACK ─│ Server owns PC-sound state              │
│ AudioRecord 48 kHz mono PCM16       │ ─ AUDIO ───► │ VirtualMicBackend:                      │
│ Push-to-talk / Mic toggle           │ ─ STATE ───► │   Steam Streaming Microphone pair or    │
│ PcAudioPlayer (AudioTrack 48 kHz)   │ ◄ PC_AUDIO ── │   VB-Audio Virtual Cable                │
│ PC sound page / Disconnect action   │ ─ SPEAKER ──► │   WasapiOut shared 48 kHz float stereo  │
└────────────────────────────────────┘ ◄ STATUS ──── │ PcAudioCapture:                         │
                                        ◄ PING/PONG ─ │   WASAPI loopback of default playback   │
                                                     │   → PCM16 mono 48 kHz, 20 ms frames     │
                                                     └───────────────────┬─────────────────────┘
                                                                         ▼
                                                   Discord / OBS / Zoom / games capture from
                                                   "Microphone (Steam Streaming Microphone)"
```

- **Transport:** one TCP connection, 12-byte binary frame header (`MB`, version 1, type, sequence, payload length), little-endian. Binary protocol version remains 1; reverse audio is an optional negotiated extension (`features:["pcAudio"]`) with frame types 9 `SPEAKER`, 10 `PC_AUDIO` and 11 `SPEAKER_STATUS`. The full specification is in [`docs/protocol.md`](docs/protocol.md) (Russian).
- **Audio:** signed 16-bit PCM, mono, 48 kHz, 960 samples (1920 bytes, 20 ms) per `AUDIO` or `PC_AUDIO` frame. No compression or encryption.
- **Microphone control:** `STATE` frames turn the phone microphone on/off; the server clears its playback buffer on mute and feeds silence to the virtual microphone otherwise.
- **PC sound control:** the phone requests changes with `SPEAKER 0/1`; the Windows panel can change the same state; the server confirms with `SPEAKER_STATUS` (and reports `pc_audio_unavailable` on capture failure). `PC_AUDIO` frames flow only after `enabled:true` and stop before `enabled:false`.
- **Heartbeat:** the server sends `PING` every 2 seconds and closes an idle session after 6 seconds without a client frame; clients answer `PONG`. `PC_AUDIO` streaming does not replace the heartbeat.
- **Compatibility:** a 1.0.0 client (no `features`) gets a `HELLO_ACK` without `features` and never receives frames 9–11; a 1.1.0 client connected to a 1.0.0 server treats PC sound as unsupported.

## Build from source

Prerequisites:

- Windows 10/11 x64 with PowerShell.
- .NET SDK 8 for the Windows app.
- JDK 17+ (tested with JDK 21), Android SDK with platform `android-35` and build-tools `35.0.0`, Gradle 8.9 for the Android app.

```powershell
# Windows: 242 unit tests + self-contained single-file publish to dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Android: 71 unit tests + debug APK copied to dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Verify Android localization resource completeness
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

The build scripts in this repository are tuned for the development machine:

- `scripts\build-windows.ps1` searches for .NET SDK 8 in `DOTNET8_DOTNET`, `PATH`, `C:\Program Files\dotnet\dotnet.exe`, then a local portable SDK; set `DOTNET8_DOTNET` if your .NET 8 SDK is elsewhere. Close any running `dist\windows\MicBridge.exe` before republishing.
- `scripts\build-android.ps1` uses `C:\Android\jdk21`, `C:\Android\Sdk` and `C:\Android\gradle-8.9`; adjust these paths (or run Gradle directly with `JAVA_HOME`/`ANDROID_HOME` set) on another machine.

## Verification status (v1.1.0)

- **Windows:** 242/242 unit tests (protocol including `pcAudio`, QR, IP selection, PCM conversion, settings, 87-key localization completeness and language selection). Microphone E2E regression 15/15 (440 Hz and 660 Hz tones recorded from the virtual microphone, silence after mute/disconnect). PC → phone E2E 25/25: real 440 Hz tone captured via WASAPI loopback and received as `PC_AUDIO` frames every 20.00 ms (RMS 0.3536, peak 0.5000, frequency 439.5 Hz, zero gaps > 50 ms), silence handling, repeated enable/disable, PING/PONG during streaming, legacy-client compatibility and protocol errors. Capture-error scenario 6/6; tray-panel "Phone speaker" scenario 7/7 (control from the panel and from the client, unsupported client, error state, exit). 15/15 UI automation scenarios; 13/13 language panel screenshots without clipped text.
- **Android:** 71/71 unit tests (protocol, QR parsing, validation, PC-sound state machine, localization); localization check 14 files × 127 keys is `OK`. UI, network, `AudioTrack` playback, foreground service, notification actions and the three-page layout have **not** been verified on a physical device or emulator in 1.1.0.
- **Real phone:** a phone running Android 1.0.0 was observed connecting to the Windows 1.1.0 test server (backward compatibility confirmed in the log). The full 1.1.0 ↔ 1.1.0 round trip (PC sound, background operation, PTT hold) still needs verification on a real phone in the same LAN.
- **Test environment note:** the PC sound E2E test used a virtual playback device selected via `MICBRIDGE_PC_AUDIO_DEVICE` so the test tone was not played to a physical output; the default-device branch, non-48 kHz/multichannel formats and VB-Cable were not exercised in E2E tests.

See [`docs/testing.md`](docs/testing.md) and `artifacts/windows/` for evidence.

## Project structure

```
AGENTS.md                 mandatory documentation rules for AI agents working on the project
README.md                 this file (English)
docs/                     developer and user documentation (Russian)
  README.md               documentation index and current state
  architecture.md         components, data flow, virtual microphone and PC-audio pipelines
  protocol.md             MicBridge v1 protocol, pcAudio extension and QR format
  windows.md              Windows app internals, localization, build, tests
  android.md              Android app internals, foreground service, localization, build, tests
  localization.md         supported languages, fallback rules, translation guidelines
  testing.md              build commands, test matrix, latest results, limitations
  roadmap.md              current state and plans (virtual webcam, autostart, security)
  user-guide.md           end-user guide (Russian)
windows/                  .NET 8 WinForms tray app + xUnit tests
android/                  Kotlin / Jetpack Compose app
scripts/                  build-windows.ps1, build-android.ps1, verify-android-localization.ps1
artifacts/                screenshots, logs, WAV files and harness sources
dist/                     local build output (not tracked; released binaries are on GitHub Releases)
```

## Roadmap

- **Virtual webcam (planned, not in 1.1.0):** stream the phone's front camera to Windows and expose it as a virtual webcam, so the same pair of apps can act as a wireless webcam in addition to a microphone.
- Windows autostart, first-run virtual audio driver check/wizard, choosing the virtual microphone and PC-sound playback device, input level meters on both sides, Opus compression for weak Wi-Fi, auto-connect to the last PC, in-app language picker.
- Android robustness across OEM battery optimizations, notification permission edge cases.
- Security: optional pairing token/PIN, channel encryption.

See [`docs/roadmap.md`](docs/roadmap.md) for details (Russian).

## Known limitations

- No authentication or encryption in 1.1.0: anyone who can reach TCP port 47800 on your PC while the server is running can occupy the single client slot, send audio to the virtual microphone or turn on PC → phone audio. Use it only on a trusted local network.
- One connected phone at a time.
- PC → phone audio captures the default playback device; there is no device picker in the UI. It is not intended for lip-synced video monitoring (additional capture and playback buffers add latency).
- Using the phone microphone and PC sound at the same time may produce acoustic echo/feedback; use headphones.
- The Windows app does not install a virtual audio driver; Steam Streaming Microphone or VB-Audio Virtual Cable must already be installed. The VB-Cable fallback was not tested with real hardware in the development environment.
- The Android app is debug-signed and distributed as an APK for sideloading only. Background operation depends on the foreground service and may be restricted by aggressive OEM battery management.
- The phone's system microphone indicator stays on for the whole session even when the microphone mode is off, because `AudioRecord` runs continuously for instant PTT response.

## Documentation

Developer and user documentation lives in [`docs/`](docs/README.md) and is currently written in Russian. The wire protocol is specified in [`docs/protocol.md`](docs/protocol.md), and the rules for AI agents are in [`AGENTS.md`](AGENTS.md).

## License

No license has been specified for this project yet. All rights reserved by the author unless a license is added.
