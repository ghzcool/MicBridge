# MicBridge

**Turn your Android phone into a wireless microphone for your Windows PC — with its own virtual microphone, PC sound on the phone, no Steam required, and built-in GitHub updates.**

MicBridge is a pair of apps working together: a Windows tray application with a one-time virtual microphone installer, and an Android app. The phone captures microphone audio, streams it over TCP to your PC, and the Windows app feeds it into a virtual microphone that Discord, Zoom, OBS, Telegram, games and any other Windows application can use. Since version 1.2.0 MicBridge brings its own virtual microphone; since 1.3.0 both apps update themselves from GitHub Releases, and microphone audio is no longer echoed back through PC sound.

[**Download the latest release (v1.3.0)**](https://github.com/ghzcool/MicBridge/releases/latest)

## Features

- **MicBridge Virtual Microphone** — bundled, Microsoft-signed virtual audio driver (UnitraMic v0.1.0, MIT) installed once by `MicBridge.Setup.exe` with one UAC prompt. It stays present as a normal Windows recording device (`Microphone Array (Unitra Virtual Audio Cable)`) and carries silence whenever no phone is connected. No dependency on Steam or VB-Cable.
- **No echo loop** — the installer and the Windows app make sure the virtual microphone is never left as the default playback device, and PC-sound capture excludes virtual-microphone render endpoints. With the phone microphone and PC sound active at the same time, your voice is not played back through PC sound.
- **Built-in updates from GitHub Releases** — both apps check the latest release, download the new version, verify SHA-256 and install it (Windows: helper script replaces the executables and restarts the app; Android: APK through the system installer via `FileProvider`).
- **Windows tray app** — click the tray icon (or run `MicBridge.exe --show`) to open a compact panel with server on/off, phone and microphone status, **Phone speaker** switch, virtual microphone info, LAN IP/port, QR code, an **Updates** block and Exit.
- **Android app** — connect by scanning the QR code or entering IP/port; three swipeable pages: **Push-to-talk** (page swipes disabled while held), **Microphone** toggle, and **PC sound**; background foreground-service operation with a Disconnect notification action; update card on the connection screen.
- **PC → phone audio** — optional, off by default: WASAPI loopback of the default playback device → 20 ms PCM frames → `AudioTrack`. Controlled from the phone or the Windows panel, always in sync.
- **13 UI languages** — follows the system language, falls back to English (see [Supported languages](#supported-languages)).

## Screenshot

<img src="artifacts/windows/loc_en.png" width="360" alt="MicBridge Windows tray panel with MicBridge Virtual Microphone and Updates block">

The Windows tray panel in English (using `MicBridge Virtual Microphone`, with the Updates block). The panel is available in 12 more languages; screenshots are in `artifacts/windows/loc_<code>.png`.

## Download and requirements

Grab the files from [Releases](https://github.com/ghzcool/MicBridge/releases/latest) (or build from source).

| Component | File | Requirements |
|---|---|---|
| Windows x64 | `MicBridge-1.3.0-windows-x64.zip` (full package) or individual `MicBridge.exe` + `MicBridge.Setup.exe` | Windows 10/11 x64; administrator rights once for the virtual microphone driver |
| Android | `MicBridge-1.3.0-android.apk` (debug-signed, sideload) | Android 8.0 (API 26) or newer |

`SHA256SUMS.txt` lists SHA-256 hashes for all assets. The phone and PC must be on the same local network; inbound TCP port `47800` (configurable in the Windows panel, 1024–65535) must be reachable from the phone.

### Windows notes

1. Extract the ZIP. Run **`MicBridge.Setup.exe`** once and confirm UAC. Click **Install**: it verifies the embedded driver package (SHA-256 and Microsoft signature), installs it, creates `ROOT\VirtualAudioDriver`, waits for the audio endpoints and makes sure the virtual microphone is **not** left as the default playback device (a physical device such as speakers/TV is restored).
2. Run **`MicBridge.exe`**. Allow access to **private networks** in the Windows Firewall prompt.
3. The panel shows **MicBridge Virtual Microphone** and `Microphone Array (Unitra Virtual Audio Cable)`. Steam Streaming Microphone and VB-Audio Virtual Cable are only fallbacks if the bundled driver is not installed.
4. **Updates:** the tray panel has an **Updates** block; it auto-checks in the background and has a **Check for updates** button. When a newer release exists, click **Install** — the app downloads `MicBridge.exe` and `MicBridge.Setup.exe`, verifies SHA-256, exits, replaces the files via a helper script and restarts. If the program folder is not writable, it shows an error with an **Open release** action. If a release changes the driver, release notes will ask you to run `MicBridge.Setup.exe` after updating. CLI diagnostic: `MicBridge.exe --check-updates`.

- **Bundled driver provenance:** [Unitra.Mic.Driver v0.1.0](https://github.com/unitra-ai/Unitra.Mic.Driver/releases/tag/v0.1.0), MIT license, redistributed unmodified. `VirtualAudioDriver.sys` and its catalog are signed by **Microsoft Windows Hardware Compatibility Publisher** (verified with `signtool verify /kp`); pinned SHA-256 hashes are in `third_party/unitra-mic-driver/v0.1.0/SOURCE.md`.
- The driver is third-party kernel code, not a MicBridge-authored driver. Windows lists the endpoints as `Unitra Virtual Audio Cable`; MicBridge shows the microphone as **MicBridge Virtual Microphone** in its own panel. A branded MicBridge driver requires Microsoft attestation signing and is on the roadmap.
- If another driver already owns hardware ID `ROOT\VirtualAudioDriver`, `MicBridge.Setup.exe` detects the conflict (exit code 20) and changes nothing. Uninstalling removes the device, endpoints and OEM package; a `VirtualAudioDriver` service entry may remain until reboot and does not block reinstall.

### Android notes

- On first connect allow microphone access and (on Android 13+) notification access; camera permission is requested when scanning a QR code.
- **Updates:** the connection screen has an update card (auto-check once + **Check for updates**). **Download and install** fetches the APK, verifies SHA-256 and opens the system installer. If "install unknown apps" is not allowed for MicBridge, the app opens the corresponding system setting and retries when you return. Updates are not installed during an active session.
- The APK is debug-signed for sideloading; it is not distributed through Google Play.

## Quick start

1. On Windows run **`MicBridge.Setup.exe`** once (UAC → Install), then start **`MicBridge.exe`** and allow private networks in the firewall.
2. Ensure the LAN IP address of your PC is selected in the panel (for example `192.168.1.35`); the default port is `47800`.
3. Install and open **MicBridge 1.3.0** on your Android phone.
4. Tap **Scan QR code** and point the camera at the QR code in the panel (or type IP/port); tap **Connect** and allow microphone access (and notifications).
5. In Discord, OBS, Zoom, your game or another Windows app, choose **`Microphone Array (Unitra Virtual Audio Cable)`** as the input device. Fallback on PCs without the bundled driver: `Microphone (Steam Streaming Microphone)` or `CABLE Output (VB-Audio Virtual Cable)`.
6. Hold **Push-to-talk** while speaking, or switch to **Microphone** and tap the big button. Switch to **PC sound** (or use **Phone speaker** in the panel) to hear PC audio on the phone — with no digital echo of your microphone.
7. Updates: use the **Updates** block in the Windows panel or the update card on the Android connection screen. From 1.3.0 onward new releases can be installed from inside the apps.
8. Quit the Windows app with **Exit** in the tray panel. Remove the virtual microphone via `MicBridge.Setup.exe` → **Uninstall** (or `--uninstall --silent`).

## Selecting the microphone in Windows apps

Select **`Microphone Array (Unitra Virtual Audio Cable)`** — this is the MicBridge Virtual Microphone (some apps show it as `Unitra Virtual Audio Cable`). You can also set it as the default input device in Windows Settings → System → Sound → Input. The Windows app log (`%LOCALAPPDATA%\MicBridge\logs\micbridge.log`) records the selected backend, default-playback guard actions and every real microphone on/off transition; the installer log is `%LOCALAPPDATA%\MicBridge\logs\micbridge-setup.log`.

## PC sound on your phone (without echo)

- **Where to control it:** the **Phone speaker** switch in the Windows panel or the **PC sound** page in the Android app. The server owns the state and confirms it to both sides.
- **What is captured:** a physical playback device via WASAPI loopback (the default playback device; if the default is a virtual microphone render endpoint, the app picks a physical device). Audio is converted to PCM16 mono 48 kHz; silence is filled with zero frames.
- **Echo prevention:** `Speakers (Unitra Virtual Audio Cable)` must never be the default playback device. The installer restores a physical default playback after driver installation; the Windows app's `DefaultPlaybackGuard` repairs the default at server start / PC-sound enable; the capture selector skips virtual-microphone render endpoints. If no physical playback device exists, PC sound fails cleanly with `pc_audio_unavailable` instead of looping the microphone.
- **Acoustic echo:** using the phone microphone and PC sound together can still feed the phone speaker into the phone microphone. Use headphones or enable only one of them.
- **On the phone:** `AudioTrack` at media volume on the default media output; a "PC sound on" chip appears in the header while active.

## Background operation on Android

When you tap Connect, MicBridge starts a microphone-type foreground service with an ongoing notification ("Connecting…" / "Connected: <PC name>") and a **Disconnect** action. Leaving the app, switching apps, turning the screen off or swiping the task from Recents does not stop the session. **Disconnect**, **Back** on the connected screen, the notification action, or a connection error stops the session and releases the microphone, audio track and socket. Some OEMs aggressively stop background services; disable battery optimization for MicBridge if needed.

## Automatic updates from GitHub Releases

- Both apps call `GET https://api.github.com/repos/ghzcool/MicBridge/releases/latest`, compare semantic versions and offer the newer release. Details and the asset contract are in [`docs/updates.md`](docs/updates.md) (Russian).
- Release assets: `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk`, `SHA256SUMS.txt`. The apps verify the downloaded file against the GitHub asset `digest` (`sha256:<hex>`) or, if absent, `SHA256SUMS.txt`; a download without a verifiable checksum is never installed.
- The Windows self-update helper waits for the current PID, replaces `MicBridge.exe` and `MicBridge.Setup.exe` next to the current executable, restarts the app and deletes itself. The driver is not updated silently.
- **Note:** the in-app updater first ships in 1.3.0. Upgrading from 1.2.0 requires a one-time manual install of 1.3.0; from then on new releases can be installed from inside the apps. The live self-replacement will be exercised by the next release (v1.4.0+).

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

- **Windows app:** 103 keys in 13 built-in dictionaries; language from `CultureInfo.CurrentUICulture` (e.g. `de-AT` → `de`, unknown → `en`); diagnostic override `MICBRIDGE_LANG=<code>`.
- **Android app:** 146 keys in 14 resource files; `zh-Hant` maps to English rather than Simplified Chinese.
- **Installer:** English and Russian, chosen from the system language, fallback English (`MICBRIDGE_LANG=en|ru`).
- No in-app language picker yet.

## How it works

```
Android phone                                      Windows PC
┌────────────────────────────────────┐  TCP :47800  ┌─────────────────────────────────────────┐
│ Compose UI: Connect / QR / Connected│              │ MicBridge.exe - tray app (WinForms)      │
│  + update card (GitHub Releases)    │ ─ HELLO ───► │ TCP server, one client at a time        │
│ MicBridgeController (app-scoped)    │ ◄ HELLO_ACK ─│ DefaultPlaybackGuard (physical output)   │
│ MicBridgeService (foreground)       │ ─ AUDIO ───► │ VirtualMicBackend:                       │
│ AudioRecord 48 kHz mono PCM16       │ ─ STATE ───► │  1. MicBridge Virtual Microphone         │
│ PcAudioPlayer (AudioTrack 48 kHz)   │ ◄ PC_AUDIO ── │  2. Steam Streaming Microphone (fallback)│
│ UpdateManager (APK + SHA-256)       │ ─ SPEAKER ──► │  3. VB-Audio Virtual Cable (fallback)    │
└────────────────────────────────────┘ ◄ STATUS ──── │ PcAudioCapture: WASAPI loopback of a     │
                                        ◄ PING/PONG ─ │  physical playback device (no virtual    │
                                                     │  microphone render endpoints)            │
                                                     │ UpdateService (GitHub Releases)          │
                                                     └───────────────────┬─────────────────────┘
                                                                         ▼
                                                   Discord / OBS / Zoom / games capture from
                                                   "Microphone Array (Unitra Virtual Audio Cable)"
```

- **Transport:** one TCP connection, 12-byte binary header (`MB`, version 1, type, sequence, payload length), little-endian. Binary protocol version is 1; reverse audio is the optional negotiated `pcAudio` extension (`features:["pcAudio"]`): frame types 9 `SPEAKER`, 10 `PC_AUDIO`, 11 `SPEAKER_STATUS`. Full specification: [`docs/protocol.md`](docs/protocol.md).
- **Audio:** PCM16 signed little-endian, mono, 48 kHz, 960 samples (1920 bytes, 20 ms) per `AUDIO`/`PC_AUDIO` frame. No compression or encryption.
- **Virtual microphone:** MicBridge writes float stereo samples into `Speakers (Unitra Virtual Audio Cable)`; Windows apps capture from `Microphone Array (Unitra Virtual Audio Cable)`. Muted/disconnected/silent phone input results in silence in the virtual microphone.
- **PC sound:** the server confirms `SPEAKER_STATUS`; `PC_AUDIO` flows only after `enabled:true` and stops before `enabled:false`. Default playback is kept away from the virtual microphone and the loopback selector excludes it.
- **Heartbeat:** `PING` every 2 seconds; idle sessions close after 6 seconds without a client frame; clients answer `PONG`.
- **Compatibility:** 1.0.0 clients (no `features`) receive no frames 9–11; 1.1.0/1.2.0/1.3.0 apps interoperate with Windows 1.1.0+ for PC sound. A 1.0.0 Windows server lacks PC sound support.

## Build from source

Prerequisites: Windows 10/11 x64 with PowerShell, .NET SDK 8; for Android — JDK 17+ (tested JDK 21), Android SDK platform `android-35`, build-tools `35.0.0`, Gradle 8.9.

```powershell
# Windows app: 379 unit tests + self-contained dist\windows\MicBridge.exe
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1

# Virtual microphone installer: 130 unit tests + dist\windows\MicBridge.Setup.exe
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1

# Android app: 91 unit tests + dist\android\MicBridge.apk
powershell -ExecutionPolicy Bypass -File scripts\build-android.ps1 -WithTests

# Verify Android localization resource completeness (146 keys x 14 files)
powershell -ExecutionPolicy Bypass -File scripts\verify-android-localization.ps1
```

- `build-windows.ps1` and `build-installer.ps1` search .NET SDK 8 in `DOTNET8_DOTNET`, `PATH`, `C:\Program Files\dotnet\dotnet.exe`, then a local portable SDK. Close any running `dist\windows\MicBridge.exe` before republishing it (or use `-OutDir` for the Windows build). The installer script writes only `MicBridge.Setup.exe`.
- `build-android.ps1` uses `C:\Android\jdk21`, `C:\Android\Sdk`, `C:\Android\gradle-8.9`; adjust for another machine or run Gradle directly.
- Never modify files in `third_party/unitra-mic-driver/v0.1.0/` — any change invalidates the Microsoft signature.
- **Release asset contract:** every release must include `MicBridge.exe`, `MicBridge.Setup.exe`, `MicBridge-<ver>-windows-x64.zip`, `MicBridge-<ver>-android.apk` and `SHA256SUMS.txt` (see [`docs/updates.md`](docs/updates.md)).

## Verification status (v1.3.0)

- **Windows app:** 379/379 unit tests (271 previous + 36 default-playback guard/selector tests + 72 updater tests). Real no-feedback checks 8/8 in three scenarios (normal, forced Unitra default before enabling PC sound, forced Unitra default before server start): a 440 Hz microphone tone sent while PC sound is active produces zero energy in `PC_AUDIO` (peak/RMS 0.000000). Real microphone E2E through the bundled driver 15/15 (RMS 0.3535, peak 0.5000, 440.1 Hz, silence after mute/disconnect); PC-sound E2E 25/25; capture-error scenario 6/6; tray panel 7/7; UI scenarios 15/15; 13-language screenshots 13/13 (103 keys). `--check-updates` against the real GitHub API reports "up to date" for 1.3.0.
- **Installer:** 130/130 unit tests. Live with UAC: with default playback forced to `Speakers (Unitra Virtual Audio Cable)`, `MicBridge.Setup.exe --install --silent` returned 0 and restored `Mi TV (NVIDIA High Definition Audio)` for all three roles (HRESULT 0, verified). Install/uninstall/reinstall cycle was verified live on 1.2.0; uninstall logic is unchanged.
- **Android app:** 91/91 unit tests; localization check 146 keys × 14 files OK; APK versionCode 3 / versionName 1.3.0 with `REQUEST_INSTALL_PACKAGES` and `FileProvider`.
- **Not yet verified on a physical device/emulator in 1.3.0:** real GitHub API/download/redirects from the Android app, SHA-256 mismatch handling, system installer dialog, unknown-sources setting flow, update card layout in 13 languages, `AudioTrack`, foreground service/notification, three-page layout and PTT hold protection. The Android emulator was not used.
- **Not yet verified live:** the Windows self-replacement against a real newer GitHub release (covered by unit tests with a substituted HTTP handler; will be exercised by the next release, v1.4.0+), a PC that has never had Steam installed (the test PC has Steam drivers, but the app selected the bundled UnitraMic device), Setup GUI visual interaction, reboot-required/HWID-conflict edge cases.

See [`docs/testing.md`](docs/testing.md) and `artifacts/` for evidence.

## Project structure

```
AGENTS.md                 mandatory documentation rules for AI agents working on the project
README.md                 this file (English)
docs/                     developer and user documentation (Russian)
  README.md               documentation index and current state
  architecture.md         components, data flow, virtual microphone, echo guard, updates
  protocol.md             MicBridge v1 protocol, pcAudio extension and QR format
  virtual-microphone.md   bundled signed driver, installer, default-playback guard, own-driver plan
  updates.md              GitHub Releases update contract (Windows and Android)
  windows.md              Windows app internals, localization, build, tests
  android.md              Android app internals, foreground service, updater, localization, tests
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

- **v2 — virtual webcam over MicBridge (next):** stream the phone's front camera to Windows and expose it as a virtual webcam for Zoom/Discord/browsers/OBS.
- **Own branded MicBridge driver with Microsoft attestation signing:** replace the bundled UnitraMic kernel driver with `MicBridge Virtual Audio Device` once an EV code-signing certificate and Microsoft Partner Center hardware-dev attestation are available.
- Windows autostart, choosing the virtual microphone and PC-sound playback device, level meters, Opus compression for weak Wi-Fi, auto-connect to the last PC, in-app language picker; Android OEM battery-optimization robustness; optional pairing token/PIN and channel encryption.

See [`docs/roadmap.md`](docs/roadmap.md) for details (Russian).

## Known limitations

- **The bundled kernel driver is third-party code:** UnitraMic v0.1.0 (Unitra), MIT-licensed, Microsoft-signed. Windows lists the endpoints as `Unitra Virtual Audio Cable`; a MicBridge-branded own driver requires Microsoft attestation signing. The hardware ID `ROOT\VirtualAudioDriver` conflicts with another open-source test-signed virtual audio driver; the installer refuses to touch an existing foreign device.
- **One-time administrator action is required** to install or repair the virtual microphone (`MicBridge.Setup.exe`, UAC). The tray app cannot install a kernel driver without elevation.
- **Updater:** in-app updates start working from 1.3.0; 1.2.0 must be updated manually once. The Windows driver is not updated silently. Android updates require allowing "install unknown apps" for MicBridge. The live Windows self-replacement and Android installer flow still need real-world verification.
- No authentication or encryption: anyone who can reach TCP port 47800 on your PC while the server is running can occupy the single client slot, send audio to the virtual microphone or enable PC → phone audio. Use only on a trusted local network.
- One connected phone at a time.
- PC → phone audio captures a physical default playback device; there is no device picker yet, and extra buffers make it unsuitable for lip-synced video monitoring. Digital microphone echo is fixed, but acoustic feedback through the phone speaker is still possible — use headphones or enable only one mode.
- The Android app is debug-signed for sideloading only. Background operation depends on the foreground service and may be restricted by aggressive OEM battery management. The phone's system microphone indicator stays on for the whole session because `AudioRecord` runs continuously.
- The real-phone round trip with Android 1.3.0 and Windows 1.3.0 still needs verification.

## Documentation

Developer and user documentation lives in [`docs/`](docs/README.md) and is currently written in Russian. Key documents: [`docs/updates.md`](docs/updates.md), [`docs/virtual-microphone.md`](docs/virtual-microphone.md), [`docs/protocol.md`](docs/protocol.md), [`docs/testing.md`](docs/testing.md). Rules for AI agents are in [`AGENTS.md`](AGENTS.md).

## License

No license has been specified for MicBridge itself yet. The bundled UnitraMic driver is distributed under the MIT License; its license and third-party notices are included in the release archive and in `third_party/unitra-mic-driver/v0.1.0/`.
