# UnitraMic signed driver package v0.1.0 (vendored, unmodified)

These files are redistributed unmodified under the MIT License (see `LICENSE`) and the upstream third-party notices (see `THIRD_PARTY_NOTICES.md`).

- Upstream project: https://github.com/unitra-ai/Unitra.Mic.Driver
- Upstream release: https://github.com/unitra-ai/Unitra.Mic.Driver/releases/tag/v0.1.0
- Release asset: `UnitraMic-signed-x64.zip`
  - SHA-256: `DE3FDFB1A6DDE7A2B4A38F61A895C97F472C68D27274040F71EE037329D2F6DB`
- Signer of `VirtualAudioDriver.sys` and `virtualaudiodriver.cat`: `CN=Microsoft Windows Hardware Compatibility Publisher, O=Microsoft Corporation` (verified with `signtool verify /kp`), valid until 2027-05-11.
- Hardware ID in INF: `ROOT\VirtualAudioDriver`; service: `VirtualAudioDriver`; endpoints: `Unitra Speaker` (render) → `Unitra Microphone` (capture).
- File SHA-256:
  - `VirtualAudioDriver.sys`: `CBA33FBE9AD01EF607A6B02883889A0F74E02EA7B03D9C6655B59680A4756B17`
  - `VirtualAudioDriver.inf`: `3D1143C381E716CCBEEF801F31845799805754F4A5F87C5FD7DA63DF6677DA95`
  - `virtualaudiodriver.cat`: `19B6A11F9FC9AC2B9295FEABFFD39748AA988F9666E6E954990D400AD9B46ECB`

Do not modify these files: any change invalidates the Microsoft signature. MicBridge only installs this signed package and selects its endpoints as the preferred virtual microphone. Renaming the Windows endpoints to MicBridge branding is not done in this package.
