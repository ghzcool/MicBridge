using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> En = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Tray / tooltips
        [L.TooltipDisconnected] = "MicBridge — server off",
        [L.TooltipWaiting] = "MicBridge — waiting for client",
        [L.TooltipConnected] = "MicBridge — connected: {0}",
        [L.TooltipError] = "MicBridge — error",
        [L.PhoneFallback] = "phone",

        // Header
        [L.HeaderWaiting] = "Waiting for phone connection",
        [L.HeaderConnected] = "Connected: {0}",
        [L.HeaderError] = "Server start error",
        [L.HeaderServerOff] = "Server off",
        [L.HeaderServerStopped] = "Server stopped",

        // Card: server / phone / virtual microphone
        [L.CardServer] = "Server",
        [L.ServerRunningOn] = "Running on 0.0.0.0:{0}",
        [L.ServerOff] = "Off",
        [L.ServerStopped] = "Stopped",
        [L.ServerStartErrorFallback] = "Could not start the server",
        [L.CardPhone] = "Phone",
        [L.PhoneNotConnected] = "Not connected",
        [L.MicWaiting] = "Waiting for phone",
        [L.MicOn] = "Microphone on",
        [L.MicOff] = "Microphone off",
        [L.CardVirtualMic] = "Virtual microphone",
        [L.CardPcAudio] = "Phone speaker",
        [L.PcAudioConnectPhone] = "Connect a phone",
        [L.PcAudioUnsupported] = "Not supported by this phone",
        [L.PcAudioOff] = "Off",
        [L.PcAudioOn] = "Sending to phone",
        [L.PcAudioErrorFallback] = "Sound output error",
        [L.PcAudioUnavailableMessage] = "Could not start PC sound capture. Check the Windows playback device and try again.",
        [L.A11yPcAudioToggle] = "Phone speaker on/off",

        // Card: connection
        [L.CardConnection] = "Connection",
        [L.LabelIp] = "IP address",
        [L.LabelPort] = "Port",
        [L.PortInvalid] = "Port must be a number from 1024 to 65535",
        [L.ButtonCopy] = "Copy",
        [L.ButtonCopied] = "Copied",
        [L.ButtonExit] = "Exit",

        // QR
        [L.QrCaption] = "Point your camera at the MicBridge app",
        [L.QrNoAddress] = "No active network address",
        [L.QrServerOff] = "Server off",
        [L.QrServerStopped] = "Server stopped",
        [L.QrServerNotRunning] = "Server not running",

        // IP selector
        [L.IpNoAddresses] = "No available addresses",
        [L.IpSelectAddress] = "Select an address",

        // Accessibility
        [L.A11yServerToggle] = "Server on/off",
        [L.A11yIpSelector] = "IP address selection",
        [L.A11yPort] = "Port",
        [L.A11yCopy] = "Copy IP address and port",

        // Server phases / audio backend
        [L.PhaseVirtualMicUnavailable] = "Virtual microphone unavailable",
        [L.PhaseBackendUnavailable] = "Audio backend unavailable",
        [L.PhaseBackendStartError] = "Could not start the audio backend",
        [L.PhaseInternalError] = "Internal server error",
        [L.BackendChecking] = "Checking virtual microphone…",
        [L.BackendReinitializing] = "Reinitializing virtual microphone…",
        [L.MicNotFound] = "Virtual microphone not found. Install the MicBridge Virtual Microphone first (MicBridge.Setup.exe from the MicBridge archive); Steam Streaming Microphone or VB-Audio Virtual Cable can be used as a fallback. Then restart MicBridge.",
        [L.MicOpenFailed] = "Could not open the virtual microphone. Make sure the MicBridge Virtual Microphone (or fallback Steam Streaming Microphone / VB-Audio Virtual Cable) devices are enabled and not in exclusive use, then restart the server.",

        // Protocol / server messages (ERROR and HELLO_ACK message)
        [L.ProtoIncompleteHeader] = "Incomplete frame header",
        [L.ProtoBadMagic] = "Invalid frame magic",
        [L.ProtoUnsupportedVersion] = "Unsupported protocol version",
        [L.ProtoUnknownType] = "Unknown frame type",
        [L.ProtoPayloadTooLarge] = "Payload is too large",
        [L.HelloBadJson] = "Invalid JSON in HELLO",
        [L.HelloNotObject] = "HELLO must be a JSON object",
        [L.HelloBadStringFields] = "HELLO fields app, version and device must be strings",
        [L.HelloMissingAudioFields] = "HELLO audio fields sampleRate, channels, bits and frameSamples are required and must be integers",
        [L.HelloBadFeatures] = "HELLO field features must be an array of strings",
        [L.HelloUnsupportedAudio] = "Only PCM16, 48 kHz, mono, 960-sample frames are supported",
        [L.ServerExpectedHello] = "Expected HELLO frame",
        [L.ServerBusy] = "Another phone is already connected to the server",
        [L.ServerVirtualMicUnavailable] = "Virtual microphone is unavailable",
        [L.ServerUnsupportedFeature] = "Feature pcAudio was not negotiated",
        [L.ServerBadSpeaker] = "SPEAKER frame must contain 1 byte: 0x00 or 0x01",
        [L.ServerBadAudioLength] = "AUDIO frame must contain exactly 1920 bytes",
        [L.ServerBadState] = "STATE frame must contain 1 byte: 0x00 or 0x01",
        [L.ServerBadPong] = "PONG frame must not contain a payload",
        [L.ServerUnexpectedFrame] = "Unexpected frame type {0} from client",
        [L.ServerClientTimeout] = "Client is not responding",
        [L.ServerBindInUse] = "Could not start the server on port {0}: port {0} is already in use by another program",
        [L.ServerBindFailed] = "Could not start the server on port {0}: {1}",

        // QR payload parser errors
        [L.QrErrEmpty] = "Empty string",
        [L.QrErrFormat] = "Expected micbridge://connect?... or IP:PORT",
        [L.QrErrNoHost] = "No address specified",
        [L.QrErrPortRange] = "Port must be a number from 1 to 65535",
        [L.QrErrScheme] = "Unsupported link scheme",
        [L.QrErrAction] = "Unknown action in link",
        [L.QrErrVersion] = "Unsupported QR code version",
        [L.QrErrNoIp] = "QR code does not contain an IP address",

        // Command line help
        // Updates
        [L.UpdateTitle] = "Updates",
        [L.UpdateCheck] = "Check for updates",
        [L.UpdateChecking] = "Checking…",
        [L.UpdateUpToDate] = "You have the latest version",
        [L.UpdateAvailable] = "Update v{0} is available",
        [L.UpdateInstall] = "Install",
        [L.UpdateDownloading] = "Downloading… {0}%",
        [L.UpdateRestarting] = "Restarting for update…",
        [L.UpdateIdle] = "Current version v{0}",
        [L.UpdateOpenRelease] = "Open release",
        [L.UpdateErrorCheck] = "Could not check for updates",
        [L.UpdateErrorMissingAsset] = "The release does not contain MicBridge.exe",
        [L.UpdateErrorChecksum] = "Could not verify the update checksum",
        [L.UpdateErrorDownload] = "Could not download the update",
        [L.UpdateErrorNotWritable] = "The program folder is not writable. Download the release manually from the release page.",
        [L.UpdateErrorInstall] = "Could not start the update installer",

        // Virtual camera
        [L.VideoTitle] = "Virtual camera",
        [L.VideoWaiting] = "Waiting for phone",
        [L.VideoStreaming] = "Video from phone",
        [L.VideoUnavailableSetup] = "Unavailable (run MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "Not supported by Windows",
        [L.VideoCameraUnavailable] = "Camera unavailable",
        [L.VideoErrorNotConnected] = "Audio session is not connected",
        [L.VideoErrorUnsupported] = "Unsupported video parameters",
        [L.VideoErrorProtocol] = "Invalid video frame",
        [L.AutostartTitle] = "Start with Windows",
        [L.HelpText] =
            "MicBridge — wireless microphone for Windows (receives sound from an Android phone).\n" +
            "\n" +
            "Usage: MicBridge.exe [options]\n" +
            "  --show, --show-panel  open the tray panel immediately\n" +
            "  --version             print the version and exit\n" +
            "  --help                show this help\n" +
            "\n" +
            "Without options the app starts in the system tray with no main window.\n" +
            "Running it again with --show opens the panel of the running instance.\n",
    });
}
