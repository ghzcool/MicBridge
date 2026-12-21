using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> It = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — server spento",
        [L.TooltipWaiting] = "MicBridge — in attesa del client",
        [L.TooltipConnected] = "MicBridge — connesso: {0}",
        [L.TooltipError] = "MicBridge — errore",
        [L.PhoneFallback] = "telefono",

        [L.HeaderWaiting] = "In attesa del telefono",
        [L.HeaderConnected] = "Connesso: {0}",
        [L.HeaderError] = "Errore di avvio del server",
        [L.HeaderServerOff] = "Server spento",
        [L.HeaderServerStopped] = "Server arrestato",

        [L.CardServer] = "Server",
        [L.ServerRunningOn] = "Attivo su 0.0.0.0:{0}",
        [L.ServerOff] = "Spento",
        [L.ServerStopped] = "Arrestato",
        [L.ServerStartErrorFallback] = "Impossibile avviare il server",
        [L.CardPhone] = "Telefono",
        [L.PhoneNotConnected] = "Non connesso",
        [L.MicWaiting] = "In attesa del telefono",
        [L.MicOn] = "Microfono attivo",
        [L.MicOff] = "Microfono spento",
        [L.CardVirtualMic] = "Microfono virtuale",
        [L.CardPcAudio] = "Altoparlante del telefono",
        [L.PcAudioConnectPhone] = "Connetti un telefono",
        [L.PcAudioUnsupported] = "Non supportato da questo telefono",
        [L.PcAudioOff] = "Spento",
        [L.PcAudioOn] = "Invio al telefono",
        [L.PcAudioErrorFallback] = "Errore di invio audio",
        [L.PcAudioUnavailableMessage] = "Impossibile avviare la cattura audio del PC. Controlla il dispositivo di riproduzione di Windows e riprova.",
        [L.A11yPcAudioToggle] = "Altoparlante del telefono attivo/disattivo",

        [L.CardConnection] = "Connessione",
        [L.LabelIp] = "Indirizzo IP",
        [L.LabelPort] = "Porta",
        [L.PortInvalid] = "La porta deve essere un numero da 1024 a 65535",
        [L.ButtonCopy] = "Copia",
        [L.ButtonCopied] = "Copiato",
        [L.ButtonExit] = "Esci",

        [L.QrCaption] = "Punta la fotocamera sull'app MicBridge",
        [L.QrNoAddress] = "Nessun indirizzo di rete attivo",
        [L.QrServerOff] = "Server spento",
        [L.QrServerStopped] = "Server arrestato",
        [L.QrServerNotRunning] = "Server non avviato",

        [L.IpNoAddresses] = "Nessun indirizzo disponibile",
        [L.IpSelectAddress] = "Scegli un indirizzo",

        [L.A11yServerToggle] = "Server attivo/disattivo",
        [L.A11yIpSelector] = "Selezione indirizzo IP",
        [L.A11yPort] = "Porta",
        [L.A11yCopy] = "Copia indirizzo IP e porta",

        [L.PhaseVirtualMicUnavailable] = "Microfono virtuale non disponibile",
        [L.PhaseBackendUnavailable] = "Audio non disponibile",
        [L.PhaseBackendStartError] = "Impossibile avviare l'audio",
        [L.PhaseInternalError] = "Errore interno del server",
        [L.BackendChecking] = "Verifica del microfono virtuale…",
        [L.BackendReinitializing] = "Reinizializzazione del microfono virtuale…",
        [L.MicNotFound] = "Microfono virtuale non trovato. Installa prima MicBridge Virtual Microphone (MicBridge.Setup.exe dall'archivio MicBridge); Steam Streaming Microphone o VB-Audio Virtual Cable possono essere usati come riserva. Poi riavvia MicBridge.",
        [L.MicOpenFailed] = "Impossibile aprire il microfono virtuale. Verifica che i dispositivi MicBridge Virtual Microphone (o i dispositivi di riserva Steam Streaming Microphone / VB-Audio Virtual Cable) siano attivi e non in uso esclusivo, poi riavvia il server.",

        [L.ProtoIncompleteHeader] = "Intestazione del frame incompleta",
        [L.ProtoBadMagic] = "Magic del frame non valido",
        [L.ProtoUnsupportedVersion] = "Versione del protocollo non supportata",
        [L.ProtoUnknownType] = "Tipo di frame sconosciuto",
        [L.ProtoPayloadTooLarge] = "Payload troppo grande",
        [L.HelloBadJson] = "JSON non valido in HELLO",
        [L.HelloNotObject] = "HELLO deve essere un oggetto JSON",
        [L.HelloBadStringFields] = "I campi app, version e device di HELLO devono essere stringhe",
        [L.HelloMissingAudioFields] = "I campi audio sampleRate, channels, bits e frameSamples di HELLO sono obbligatori e devono essere interi",
        [L.HelloBadFeatures] = "Il campo features di HELLO deve essere un array di stringhe",
        [L.HelloUnsupportedAudio] = "È supportato solo PCM16, 48 kHz, mono, frame da 960 campioni",
        [L.ServerExpectedHello] = "Atteso un frame HELLO",
        [L.ServerBusy] = "Un altro telefono è già connesso al server",
        [L.ServerVirtualMicUnavailable] = "Il microfono virtuale non è disponibile",
        [L.ServerUnsupportedFeature] = "La funzione pcAudio non è stata negoziata",
        [L.ServerBadSpeaker] = "Il frame SPEAKER deve contenere 1 byte: 0x00 o 0x01",
        [L.ServerBadAudioLength] = "Il frame AUDIO deve contenere esattamente 1920 byte",
        [L.ServerBadState] = "Il frame STATE deve contenere 1 byte: 0x00 o 0x01",
        [L.ServerBadPong] = "Il frame PONG non deve contenere payload",
        [L.ServerUnexpectedFrame] = "Tipo di frame {0} inatteso dal client",
        [L.ServerClientTimeout] = "Il client non risponde",
        [L.ServerBindInUse] = "Impossibile avviare il server sulla porta {0}: la porta {0} è già usata da un altro programma",
        [L.ServerBindFailed] = "Impossibile avviare il server sulla porta {0}: {1}",

        [L.QrErrEmpty] = "Stringa vuota",
        [L.QrErrFormat] = "Atteso micbridge://connect?... o IP:PORT",
        [L.QrErrNoHost] = "Nessun indirizzo specificato",
        [L.QrErrPortRange] = "La porta deve essere un numero da 1 a 65535",
        [L.QrErrScheme] = "Schema del link non supportato",
        [L.QrErrAction] = "Azione sconosciuta nel link",
        [L.QrErrVersion] = "Versione del codice QR non supportata",
        [L.QrErrNoIp] = "Il codice QR non contiene un indirizzo IP",

        [L.UpdateTitle] = "Aggiornamenti",
        [L.UpdateCheck] = "Verifica aggiornamenti",
        [L.UpdateChecking] = "Verifica…",
        [L.UpdateUpToDate] = "Ultima versione installata",
        [L.UpdateAvailable] = "Aggiornamento v{0} disponibile",
        [L.UpdateInstall] = "Installa",
        [L.UpdateDownloading] = "Download… {0}%",
        [L.UpdateRestarting] = "Riavvio per l'aggiornamento…",
        [L.UpdateIdle] = "Versione attuale v{0}",
        [L.UpdateOpenRelease] = "Apri release",
        [L.UpdateErrorCheck] = "Impossibile verificare gli aggiornamenti",
        [L.UpdateErrorMissingAsset] = "La release non contiene MicBridge.exe",
        [L.UpdateErrorChecksum] = "Impossibile verificare il checksum dell'aggiornamento",
        [L.UpdateErrorDownload] = "Impossibile scaricare l'aggiornamento",
        [L.UpdateErrorNotWritable] = "La cartella del programma non è scrivibile. Scarica la release manualmente dalla pagina della release.",
        [L.UpdateErrorInstall] = "Impossibile avviare l'installer dell'aggiornamento",

        [L.VideoTitle] = "Fotocamera virtuale",
        [L.VideoWaiting] = "In attesa del telefono",
        [L.VideoStreaming] = "Video dal telefono",
        [L.VideoUnavailableSetup] = "Non disponibile (esegui MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "Non supportata da Windows",
        [L.VideoCameraUnavailable] = "Fotocamera non disponibile",
        [L.VideoErrorNotConnected] = "La sessione audio non è connessa",
        [L.VideoErrorUnsupported] = "Parametri video non supportati",
        [L.VideoErrorProtocol] = "Frame video non valido",
        [L.AutostartTitle] = "Avvia con Windows",
        [L.HelpText] =
            "MicBridge — microfono wireless per Windows (riceve l'audio da un telefono Android).\n" +
            "\n" +
            "Uso: MicBridge.exe [opzioni]\n" +
            "  --show, --show-panel  apri subito il pannello nell'area di notifica\n" +
            "  --version             mostra la versione ed esci\n" +
            "  --help                mostra questa guida\n" +
            "\n" +
            "Senza opzioni l'app si avvia nell'area di notifica senza finestra principale.\n" +
            "Un nuovo avvio con --show apre il pannello dell'istanza in esecuzione.\n",
    });
}
