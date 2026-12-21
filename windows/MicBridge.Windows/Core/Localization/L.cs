namespace MicBridge.Core.Localization;

/// <summary>Ключи строк локализации (единый список для всех языков).</summary>
public static class L
{
    // Трей и подсказки
    public const string TooltipDisconnected = "tooltip.disconnected";
    public const string TooltipWaiting = "tooltip.waiting";
    public const string TooltipConnected = "tooltip.connected";
    public const string TooltipError = "tooltip.error";
    public const string PhoneFallback = "common.phone";

    // Шапка панели
    public const string HeaderWaiting = "status.waiting";
    public const string HeaderConnected = "status.connected";
    public const string HeaderError = "status.error";
    public const string HeaderServerOff = "status.serverOff";
    public const string HeaderServerStopped = "status.serverStopped";

    // Карточка «Сервер / Телефон / Виртуальный микрофон»
    public const string CardServer = "card.server";
    public const string ServerRunningOn = "server.runningOn";
    public const string ServerOff = "server.off";
    public const string ServerStopped = "server.stopped";
    public const string ServerStartErrorFallback = "server.startError";
    public const string CardPhone = "card.phone";
    public const string PhoneNotConnected = "phone.notConnected";
    public const string MicWaiting = "mic.waiting";
    public const string MicOn = "mic.on";
    public const string MicOff = "mic.off";
    public const string CardVirtualMic = "card.virtualMic";

    // «Звук на телефон» (pcAudio)
    public const string CardPcAudio = "pcAudio.title";
    public const string PcAudioConnectPhone = "pcAudio.connectPhone";
    public const string PcAudioUnsupported = "pcAudio.unsupported";
    public const string PcAudioOff = "pcAudio.off";
    public const string PcAudioOn = "pcAudio.on";
    public const string PcAudioErrorFallback = "pcAudio.error";
    public const string PcAudioUnavailableMessage = "pcAudio.unavailableMessage";
    public const string A11yPcAudioToggle = "a11y.pcAudioToggle";

    // Карточка «Подключение»
    public const string CardConnection = "card.connection";
    public const string LabelIp = "label.ip";
    public const string LabelPort = "label.port";
    public const string PortInvalid = "port.invalid";
    public const string ButtonCopy = "button.copy";
    public const string ButtonCopied = "button.copied";
    public const string ButtonExit = "button.exit";

    // QR-код
    public const string QrCaption = "qr.caption";
    public const string QrNoAddress = "qr.noAddress";
    public const string QrServerOff = "qr.serverOff";
    public const string QrServerStopped = "qr.serverStopped";
    public const string QrServerNotRunning = "qr.serverNotRunning";

    // Выпадающий список IP
    public const string IpNoAddresses = "ip.noAddresses";
    public const string IpSelectAddress = "ip.selectAddress";

    // Специальные возможности
    public const string A11yServerToggle = "a11y.serverToggle";
    public const string A11yIpSelector = "a11y.ipSelector";
    public const string A11yPort = "a11y.port";
    public const string A11yCopy = "a11y.copy";

    // Фазы сервера и аудиобэкенд в UI
    public const string PhaseVirtualMicUnavailable = "phase.virtualMicUnavailable";
    public const string PhaseBackendUnavailable = "phase.backendUnavailable";
    public const string PhaseBackendStartError = "phase.backendStartError";
    public const string PhaseInternalError = "phase.internalError";
    public const string BackendChecking = "backend.checking";
    public const string BackendReinitializing = "backend.reinitializing";
    public const string MicNotFound = "mic.notFound";
    public const string MicOpenFailed = "mic.openFailed";

    // Протокол / сервер (ERROR и HELLO_ACK message)
    public const string ProtoIncompleteHeader = "proto.incompleteHeader";
    public const string ProtoBadMagic = "proto.badMagic";
    public const string ProtoUnsupportedVersion = "proto.unsupportedVersion";
    public const string ProtoUnknownType = "proto.unknownType";
    public const string ProtoPayloadTooLarge = "proto.payloadTooLarge";
    public const string HelloBadJson = "hello.badJson";
    public const string HelloNotObject = "hello.notObject";
    public const string HelloBadStringFields = "hello.badStringFields";
    public const string HelloMissingAudioFields = "hello.missingAudioFields";
    public const string HelloBadFeatures = "hello.badFeatures";
    public const string HelloUnsupportedAudio = "hello.unsupportedAudio";
    public const string ServerExpectedHello = "server.expectedHello";
    public const string ServerBusy = "server.busy";
    public const string ServerVirtualMicUnavailable = "server.virtualMicUnavailable";
    public const string ServerUnsupportedFeature = "server.unsupportedFeature";
    public const string ServerBadSpeaker = "server.badSpeaker";
    public const string ServerBadAudioLength = "server.badAudioLength";
    public const string ServerBadState = "server.badState";
    public const string ServerBadPong = "server.badPong";
    public const string ServerUnexpectedFrame = "server.unexpectedFrame";
    public const string ServerClientTimeout = "server.clientTimeout";
    public const string ServerBindInUse = "server.bindInUse";
    public const string ServerBindFailed = "server.bindFailed";

    // Разбор строки QR (QrPayload.TryParse)
    public const string QrErrEmpty = "qr.err.empty";
    public const string QrErrFormat = "qr.err.format";
    public const string QrErrNoHost = "qr.err.noHost";
    public const string QrErrPortRange = "qr.err.portRange";
    public const string QrErrScheme = "qr.err.scheme";
    public const string QrErrAction = "qr.err.action";
    public const string QrErrVersion = "qr.err.version";
    public const string QrErrNoIp = "qr.err.noIp";

    // Обновления из GitHub Releases
    public const string UpdateTitle = "update.title";
    public const string UpdateCheck = "update.check";
    public const string UpdateChecking = "update.checking";
    public const string UpdateUpToDate = "update.upToDate";
    public const string UpdateAvailable = "update.available";
    public const string UpdateInstall = "update.install";
    public const string UpdateDownloading = "update.downloading";
    public const string UpdateRestarting = "update.restarting";
    public const string UpdateIdle = "update.idle";
    public const string UpdateOpenRelease = "update.openRelease";
    public const string UpdateErrorCheck = "update.error.check";
    public const string UpdateErrorMissingAsset = "update.error.missingAsset";
    public const string UpdateErrorChecksum = "update.error.checksum";
    public const string UpdateErrorDownload = "update.error.download";
    public const string UpdateErrorNotWritable = "update.error.notWritable";
    public const string UpdateErrorInstall = "update.error.install";

    // Виртуальная камера и автозапуск (v2.0.0 / v2.1.0)
    public const string VideoTitle = "video.title";
    public const string VideoWaiting = "video.waiting";
    public const string VideoStreaming = "video.streaming";
    public const string VideoUnavailableSetup = "video.unavailableSetup";
    public const string VideoUnsupported = "video.unsupported";
    public const string VideoCameraUnavailable = "video.cameraUnavailable";
    public const string VideoErrorNotConnected = "video.error.notConnected";
    public const string VideoErrorUnsupported = "video.error.unsupported";
    public const string VideoErrorProtocol = "video.error.protocol";
    public const string AutostartTitle = "autostart.title";

    // Справка командной строки
    public const string HelpText = "help.text";
}
