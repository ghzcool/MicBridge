# MicBridge

**Turn your Android phone into a wireless microphone for your Windows PC — with a virtual microphone of its own, no Steam required.**

MicBridge is a pair of apps working together: a Windows tray application, a one-time virtual microphone installer, and an Android app. The phone captures microphone audio, streams it over TCP to your PC, and the Windows app feeds it into a virtual microphone that Discord, Zoom, OBS, Telegram, games and any other Windows application can use. Since version 1.2.0 MicBridge brings its own virtual microphone: no Steam or VB-Cable is needed. The direction can also be reversed: your PC's system sound can be played on the phone, so the phone doubles as wireless headphones or a speaker.

[**Download the latest release (v1.2.0)**](https://github.com/ghzcool/MicBridge/releases/latest)

## Features

- **MicBridge Virtual Microphone (new in 1.2.0)** — bundled, Microsoft-signed virtual audio driver (UnitraMic v0.1.0, MIT) installed once by `MicBridge.Setup.exe` with one UAC prompt. It stays present as a normal Windows recording device (`Microphone Array (Unitra Virtual Audio Cable)`) and carries silence whenever no phone is connected. No dependency on Steam or VB-Cable.
- **Windows tray app** — no main window; click the tray icon (or run `MicBridge.exe --show`) to open a compact panel with:
  - server on/off switch;
  - phone connection and microphone status, input level;
  - **Phone speaker** switch ("sound to phone") with live transfer status;
  - active virtual microphone: `MicBridge Virtual Microphone` / `Microphone Array (Unitra Virtual Audio Cable)`, or the Steam / VB-Cable fallback;
  - LAN IP selector, editable port, `IP:port` with Copy;
  - a QR code for instant pairing;
  - Exit button.
- **Android app** — connect by scanning the Windows QR code with the camera or by entering IP and port manually.
- **Three swipeable pages** on the phone (swipe left/right or tap a tab):
  - **Push-to-talk** — hold the big round button to talk, release to mute. Horizontal page swipes are disabled while the button is held, so a moving finger cannot cancel PTT;
  - **Microphone** — tap once to turn the microphone on, tap again to turn it off;
  - **PC sound** — tap to play or stop the PC's system sound on the phone.
- **Background operation on Android** — the session lives in an app-scoped controller and a foreground service with an ongoing notification and a Disconnect action. Home, app switching, screen off or swiping the task away no longer drops the microphone or PC sound.
- **Reverse audio (PC → phone)** — optional, off by default. Windows captures the default playback device with WASAPI loopback and streams 20 ms PCM frames to the phone, which plays them through `AudioTrack`. Controlled from the phone page or from the Windows panel; either side stays in sync.
- **13 UI languages** — follows the system language, falls back to English (see [Supported languages](#supported-languages)).

## Screenshot

<img src="artifacts/windows/loc_en.png" width="360" alt="MicBridge Windows tray panel using MicBridge Virtual Microphone">

The Windows tray panel in English, using the bundled MicBridge Virtual Microphone (`Microphone Array (Unitra Virtual Audio Cable)`). The panel is available in 12 more languages; screenshots for every language are in `artifacts/windows/loc_<code>.png`.

## Download and requirements

Grab the files from [Releases](https://github.com/ghzcool/MicBridge/releases/latest) (or build from source).

| Component | File | Requirements |
|---|---|---|
| Windows x64 | `MicBridge-1.2.0-windows-x64.zip` (contains `MicBridge.exe`, `MicBridge.Setup.exe`, `README.txt`, `THIRD_PARTY_NOTICES.txt`, `LICENSE-UnitraMic.txt`) | Windows 10/11 x64; administrator rights once to install the virtual microphone |
| Android | `MicBridge-1.1.0-android.apk` (debug-signed, sideload; unchanged since 1.1.0) | Android 8.0 (API 26) or newer |

### Windows notes

1. Extract the ZIP. Run **`MicBridge.Setup.exe`** once and confirm the UAC prompt. Click **Install** — it verifies the embedded driver package (SHA-256 and Microsoft signature), installs it, creates the root-enumerated device and waits until the `Speakers (Unitra Virtual Audio Cable)` and `Microphone Array (Unitra Virtual Audio Cable)` endpoints are active. The same installer shows status and can uninstall the virtual microphone.
2. Run **`MicBridge.exe`**. On the first run allow access to **private networks** in the Windows Firewall prompt.
3. The panel should show **MicBridge Virtual Microphone** and `Microphone Array (Unitra Virtual Audio Cable)`. Steam and VB-Cable are now only fallbacks: if the bundled driver is not installed, MicBridge looks for `Steam Streaming Microphone`, then `VB-Audio Virtual Cable`.

- **Bundled driver provenance:** [Unitra.Mic.Driver v0.1.0](https://github.com/unitra-ai/Unitra.Mic.Driver/releases/tag/v0.1.0), MIT license, redistributed unmodified. `VirtualAudioDriver.sys` and its catalog are signed by **Microsoft Windows Hardware Compatibility Publisher** (verified with `signtool verify /kp`); pinned SHA-256 hashes are in `third_party/unitra-mic-driver/v0.1.0/SOURCE.md`.
- The driver is third-party kernel code, not a MicBridge-authored driver. Windows lists the endpoints as `Unitra Virtual Audio Cable`; MicBridge shows the microphone as **MicBridge Virtual Microphone** in its own panel. A branded MicBridge driver requires Microsoft attestation signing and is on the roadmap.
- When the server starts, MicBridge unmutes the devices of the selected loopback pair and sets their volume to `0 dB`, so the virtual microphone actually passes audio. Other audio devices are not changed.
- If another driver already owns hardware ID `ROOT\VirtualAudioDriver` (for example the test-signed Virtual-Audio-Driver project), `MicBridge.Setup.exe` detects the conflict (exit code 20) and changes nothing.

### Android notes

- On first connect allow microphone access and (on Android 13+) notification access. Notification permission is optional for the connection itself, but without it the foreground-service notification is hidden. Camera permission is requested when you tap **Scan QR code**.
- The APK is debug-signed for sideloading; it is not distributed through Google Play. Android 1.1.0 works with Windows 1.2.0; no phone update is required for the new virtual microphone.

### Network

- The phone and the PC must be on the same local network (Wi-Fi/LAN, or another network that routes between them, such as Tailscale).
- Inbound TCP port **47800** (configurable in the Windows panel, 1024–65535) must be reachable from the phone.
- No internet connection or cloud account is required. Traffic is unencrypted and has no authentication in 1.2.0 (see [Known limitations](#known-limitations)).

## Quick start

1. On Windows run **`MicBridge.Setup.exe`** once, confirm UAC and click **Install**. Then start **`MicBridge.exe`**; allow access to private networks when Windows Firewall asks.
2. Ensure the LAN IP address of your PC is selected in the panel (for example `192.168.1.35`); the default port is `47800`.
3. Install and open **MicBridge 1.1.0** on your Android phone.
4. Tap **Scan QR code**, allow camera access and point the camera at the QR code in the Windows panel. Alternatively, type the IP address and port shown in the panel.
5. Tap **Connect** and allow microphone access (and notifications on Android 13+).
6. In Discord, OBS, Zoom, your game or any other Windows app, choose **`Microphone Array (Unitra Virtual Audio Cable)`** as the input device. On a PC without the bundled driver the fallback is `Microphone (Steam Streaming Microphone)` or `CABLE Output (VB-Audio Virtual Cable)`.
7. On the phone, hold **Push-to-talk** while speaking, or switch to the **Microphone** page and tap the big button to toggle the microphone on/off.
8. To listen to PC sound on the phone, switch to the **PC sound** page and tap the big button, or turn on **Phone speaker** in the Windows panel. Tap again to stop.
9. To quit the Windows app, open the tray panel and click **Exit**. To remove the virtual microphone, run `MicBridge.Setup.exe` and click **Uninstall**, or use `MicBridge.Setup.exe --uninstall --silent`.

## Selecting the microphone in Windows apps

Open the audio/video settings of your application and select **`Microphone Array (Unitra Virtual Audio Cable)`** — this is the MicBridge Virtual Microphone. Some applications display it without the prefix as `Unitra Virtual Audio Cable`. You can also set it as the default input device in Windows Settings → System → Sound → Input. To verify audio is flowing, watch the input level for this device while holding Push-to-talk. The Windows app log (`%LOCALAPPDATA%\MicBridge\logs\micbridge.log`) records the selected backend and every real microphone on/off transition; the installer log is `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log`.

## PC sound on your phone

- **Where to control it:** the **Phone speaker** switch in the Windows panel, or the **PC sound** page in the Android app. The server owns the state and confirms it to both sides; either control updates the other.
- **What is captured:** the PC's default playback device via WASAPI loopback. The audio format is converted to PCM16 mono 48 kHz; when the system is silent, zero-filled frames are sent so playback stays smooth.
- **On the phone:** played through `AudioTrack` at media volume on the default media output. A small "PC sound on" chip in the header shows that playback is active while you are on other pages.
- **Independence and echo:** PC sound is independent of the microphone and keeps playing when you swipe pages or background the app. Using the phone microphone and PC sound at the same time may cause acoustic feedback — use headphones or enable only one of them.
- **Errors:** if loopback capture cannot start, the PC sends an error, both UIs show a localized message and the mode switches off. On an older Windows app the Android page reports that PC sound is not supported.

## Background operation on Android

When you tap Connect, MicBridge starts a microphone-type foreground service with an ongoing notification ("Connecting…" / "Connected: <PC name>") and a **Disconnect** action. Leaving the app, switching apps, turning the screen off or swiping the task from Recents does not stop the session. Pressing **Disconnect**, **Back** on the connected screen, the notification action, or a connection error stops the session and releases the microphone, audio track and socket. Some Android OEMs aggressively stop background services; if the session stops when the screen is off, disable battery optimization for MicBridge.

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

- **Windows app:** 87 keys in 13 built-in dictionaries; the language is selected from `CultureInfo.CurrentUICulture` (e.g. `de-AT` → `de`, `pt-BR` → `pt`, unknown → `en`). Diagnostic override: `MICBRIDGE_LANG=<code>`.
- **Android app (1.1.0):** 127 keys in 14 resource files; `zh-Hant` (Traditional Chinese) intentionally maps to English instead of Simplified Chinese.
- **Installer:** English and Russian, chosen from the system language, fallback English; diagnostic override `MICBRIDGE_LANG=en|ru`.
- There is no in-app language picker yet; the system language is always used by default.

## How it works

```
Android phone                                      Windows PC
┌────────────────────────────────────┐  TCP :47800  ┌─────────────────────────────────────────┐
│ Compose UI: Connect / QR / Connected│              │ MicBridge.exe - tray app (WinForms)      │
│ MicBridgeController (app-scoped)    │ ─ HELLO ───► │ TCP server, one client at a time        │
│ MicBridgeService (foreground)       │ ◄ HELLO_ACK ─│ VirtualMicBackend:                       │
│ AudioRecord 48 kHz mono PCM16       │ ─ AUDIO ───► │  1. MicBridge Virtual Microphone         │
│ Push-to-talk / Mic toggle           │ ─ STATE ───► │     (Speakers (Unitra Virtual Audio      │
│ PcAudioPlayer (AudioTrack 48 kHz)   │ ◄ PC_AUDIO ── │      Cable) → Microphone Array (Unitra   │
│ PC sound page / Disconnect action   │ ─ SPEAKER ──► │      Virtual Audio Cable))               │
└────────────────────────────────────┘ ◄ STATUS ──── │  2. Steam Streaming Microphone (fallback)│
                                        ◄ PING/PONG ─ │  3. VB-Audio Virtual Cable (fallback)    │
                                                     │ WasapiOut shared 48 kHz float stereo     │
                                                     │ PcAudioCapture: WASAPI loopback → PCM16  │
                                                     └───────────────────┬─────────────────────┘
                                                                         ▼
                                                   Discord / OBS / Zoom / games capture from
                                                   "Microphone Array (Unitra Virtual Audio Cable)"

One-time setup:  MicBridge.Setup.exe  →  installs the embedded Microsoft-signed driver
                 (UnitraMic v0.1.0, MIT) as ROOT\VirtualAudioDriver; the device stays
                 present and outputs silence when no phone is connected.
```

- **Transport:** one TCP connection, 12-byte binary frame header (`MB`, version 1, type, sequence, payload length), little-endian. Binary protocol version is 1; reverse audio is an optional negotiated extension (`features:["pcAudio"]`) with frame types 9 `SPEAKER`, 10 `PC_AUDIO` and 11 `SPEAKER_STATUS`. The full specification is in [`docs/protocol.md`](docs/protocol.md) (Russian).
- **Audio:** signed 16-bit PCM, mono, 48 kHz, 960 samples (1920 bytes, 20 ms) per `AUDIO` or `PC_AUDIO` frame. No compression or encryption.
- **Virtual microphone:** MicBridge writes float stereo samples into the `Speakers (Unitra Virtual Audio Cable)` render endpoint; Windows apps capture from the paired `Microphone Array (Unitra Virtual Audio Cable)` endpoint. If the phone is muted, releases Push-to-talk, disconnects or goes silent, the buffer is cleared and the virtual microphone receives silence.
- **PC sound control:** the phone requests changes with `SPEAKER 0/1`, the Windows panel can change the same state, and the server confirms with `SPEAKER_STATUS` (and reports `pc_audio_unavailable` on capture failure). `PC_AUDIO` frames flow only after `enabled:true` and stop before `enabled:false`.
- **Heartbeat:** the server sends `PING` every 2 seconds and closes an idle session after 6 seconds without a client frame; clients answer `PONG`.
- **Compatibility:** a 1.0.0 client (no `features`) gets a `HELLO_ACK` without `features` and never receives frames 9–11; a 1.1.0/1.2.0 client connected to a 1.0.0 server treats PC sound as unsupported.

## Build from source

Prerequisites:

- Windows 10/11 x64 with PowerShell.
- .NET SDK 8 for the Windows app and installer.
- JDK 17+ (tested with JDK 21), Android SDK with platform `android-35` and build-tools `35.0.0`, Gradle 8.9 for the Android app (only needed if you rebuild the APK).

```powershell
# Windows app: 271 unit tests + self-contained single-file dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Virtual microphone installer: 80 unit tests + dist\windows\MicBridge.Setup.exe
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1

# Android app: 71 unit tests + dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Verify Android localization resource completeness
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

The build scripts are tuned for the development machine:

- `build-windows.ps1` and `build-installer.ps1` search for .NET SDK 8 in `DOTNET8_DOTNET`, `PATH`, `C:\Program Files\dotnet\dotnet.exe`, then a local portable SDK; set `DOTNET8_DOTNET` if your .NET 8 SDK is elsewhere. Close any running `dist\windows\MicBridge.exe` before republishing it. The installer script writes only `MicBridge.Setup.exe` and leaves `MicBridge.exe` untouched.
- `build-android.ps1` uses `C:\Android\jdk21`, `C:\Android\Sdk` and `C:\Android\gradle-8.9`; adjust these paths (or run Gradle directly with `JAVA_HOME`/`ANDROID_HOME` set) on another machine.
- The vendored driver files in `third_party/unitra-mic-driver/v0.1.0/` must not be modified: changing any byte invalidates the Microsoft signature.

## Verification status (Windows 1.2.0 / Android 1.1.0)

- **Windows app:** 271/271 unit tests (protocol including `pcAudio`, QR, IP selection, PCM conversion, settings, 87-key × 13-language localization, 29 virtual-microphone selector tests). Real E2E through the bundled driver: 15/15 — the app selected `MicBridge Virtual Microphone` (Steam fallback was not used), a 440 Hz tone sent to the PC appeared in `Microphone Array (Unitra Virtual Audio Cable)` at RMS 0.3535 / peak 0.5000 / frequency 439.7 Hz, silence after mute/disconnect, 660 Hz after reconnect. PC-sound E2E 25/25, capture-error scenario 6/6, tray-panel scenario 7/7, Steam-fallback microphone E2E 15/15, UI scenarios 15/15, localization 13/13 screenshots without clipped text.
- **Virtual microphone installer:** 80/80 unit tests. Verified live with UAC on Windows 11: status (installed, both endpoints active, signature and resources valid), install when already installed, uninstall (device, endpoints and OEM package removed), status after uninstall, reinstall, final status — all with the expected exit codes (0 and 1 for "not installed" status). A residual `VirtualAudioDriver` service entry until reboot is expected and does not block reinstall.
- **Android app:** 71/71 unit tests, localization check 14 files × 127 keys is OK. Functions added in 1.1.0 (`pcAudio` playback, foreground service/notification, three-page layout, PTT hold protection) have **not** been verified on a physical device or emulator yet.
- **Not yet verified:** the full real-phone round trip with Android 1.1.0 ↔ Windows 1.2.0, a PC that has never had Steam installed (this PC still has Steam drivers present, although MicBridge selected the bundled driver and the log shows no Steam fallback), the Setup GUI visual interaction, reboot-required/uninstall edge cases and the HWID-conflict case with a real conflicting driver.
- **Test environment note:** PC-sound E2E ran against a virtual loopback device selected via `MICBRIDGE_PC_AUDIO_DEVICE`; the default-playback-device branch and non-48 kHz/multichannel formats were not exercised in E2E. The Android emulator was not used. See [`docs/testing.md`](docs/testing.md) and `artifacts/` for evidence.

## Project structure

```
AGENTS.md                 mandatory documentation rules for AI agents working on the project
README.md                 this file (English)
docs/                     developer and user documentation (Russian)
  README.md               documentation index and current state
  architecture.md         components, data flow, virtual microphone, PC-audio pipeline, installer
  protocol.md             MicBridge v1 protocol, pcAudio extension and QR format
  virtual-microphone.md   bundled signed driver, installer, backend priority, verification, own-driver plan
  windows.md              Windows app internals, localization, build, tests
  android.md              Android app internals, foreground service, localization, build, tests
  localization.md         supported languages, fallback rules, translation guidelines
  testing.md              build commands, test matrix, latest results, limitations
  roadmap.md              current state and plans (own signed driver, virtual webcam, security)
  user-guide.md           end-user guide (Russian)
windows/                  .NET 8 WinForms tray app + xUnit tests
installer/                .NET 8 WinForms/CLI virtual microphone installer + xUnit tests
third_party/unitra-mic-driver/v0.1.0/  unmodified MIT-licensed, Microsoft-signed driver package + licenses
android/                  Kotlin / Jetpack Compose app
scripts/                  build-windows.ps1, build-installer.ps1, build-android.ps1, verify-android-localization.ps1
artifacts/                screenshots, logs, WAV files and test harness sources
dist/                     local build output (not tracked; released binaries are on GitHub Releases)
```

## Roadmap

- **Own branded MicBridge driver with Microsoft attestation signing:** replace the bundled UnitraMic kernel driver with `MicBridge Virtual Audio Device` once an EV code-signing certificate and Microsoft Partner Center hardware-dev attestation are available; the installer interface and backend priority stay the same.
- **Virtual webcam (planned, not in 1.2.0):** stream the phone's front camera to Windows and expose it as a virtual webcam.
- Windows autostart, choosing the virtual microphone and PC-sound playback device, level meters on both sides, Opus compression for weak Wi-Fi, auto-connect to the last PC, in-app language picker.
- Android robustness across OEM battery optimizations; optional pairing token/PIN and channel encryption.

See [`docs/roadmap.md`](docs/roadmap.md) and [`docs/virtual-microphone.md`](docs/virtual-microphone.md) for details (Russian).

## Known limitations

- **The bundled kernel driver is third-party code:** UnitraMic v0.1.0 (Unitra), MIT-licensed, Microsoft-signed. Windows lists the device as `Unitra Virtual Audio Cable`, not under the MicBridge name. The driver's hardware ID `ROOT\VirtualAudioDriver` conflicts with another open-source test-signed virtual audio driver; the installer refuses to touch an existing foreign device.
- **One-time administrator action is required** to install the virtual microphone (`MicBridge.Setup.exe`, UAC). The tray app cannot install a kernel driver without elevation. Without the bundled driver MicBridge falls back to Steam Streaming Microphone or VB-Audio Virtual Cable, if present.
- No authentication or encryption in this release: anyone who can reach TCP port 47800 on your PC while the server is running can occupy the single client slot, send audio to the virtual microphone or enable PC → phone audio. Use only on a trusted local network.
- One connected phone at a time.
- The Windows app and the driver are separate files; the driver cannot be updated by simply replacing `MicBridge.exe` — run the new `MicBridge.Setup.exe`.
- PC → phone audio captures the default playback device; there is no device picker yet, and extra capture/playback buffers make it unsuitable for lip-synced video monitoring.
- Using the phone microphone and PC sound simultaneously may cause acoustic feedback; use headphones.
- The Android app (1.1.0) is debug-signed for sideloading only. Background operation depends on the foreground service and may be restricted by aggressive OEM battery management. The phone's system microphone indicator stays on for the whole session because `AudioRecord` runs continuously for instant PTT response.
- The real-phone round trip with the 1.2.0 Windows app and a PC without Steam still needs verification.

## Documentation

Developer and user documentation lives in [`docs/`](docs/README.md) and is currently written in Russian. Key documents: [`docs/virtual-microphone.md`](docs/virtual-microphone.md), [`docs/protocol.md`](docs/protocol.md), [`docs/testing.md`](docs/testing.md). Rules for AI agents are in [`AGENTS.md`](AGENTS.md).

## License

No license has been specified for MicBridge itself yet. The bundled UnitraMic driver is distributed under the MIT License; its license and third-party notices are included in the release archive and in `third_party/unitra-mic-driver/v0.1.0/`.
