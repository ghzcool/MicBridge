# MicBridge

**Turn your Android phone into a wireless microphone for your Windows PC over your local network.**

MicBridge is a pair of apps working together: a lightweight Windows tray application and an Android app. The phone captures microphone audio, streams it over TCP to your PC, and the Windows app feeds it into a virtual microphone that Discord, Zoom, OBS, Telegram, games and any other Windows application can use.

[**Download the latest release**](https://github.com/ghzcool/MicBridge/releases/latest)

## Features

- **Windows tray app** — no main window; click the tray icon to open a compact panel with:
  - server on/off switch;
  - connection details (LAN IP selector, port, copy button);
  - a QR code for instant pairing;
  - connected phone, virtual microphone and microphone activity status;
  - Exit button.
- **Android app** — connect by scanning the QR code with the camera or by entering IP and port manually.
- **Two microphone modes**, switched by swiping left/right:
  - **Push-to-talk** — hold the big round button to talk, release to mute;
  - **Microphone toggle** — tap once to turn the microphone on, tap again to turn it off, no need to hold the button.
- **Disconnect and return** to the connection screen at any time; the phone's connection loss or backgrounding is handled gracefully.
- **Virtual microphone** — audio is played into an existing virtual audio loopback pair: **Steam Streaming Microphone** (primary) or **VB-Audio Virtual Cable** (fallback).
- **Low-latency uncompressed audio** — PCM 16-bit mono, 48 kHz, 20 ms frames over a single TCP port (default `47800`).
- **13 UI languages** — follows the system language, falls back to English (see [Supported languages](#supported-languages)).

## Screenshots

| Windows tray panel | Android — Push-to-talk | Android — Microphone toggle |
|---|---|---|
| <img src="artifacts/windows/loc_en.png" width="280" alt="Windows tray panel"> | <img src="artifacts/android/09-connected-ptt.png" width="250" alt="Android push-to-talk screen"> | <img src="artifacts/android/13-connected-toggle-active.png" width="250" alt="Android microphone toggle screen"> |

## Download and requirements

Grab the files from [Releases](https://github.com/ghzcool/MicBridge/releases/latest) (or build from source).

### Windows

- Windows 10 or 11, 64-bit.
- A virtual audio loopback device installed:
  - **Steam Streaming Microphone** — installed with Steam; the primary backend. The pair `Speakers (Steam Streaming Microphone)` → `Microphone (Steam Streaming Microphone)` is used.
  - **VB-Audio Virtual Cable** — fallback backend (`CABLE Input` → `CABLE Output`), if installed.
- Download `MicBridge-1.0.0-windows-x64.zip`, extract it and run **`MicBridge.exe`** (self-contained single file, no .NET installation required).
- On the first run, allow MicBridge access to **private networks** in the Windows Firewall prompt.

> **Note:** like any user-mode app, MicBridge cannot create a kernel audio driver by itself. It uses the signed virtual audio driver already installed on the PC (Steam Streaming Microphone or VB-Audio Virtual Cable). When the server starts, MicBridge unmutes the devices in the selected pair and sets their volume to 0 dB, so the virtual microphone actually passes audio. Other audio devices are not changed.

### Android

- Android 8.0 (API 26) or newer.
- Download `MicBridge-1.0.0-android.apk` and install it (allow installation from unknown sources for the file manager/browser you use).
- The APK is debug-signed for sideloading; it is not distributed through Google Play.

### Network

- The phone and the PC must be on the same local network (Wi-Fi/LAN, or another network that routes between them, such as Tailscale).
- Inbound TCP port **47800** (configurable in the Windows panel) must be reachable from the phone.
- No internet connection or cloud account is required.

## Quick start

1. Start **`MicBridge.exe`** on Windows. A microphone icon appears in the notification area (system tray).
2. Ensure the Windows Firewall prompt is allowed for private networks, and select the LAN IP address of your PC in the panel (for example `192.168.1.35`); the default port is `47800`.
3. Install and open **MicBridge** on your Android phone.
4. Tap **Scan QR code**, allow camera access and point the camera at the QR code in the Windows panel. Alternatively, type the IP address and port shown in the panel.
5. Tap **Connect** and allow microphone access on the phone.
6. In Discord, OBS, Zoom, your game or any other Windows app, choose **`Microphone (Steam Streaming Microphone)`** as the input device (or `CABLE Output (VB-Audio Virtual Cable)` if you use VB-Cable).
7. On the phone, hold the **Push-to-talk** button while speaking, or swipe left to the **Microphone** page and tap the big button to toggle the microphone on/off.
8. To quit the Windows app, open the tray panel and click **Exit** — closing the panel only hides it.

## Selecting the microphone in Windows apps

Open the audio/video settings of your application and select:

- **`Microphone (Steam Streaming Microphone)`** — default with Steam Streaming Microphone;
- **`CABLE Output (VB-Audio Virtual Cable)`** — if you use VB-Cable.

You can also set it as the default input device in Windows Settings → System → Sound → Input. To check that audio is flowing, open Windows Sound settings, select the virtual microphone and watch its input level while holding Push-to-talk.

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

- On **Android**, the language comes from the standard Android resource system (`values-<language>`), with English in the base `values` folder as the fallback.
- On **Windows**, the language is selected from `CultureInfo.CurrentUICulture` (for example `de-AT` → `de`, `pt-BR` → `pt`, unknown → `en`). For diagnostics you can override it with the environment variable `MICBRIDGE_LANG=<code>`, e.g. `set MICBRIDGE_LANG=de` before starting `MicBridge.exe`.
- There is no in-app language picker in v1; the system language is always used by default.

## How it works

```
Android phone                                  Windows PC
┌──────────────────────────┐   TCP :47800    ┌──────────────────────────────────┐
│ CameraX + ZXing QR scan  │                 │ Tray app (WinForms, .NET 8)      │
│ AudioRecord 48 kHz mono  │ ── HELLO ─────► │ TCP server, one client at a time │
│ 20 ms PCM16 frames       │ ◄─ HELLO_ACK ── │ virtual mic backend (NAudio)     │
│ Push-to-talk / toggle    │ ── AUDIO ─────► │ WASAPI shared 48 kHz float stereo│
│ Swipeable Compose UI     │ ◄─ PING/PONG ── │ BufferedWaveProvider + WasapiOut │
└──────────────────────────┘                 │ Steam Streaming Microphone pair  │
                                             └───────────────┬──────────────────┘
                                                             ▼
                                        Discord / OBS / Zoom / games capture from
                                        "Microphone (Steam Streaming Microphone)"
```

- **Transport:** one TCP connection, 12-byte binary frame header (`MB`, version 1, type, sequence, payload length), little-endian. Protocol version 1 is documented in [`docs/protocol.md`](docs/protocol.md) (Russian).
- **Audio:** signed 16-bit PCM, mono, 48 kHz, 960 samples (1920 bytes, 20 ms) per `AUDIO` frame. No compression or encryption.
- **Control:** `STATE` frames turn the phone microphone on/off; the server sends `PING` every 2 seconds; clients answer `PONG`; inactive sessions time out after 6 seconds. Only one phone can be connected at a time; a second one receives a "busy" response.
- **Virtual microphone:** the server writes decoded float stereo samples into the Steam Streaming Microphone render endpoint; the paired capture endpoint is what Windows apps record from. If the phone is muted or disconnects, the buffer is cleared and the virtual microphone receives silence.

## Build from source

Prerequisites:

- Windows 10/11 x64 with PowerShell.
- .NET SDK 8 for the Windows app.
- JDK 17+ (tested with JDK 21), Android SDK with platform `android-35` and build-tools `35.0.0`, Gradle 8.9 for the Android app.

```powershell
# Windows: unit tests + self-contained single-file publish to dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Android: unit tests + debug APK copied to dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests
```

The build scripts in this repository are tuned for the development machine:

- `scripts\build-windows.ps1` searches for .NET SDK 8 in `DOTNET8_DOTNET`, `PATH`, `C:\Program Files\dotnet\dotnet.exe`, then a local portable SDK; set `DOTNET8_DOTNET` if your .NET 8 SDK is elsewhere.
- `scripts\build-android.ps1` uses `C:\Android\jdk21`, `C:\Android\Sdk` and `C:\Android\gradle-8.9`; adjust these paths (or run Gradle directly with `JAVA_HOME`/`ANDROID_HOME` set) on another machine.

## Verification status

- **Windows:** 196/196 unit tests (protocol, QR, IP selection, PCM conversion, settings, localization completeness and language selection); end-to-end audio test with real tones (440 Hz / 660 Hz) recorded from `Microphone (Steam Streaming Microphone)`, silence after mute/disconnect, 15/15 checks; 15/15 UI automation scenarios (server toggle, port changes, QR update, copy, tray behaviors, exit); screenshots of all 13 languages verified without clipped text. See `docs/testing.md` and `artifacts/windows/` for evidence.
- **Android:** 47/47 unit tests (protocol, QR parsing, validation, localization helpers); localization check covers 14 resource files × 100 keys; UI/network scenarios were verified on the Android emulator against a mock TCP server before the localization and layout changes. Real microphone audio, live QR camera scanning and the final localized layout have not been verified on a physical device yet.
- **Android ↔ Windows end-to-end:** both sides implement the documented v1 protocol and were tested separately; the full phone-to-PC round trip is intended to be verified on a real phone in the same LAN. The Android emulator used during development is not part of the product and has been stopped.

## Project structure

```
AGENTS.md                 mandatory documentation rules for AI agents working on the project
README.md                 this file (English)
docs/                     developer and user documentation (Russian)
  README.md               documentation index and current state
  architecture.md         components, data flow, virtual microphone backend
  protocol.md             MicBridge v1 wire protocol and QR format
  windows.md              Windows app internals, localization, build, tests
  android.md              Android app internals, localization, build, tests
  localization.md         supported languages, fallback rules, translation guidelines
  testing.md              build commands, test matrix, latest results
  roadmap.md              current scope and plans (virtual webcam, background mode, security)
  user-guide.md           end-user guide (Russian)
windows/                  .NET 8 WinForms tray app + xUnit tests
android/                  Kotlin / Jetpack Compose app
scripts/                  build-windows.ps1, build-android.ps1, localization checks
artifacts/                screenshots, logs and test evidence
dist/                     local build output (not tracked; released binaries are on GitHub Releases)
```

## Roadmap

- **Windows → Android audio (next version, planned):** an optional toggleable mode that streams Windows system audio (or a selected playback device) to the phone, so the phone can also act as wireless headphones or a speaker. Planned as off by default; not included in v1.0.0.
- **Virtual webcam (planned, not in v1):** stream the phone's front camera to Windows and expose it as a virtual webcam, so the same pair of apps can act as a wireless webcam in addition to a microphone.
- Android foreground service so the microphone keeps working with the screen off.
- Optional pairing token / encryption, automatic Windows startup, in-app language picker, microphone level meters on Windows, Opus compression for weak Wi-Fi, and a first-run virtual audio driver check.

See [`docs/roadmap.md`](docs/roadmap.md) for details (Russian).

## Known limitations

- No authentication or encryption in v1: anyone who can reach TCP port 47800 on your PC while the server is running can occupy the single client slot and send audio. Use it only on a trusted local network.
- One connected phone at a time.
- Android app works in the foreground only; backgrounding or turning the screen off disconnects the session.
- The Windows app does not install a virtual audio driver; Steam Streaming Microphone or VB-Audio Virtual Cable must already be installed. The VB-Cable fallback was not tested with real hardware in the development environment.
- The Android build is debug-signed and distributed as an APK for sideloading only.

## Documentation

Developer and user documentation lives in [`docs/`](docs/README.md) and is currently written in Russian. The wire protocol is specified in [`docs/protocol.md`](docs/protocol.md), and the rules for AI agents are in [`AGENTS.md`](AGENTS.md).

## License

No license has been specified for this project yet. All rights reserved by the author unless a license is added.
