using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> De = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — Server aus",
        [L.TooltipWaiting] = "MicBridge — warte auf Client",
        [L.TooltipConnected] = "MicBridge — verbunden: {0}",
        [L.TooltipError] = "MicBridge — Fehler",
        [L.PhoneFallback] = "Telefon",

        [L.HeaderWaiting] = "Warte auf Telefonverbindung",
        [L.HeaderConnected] = "Verbunden: {0}",
        [L.HeaderError] = "Serverstart fehlgeschlagen",
        [L.HeaderServerOff] = "Server aus",
        [L.HeaderServerStopped] = "Server gestoppt",

        [L.CardServer] = "Server",
        [L.ServerRunningOn] = "Aktiv auf 0.0.0.0:{0}",
        [L.ServerOff] = "Aus",
        [L.ServerStopped] = "Gestoppt",
        [L.ServerStartErrorFallback] = "Server konnte nicht starten",
        [L.CardPhone] = "Telefon",
        [L.PhoneNotConnected] = "Nicht verbunden",
        [L.MicWaiting] = "Warte auf Telefon",
        [L.MicOn] = "Mikrofon an",
        [L.MicOff] = "Mikrofon aus",
        [L.CardVirtualMic] = "Virtuelles Mikrofon",
        [L.CardPcAudio] = "Handy-Lautsprecher",
        [L.PcAudioConnectPhone] = "Telefon verbinden",
        [L.PcAudioUnsupported] = "Von diesem Telefon nicht unterstützt",
        [L.PcAudioOff] = "Aus",
        [L.PcAudioOn] = "Wird ans Telefon gesendet",
        [L.PcAudioErrorFallback] = "Fehler bei der Tonausgabe",
        [L.PcAudioUnavailableMessage] = "Die PC-Tonaufnahme konnte nicht gestartet werden. Prüfen Sie das Windows-Wiedergabegerät und versuchen Sie es erneut.",
        [L.A11yPcAudioToggle] = "Handy-Lautsprecher ein/aus",

        [L.CardConnection] = "Verbindung",
        [L.LabelIp] = "IP-Adresse",
        [L.LabelPort] = "Port",
        [L.PortInvalid] = "Port muss eine Zahl von 1024 bis 65535 sein",
        [L.ButtonCopy] = "Kopieren",
        [L.ButtonCopied] = "Kopiert",
        [L.ButtonExit] = "Beenden",

        [L.QrCaption] = "Kamera auf die MicBridge-App richten",
        [L.QrNoAddress] = "Keine aktive Netzwerkadresse",
        [L.QrServerOff] = "Server aus",
        [L.QrServerStopped] = "Server gestoppt",
        [L.QrServerNotRunning] = "Server läuft nicht",

        [L.IpNoAddresses] = "Keine Adressen verfügbar",
        [L.IpSelectAddress] = "Adresse wählen",

        [L.A11yServerToggle] = "Server ein/aus",
        [L.A11yIpSelector] = "IP-Adresse auswählen",
        [L.A11yPort] = "Port",
        [L.A11yCopy] = "IP-Adresse und Port kopieren",

        [L.PhaseVirtualMicUnavailable] = "Virtuelles Mikrofon nicht verfügbar",
        [L.PhaseBackendUnavailable] = "Audio-Backend nicht verfügbar",
        [L.PhaseBackendStartError] = "Audio-Backend konnte nicht starten",
        [L.PhaseInternalError] = "Interner Serverfehler",
        [L.BackendChecking] = "Virtuelles Mikrofon wird geprüft…",
        [L.BackendReinitializing] = "Virtuelles Mikrofon wird neu initialisiert…",
        [L.MicNotFound] = "Virtuelles Mikrofon nicht gefunden. Installieren Sie zuerst MicBridge Virtual Microphone (MicBridge.Setup.exe aus dem MicBridge-Archiv); Steam Streaming Microphone oder VB-Audio Virtual Cable können als Ausweichlösung dienen. Starten Sie danach MicBridge neu.",
        [L.MicOpenFailed] = "Virtuelles Mikrofon konnte nicht geöffnet werden. Prüfen Sie, ob die Geräte MicBridge Virtual Microphone (oder die Ausweichgeräte Steam Streaming Microphone / VB-Audio Virtual Cable) aktiv und nicht exklusiv belegt sind, und starten Sie den Server neu.",

        [L.ProtoIncompleteHeader] = "Unvollständiger Frame-Header",
        [L.ProtoBadMagic] = "Ungültige Frame-Magic",
        [L.ProtoUnsupportedVersion] = "Nicht unterstützte Protokollversion",
        [L.ProtoUnknownType] = "Unbekannter Frame-Typ",
        [L.ProtoPayloadTooLarge] = "Nutzlast ist zu groß",
        [L.HelloBadJson] = "Ungültiges JSON in HELLO",
        [L.HelloNotObject] = "HELLO muss ein JSON-Objekt sein",
        [L.HelloBadStringFields] = "Die HELLO-Felder app, version und device müssen Zeichenketten sein",
        [L.HelloMissingAudioFields] = "Die HELLO-Audiofelder sampleRate, channels, bits und frameSamples sind erforderlich und müssen ganze Zahlen sein",
        [L.HelloBadFeatures] = "Das HELLO-Feld features muss ein Array aus Zeichenketten sein",
        [L.HelloUnsupportedAudio] = "Nur PCM16, 48 kHz, Mono, 960-Sample-Frames werden unterstützt",
        [L.ServerExpectedHello] = "HELLO-Frame erwartet",
        [L.ServerBusy] = "Es ist bereits ein anderes Telefon mit dem Server verbunden",
        [L.ServerVirtualMicUnavailable] = "Virtuelles Mikrofon ist nicht verfügbar",
        [L.ServerUnsupportedFeature] = "Funktion pcAudio wurde nicht ausgehandelt",
        [L.ServerBadSpeaker] = "SPEAKER-Frame muss 1 Byte enthalten: 0x00 oder 0x01",
        [L.ServerBadAudioLength] = "AUDIO-Frame muss genau 1920 Bytes enthalten",
        [L.ServerBadState] = "STATE-Frame muss 1 Byte enthalten: 0x00 oder 0x01",
        [L.ServerBadPong] = "PONG-Frame darf keine Nutzlast enthalten",
        [L.ServerUnexpectedFrame] = "Unerwarteter Frame-Typ {0} vom Client",
        [L.ServerClientTimeout] = "Client antwortet nicht",
        [L.ServerBindInUse] = "Server konnte nicht auf Port {0} gestartet werden: Port {0} wird bereits von einem anderen Programm verwendet",
        [L.ServerBindFailed] = "Server konnte nicht auf Port {0} gestartet werden: {1}",

        [L.QrErrEmpty] = "Leere Zeichenkette",
        [L.QrErrFormat] = "Erwartet micbridge://connect?... oder IP:PORT",
        [L.QrErrNoHost] = "Keine Adresse angegeben",
        [L.QrErrPortRange] = "Port muss eine Zahl von 1 bis 65535 sein",
        [L.QrErrScheme] = "Nicht unterstütztes Link-Schema",
        [L.QrErrAction] = "Unbekannte Aktion im Link",
        [L.QrErrVersion] = "Nicht unterstützte QR-Code-Version",
        [L.QrErrNoIp] = "QR-Code enthält keine IP-Adresse",

        // Updates
        [L.UpdateTitle] = "Aktualisierungen",
        [L.UpdateCheck] = "Nach Updates suchen",
        [L.UpdateChecking] = "Prüfung…",
        [L.UpdateUpToDate] = "Neueste Version ist installiert",
        [L.UpdateAvailable] = "Update v{0} verfügbar",
        [L.UpdateInstall] = "Installieren",
        [L.UpdateDownloading] = "Wird heruntergeladen… {0}%",
        [L.UpdateRestarting] = "Neustart für Update…",
        [L.UpdateIdle] = "Aktuelle Version v{0}",
        [L.UpdateOpenRelease] = "Release öffnen",
        [L.UpdateErrorCheck] = "Updates konnten nicht geprüft werden",
        [L.UpdateErrorMissingAsset] = "Das Release enthält kein MicBridge.exe",
        [L.UpdateErrorChecksum] = "Prüfsumme des Updates konnte nicht geprüft werden",
        [L.UpdateErrorDownload] = "Update konnte nicht heruntergeladen werden",
        [L.UpdateErrorNotWritable] = "Der Programmordner ist nicht beschreibbar. Lade das Release manuell über die Release-Seite herunter.",
        [L.UpdateErrorInstall] = "Update-Installer konnte nicht gestartet werden",

        [L.VideoTitle] = "Virtuelle Kamera",
        [L.VideoWaiting] = "Warte auf Telefon",
        [L.VideoStreaming] = "Video vom Telefon",
        [L.VideoUnavailableSetup] = "Nicht verfügbar (MicBridge.Setup.exe ausführen)",
        [L.VideoUnsupported] = "Von Windows nicht unterstützt",
        [L.VideoCameraUnavailable] = "Kamera nicht verfügbar",
        [L.VideoErrorNotConnected] = "Audiositzung ist nicht verbunden",
        [L.VideoErrorUnsupported] = "Nicht unterstützte Videoparameter",
        [L.VideoErrorProtocol] = "Ungültiger Videorahmen",
        [L.AutostartTitle] = "Mit Windows starten",
        [L.HelpText] =
            "MicBridge — Funkmikrofon für Windows (empfängt Ton von einem Android-Telefon).\n" +
            "\n" +
            "Verwendung: MicBridge.exe [Optionen]\n" +
            "  --show, --show-panel  Tray-Panel sofort öffnen\n" +
            "  --version             Version ausgeben und beenden\n" +
            "  --help                diese Hilfe anzeigen\n" +
            "\n" +
            "Ohne Optionen startet die App im System-Tray ohne Hauptfenster.\n" +
            "Ein erneuter Start mit --show öffnet das Panel der laufenden Instanz.\n",
    });
}
