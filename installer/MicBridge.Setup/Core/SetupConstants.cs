namespace MicBridge.Setup.Core;

public static class SetupConstants
{
    public const string AppName = "MicBridge.Setup";
    public const string WindowTitle = "MicBridge Virtual Microphone Setup";
    public const string Version = "1.3.0";

    public const string PackageName = "Unitra.Mic.Driver";
    public const string PackageVersion = "0.1.0";
    public const string EndpointBrandName = "Unitra Virtual Audio Cable";
    public const string PackageDescription = EndpointBrandName;
    public const string SignerDisplayName = "Microsoft Windows Hardware Compatibility Publisher";
    public const string SignerSubject = "CN=Microsoft Windows Hardware Compatibility Publisher, O=Microsoft Corporation";

    public const string HardwareId = @"ROOT\VirtualAudioDriver";

    /// <summary>Корневой идентификатор устройства без префикса перечислителя ROOT\ (для SetupDiCreateDeviceInfo с DICD_GENERATE_ID).</summary>
    public const string RootDeviceId = "VirtualAudioDriver";
    public const string ServiceName = "VirtualAudioDriver";
    // Фактические FriendlyName активных endpoints в Windows (MMDeviceEnumerator).
    public const string SpeakerFriendlyName = "Speakers (Unitra Virtual Audio Cable)";
    public const string MicrophoneFriendlyName = "Microphone Array (Unitra Virtual Audio Cable)";
    // Прежние имена endpoints из строк INF; принимаются как резерв при матчинге.
    public const string SpeakerEndpointName = "Unitra Speaker";
    public const string MicrophoneEndpointName = "Unitra Microphone";
    public const string ExpectedCatalogName = "VirtualAudioDriver.cat";

    public static readonly Guid MediaClassGuid = new("4d36e96c-e325-11ce-bfc1-08002be10318");

    public const string SysSha256 = "CBA33FBE9AD01EF607A6B02883889A0F74E02EA7B03D9C6655B59680A4756B17";
    public const string InfSha256 = "3D1143C381E716CCBEEF801F31845799805754F4A5F87C5FD7DA63DF6677DA95";
    public const string CatSha256 = "19B6A11F9FC9AC2B9295FEABFFD39748AA988F9666E6E954990D400AD9B46ECB";

    public const string InfResource = "MicBridge.Setup.Resources.VirtualAudioDriver.inf";
    public const string SysResource = "MicBridge.Setup.Resources.VirtualAudioDriver.sys";
    public const string CatResource = "MicBridge.Setup.Resources.virtualaudiodriver.cat";
    public const string LicenseResource = "MicBridge.Setup.Resources.LICENSE";
    public const string NoticesResource = "MicBridge.Setup.Resources.THIRD_PARTY_NOTICES.md";

    public const string InfFileName = "VirtualAudioDriver.inf";
    public const string SysFileName = "VirtualAudioDriver.sys";
    public const string CatFileName = "virtualaudiodriver.cat";
    public const string LicenseFileName = "LICENSE";
    public const string NoticesFileName = "THIRD_PARTY_NOTICES.md";

    public const string LogRelativeDir = @"MicBridge\logs";
    public const string LogFileName = "micbridge-setup.log";
}
