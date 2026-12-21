using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Fr = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — serveur arrêté",
        [L.TooltipWaiting] = "MicBridge — en attente du client",
        [L.TooltipConnected] = "MicBridge — connecté : {0}",
        [L.TooltipError] = "MicBridge — erreur",
        [L.PhoneFallback] = "téléphone",

        [L.HeaderWaiting] = "En attente du téléphone",
        [L.HeaderConnected] = "Connecté : {0}",
        [L.HeaderError] = "Échec du démarrage du serveur",
        [L.HeaderServerOff] = "Serveur arrêté",
        [L.HeaderServerStopped] = "Serveur stoppé",

        [L.CardServer] = "Serveur",
        [L.ServerRunningOn] = "Actif sur 0.0.0.0:{0}",
        [L.ServerOff] = "Arrêté",
        [L.ServerStopped] = "Stoppé",
        [L.ServerStartErrorFallback] = "Impossible de démarrer le serveur",
        [L.CardPhone] = "Téléphone",
        [L.PhoneNotConnected] = "Non connecté",
        [L.MicWaiting] = "En attente du téléphone",
        [L.MicOn] = "Micro activé",
        [L.MicOff] = "Micro désactivé",
        [L.CardVirtualMic] = "Microphone virtuel",
        [L.CardPcAudio] = "Haut-parleur du téléphone",
        [L.PcAudioConnectPhone] = "Connectez un téléphone",
        [L.PcAudioUnsupported] = "Non pris en charge par ce téléphone",
        [L.PcAudioOff] = "Désactivé",
        [L.PcAudioOn] = "Envoi vers le téléphone",
        [L.PcAudioErrorFallback] = "Erreur d'envoi du son",
        [L.PcAudioUnavailableMessage] = "Impossible de démarrer la capture du son du PC. Vérifiez le périphérique de lecture Windows et réessayez.",
        [L.A11yPcAudioToggle] = "Haut-parleur du téléphone activé/désactivé",

        [L.CardConnection] = "Connexion",
        [L.LabelIp] = "Adresse IP",
        [L.LabelPort] = "Port",
        [L.PortInvalid] = "Le port doit être un nombre de 1024 à 65535",
        [L.ButtonCopy] = "Copier",
        [L.ButtonCopied] = "Copié",
        [L.ButtonExit] = "Quitter",

        [L.QrCaption] = "Pointez la caméra vers l'app MicBridge",
        [L.QrNoAddress] = "Aucune adresse réseau active",
        [L.QrServerOff] = "Serveur arrêté",
        [L.QrServerStopped] = "Serveur stoppé",
        [L.QrServerNotRunning] = "Serveur non démarré",

        [L.IpNoAddresses] = "Aucune adresse disponible",
        [L.IpSelectAddress] = "Choisir une adresse",

        [L.A11yServerToggle] = "Serveur activé/désactivé",
        [L.A11yIpSelector] = "Sélection de l'adresse IP",
        [L.A11yPort] = "Port",
        [L.A11yCopy] = "Copier l'adresse IP et le port",

        [L.PhaseVirtualMicUnavailable] = "Microphone virtuel indisponible",
        [L.PhaseBackendUnavailable] = "Audio indisponible",
        [L.PhaseBackendStartError] = "Impossible de démarrer l'audio",
        [L.PhaseInternalError] = "Erreur interne du serveur",
        [L.BackendChecking] = "Vérification du microphone virtuel…",
        [L.BackendReinitializing] = "Réinitialisation du microphone virtuel…",
        [L.MicNotFound] = "Microphone virtuel introuvable. Installez d'abord MicBridge Virtual Microphone (MicBridge.Setup.exe de l'archive MicBridge) ; Steam Streaming Microphone ou VB-Audio Virtual Cable peuvent servir de solution de secours. Redémarrez ensuite MicBridge.",
        [L.MicOpenFailed] = "Impossible d'ouvrir le microphone virtuel. Vérifiez que les périphériques MicBridge Virtual Microphone (ou les solutions de secours Steam Streaming Microphone / VB-Audio Virtual Cable) sont activés et non utilisés en exclusivité, puis redémarrez le serveur.",

        [L.ProtoIncompleteHeader] = "En-tête de trame incomplet",
        [L.ProtoBadMagic] = "Magic de trame invalide",
        [L.ProtoUnsupportedVersion] = "Version de protocole non prise en charge",
        [L.ProtoUnknownType] = "Type de trame inconnu",
        [L.ProtoPayloadTooLarge] = "Charge utile trop volumineuse",
        [L.HelloBadJson] = "JSON invalide dans HELLO",
        [L.HelloNotObject] = "HELLO doit être un objet JSON",
        [L.HelloBadStringFields] = "Les champs app, version et device de HELLO doivent être des chaînes",
        [L.HelloMissingAudioFields] = "Les champs audio sampleRate, channels, bits et frameSamples de HELLO sont obligatoires et doivent être des entiers",
        [L.HelloBadFeatures] = "Le champ features de HELLO doit être un tableau de chaînes",
        [L.HelloUnsupportedAudio] = "Seul PCM16, 48 kHz, mono, trames de 960 échantillons est pris en charge",
        [L.ServerExpectedHello] = "Trame HELLO attendue",
        [L.ServerBusy] = "Un autre téléphone est déjà connecté au serveur",
        [L.ServerVirtualMicUnavailable] = "Le microphone virtuel est indisponible",
        [L.ServerUnsupportedFeature] = "La fonction pcAudio n'a pas été négociée",
        [L.ServerBadSpeaker] = "La trame SPEAKER doit contenir 1 octet : 0x00 ou 0x01",
        [L.ServerBadAudioLength] = "La trame AUDIO doit contenir exactement 1920 octets",
        [L.ServerBadState] = "La trame STATE doit contenir 1 octet : 0x00 ou 0x01",
        [L.ServerBadPong] = "La trame PONG ne doit pas contenir de charge utile",
        [L.ServerUnexpectedFrame] = "Type de trame {0} inattendu du client",
        [L.ServerClientTimeout] = "Le client ne répond pas",
        [L.ServerBindInUse] = "Impossible de démarrer le serveur sur le port {0} : le port {0} est déjà utilisé par un autre programme",
        [L.ServerBindFailed] = "Impossible de démarrer le serveur sur le port {0} : {1}",

        [L.QrErrEmpty] = "Chaîne vide",
        [L.QrErrFormat] = "Attendu micbridge://connect?... ou IP:PORT",
        [L.QrErrNoHost] = "Aucune adresse indiquée",
        [L.QrErrPortRange] = "Le port doit être un nombre de 1 à 65535",
        [L.QrErrScheme] = "Schéma de lien non pris en charge",
        [L.QrErrAction] = "Action inconnue dans le lien",
        [L.QrErrVersion] = "Version de code QR non prise en charge",
        [L.QrErrNoIp] = "Le code QR ne contient pas d'adresse IP",

        [L.UpdateTitle] = "Mises à jour",
        [L.UpdateCheck] = "Vérifier les mises à jour",
        [L.UpdateChecking] = "Vérification…",
        [L.UpdateUpToDate] = "Dernière version installée",
        [L.UpdateAvailable] = "Mise à jour v{0} disponible",
        [L.UpdateInstall] = "Installer",
        [L.UpdateDownloading] = "Téléchargement… {0}%",
        [L.UpdateRestarting] = "Redémarrage pour la mise à jour…",
        [L.UpdateIdle] = "Version actuelle v{0}",
        [L.UpdateOpenRelease] = "Voir la version",
        [L.UpdateErrorCheck] = "Impossible de vérifier les mises à jour",
        [L.UpdateErrorMissingAsset] = "La version ne contient pas MicBridge.exe",
        [L.UpdateErrorChecksum] = "Impossible de vérifier la somme de contrôle",
        [L.UpdateErrorDownload] = "Impossible de télécharger la mise à jour",
        [L.UpdateErrorNotWritable] = "Le dossier du programme n'est pas modifiable. Téléchargez la version manuellement depuis la page de version.",
        [L.UpdateErrorInstall] = "Impossible de lancer l'installateur de mise à jour",

        [L.VideoTitle] = "Caméra virtuelle",
        [L.VideoWaiting] = "En attente du téléphone",
        [L.VideoStreaming] = "Vidéo du téléphone",
        [L.VideoUnavailableSetup] = "Indisponible (exécutez MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "Non pris en charge par Windows",
        [L.VideoCameraUnavailable] = "Caméra indisponible",
        [L.VideoErrorNotConnected] = "La session audio n'est pas connectée",
        [L.VideoErrorUnsupported] = "Paramètres vidéo non pris en charge",
        [L.VideoErrorProtocol] = "Image vidéo invalide",
        [L.AutostartTitle] = "Démarrer avec Windows",
        [L.HelpText] =
            "MicBridge — microphone sans fil pour Windows (reçoit le son d'un téléphone Android).\n" +
            "\n" +
            "Utilisation : MicBridge.exe [options]\n" +
            "  --show, --show-panel  ouvrir immédiatement le panneau dans la zone de notification\n" +
            "  --version             afficher la version et quitter\n" +
            "  --help                afficher cette aide\n" +
            "\n" +
            "Sans option, l'application démarre dans la zone de notification sans fenêtre principale.\n" +
            "Un nouvel lancement avec --show ouvre le panneau de l'instance en cours.\n",
    });
}
