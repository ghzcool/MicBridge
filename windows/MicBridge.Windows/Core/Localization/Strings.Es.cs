using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Es = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — servidor apagado",
        [L.TooltipWaiting] = "MicBridge — esperando cliente",
        [L.TooltipConnected] = "MicBridge — conectado: {0}",
        [L.TooltipError] = "MicBridge — error",
        [L.PhoneFallback] = "teléfono",

        [L.HeaderWaiting] = "Esperando conexión del teléfono",
        [L.HeaderConnected] = "Conectado: {0}",
        [L.HeaderError] = "Error al iniciar el servidor",
        [L.HeaderServerOff] = "Servidor apagado",
        [L.HeaderServerStopped] = "Servidor detenido",

        [L.CardServer] = "Servidor",
        [L.ServerRunningOn] = "Activo en 0.0.0.0:{0}",
        [L.ServerOff] = "Apagado",
        [L.ServerStopped] = "Detenido",
        [L.ServerStartErrorFallback] = "No se pudo iniciar el servidor",
        [L.CardPhone] = "Teléfono",
        [L.PhoneNotConnected] = "Sin conexión",
        [L.MicWaiting] = "Esperando teléfono",
        [L.MicOn] = "Micrófono activado",
        [L.MicOff] = "Micrófono desactivado",
        [L.CardVirtualMic] = "Micrófono virtual",
        [L.CardPcAudio] = "Altavoz del teléfono",
        [L.PcAudioConnectPhone] = "Conecte un teléfono",
        [L.PcAudioUnsupported] = "No compatible con este teléfono",
        [L.PcAudioOff] = "Desactivado",
        [L.PcAudioOn] = "Enviando al teléfono",
        [L.PcAudioErrorFallback] = "Error de envío de sonido",
        [L.PcAudioUnavailableMessage] = "No se pudo iniciar la captura de sonido del PC. Comprueba el dispositivo de reproducción de Windows e inténtalo de nuevo.",
        [L.A11yPcAudioToggle] = "Altavoz del teléfono activado/desactivado",

        [L.CardConnection] = "Conexión",
        [L.LabelIp] = "Dirección IP",
        [L.LabelPort] = "Puerto",
        [L.PortInvalid] = "El puerto debe ser un número entre 1024 y 65535",
        [L.ButtonCopy] = "Copiar",
        [L.ButtonCopied] = "Copiado",
        [L.ButtonExit] = "Salir",

        [L.QrCaption] = "Apunta la cámara a la app MicBridge",
        [L.QrNoAddress] = "Sin dirección de red activa",
        [L.QrServerOff] = "Servidor apagado",
        [L.QrServerStopped] = "Servidor detenido",
        [L.QrServerNotRunning] = "Servidor no iniciado",

        [L.IpNoAddresses] = "No hay direcciones disponibles",
        [L.IpSelectAddress] = "Elige una dirección",

        [L.A11yServerToggle] = "Servidor activado/desactivado",
        [L.A11yIpSelector] = "Selección de dirección IP",
        [L.A11yPort] = "Puerto",
        [L.A11yCopy] = "Copiar dirección IP y puerto",

        [L.PhaseVirtualMicUnavailable] = "Micrófono virtual no disponible",
        [L.PhaseBackendUnavailable] = "Audio no disponible",
        [L.PhaseBackendStartError] = "No se pudo iniciar el audio",
        [L.PhaseInternalError] = "Error interno del servidor",
        [L.BackendChecking] = "Comprobando micrófono virtual…",
        [L.BackendReinitializing] = "Reiniciando micrófono virtual…",
        [L.MicNotFound] = "Micrófono virtual no encontrado. Instala primero MicBridge Virtual Microphone (MicBridge.Setup.exe del archivo de MicBridge); Steam Streaming Microphone o VB-Audio Virtual Cable pueden usarse como alternativa. Después reinicia MicBridge.",
        [L.MicOpenFailed] = "No se pudo abrir el micrófono virtual. Comprueba que los dispositivos MicBridge Virtual Microphone (o los alternativos Steam Streaming Microphone / VB-Audio Virtual Cable) estén activos y no estén en uso exclusivo, y reinicia el servidor.",

        [L.ProtoIncompleteHeader] = "Cabecera de trama incompleta",
        [L.ProtoBadMagic] = "Magic de trama no válido",
        [L.ProtoUnsupportedVersion] = "Versión de protocolo no compatible",
        [L.ProtoUnknownType] = "Tipo de trama desconocido",
        [L.ProtoPayloadTooLarge] = "Carga útil demasiado grande",
        [L.HelloBadJson] = "JSON no válido en HELLO",
        [L.HelloNotObject] = "HELLO debe ser un objeto JSON",
        [L.HelloBadStringFields] = "Los campos app, version y device de HELLO deben ser cadenas",
        [L.HelloMissingAudioFields] = "Los campos de audio sampleRate, channels, bits y frameSamples de HELLO son obligatorios y deben ser enteros",
        [L.HelloBadFeatures] = "El campo features de HELLO debe ser un array de cadenas",
        [L.HelloUnsupportedAudio] = "Solo se admite PCM16, 48 kHz, mono, tramas de 960 muestras",
        [L.ServerExpectedHello] = "Se esperaba una trama HELLO",
        [L.ServerBusy] = "Ya hay otro teléfono conectado al servidor",
        [L.ServerVirtualMicUnavailable] = "El micrófono virtual no está disponible",
        [L.ServerUnsupportedFeature] = "La función pcAudio no se negoció",
        [L.ServerBadSpeaker] = "La trama SPEAKER debe contener 1 byte: 0x00 o 0x01",
        [L.ServerBadAudioLength] = "La trama AUDIO debe contener exactamente 1920 bytes",
        [L.ServerBadState] = "La trama STATE debe contener 1 byte: 0x00 o 0x01",
        [L.ServerBadPong] = "La trama PONG no debe contener carga útil",
        [L.ServerUnexpectedFrame] = "Tipo de trama {0} inesperado del cliente",
        [L.ServerClientTimeout] = "El cliente no responde",
        [L.ServerBindInUse] = "No se pudo iniciar el servidor en el puerto {0}: el puerto {0} ya lo usa otro programa",
        [L.ServerBindFailed] = "No se pudo iniciar el servidor en el puerto {0}: {1}",

        [L.QrErrEmpty] = "Cadena vacía",
        [L.QrErrFormat] = "Se esperaba micbridge://connect?... o IP:PUERTO",
        [L.QrErrNoHost] = "No se especificó dirección",
        [L.QrErrPortRange] = "El puerto debe ser un número entre 1 y 65535",
        [L.QrErrScheme] = "Esquema de enlace no compatible",
        [L.QrErrAction] = "Acción desconocida en el enlace",
        [L.QrErrVersion] = "Versión de código QR no compatible",
        [L.QrErrNoIp] = "El código QR no contiene una dirección IP",

        [L.UpdateTitle] = "Actualizaciones",
        [L.UpdateCheck] = "Buscar actualizaciones",
        [L.UpdateChecking] = "Comprobando…",
        [L.UpdateUpToDate] = "Tienes la última versión",
        [L.UpdateAvailable] = "Actualización v{0} disponible",
        [L.UpdateInstall] = "Instalar",
        [L.UpdateDownloading] = "Descargando… {0}%",
        [L.UpdateRestarting] = "Reiniciando para actualizar…",
        [L.UpdateIdle] = "Versión actual v{0}",
        [L.UpdateOpenRelease] = "Abrir publicación",
        [L.UpdateErrorCheck] = "No se pudieron comprobar las actualizaciones",
        [L.UpdateErrorMissingAsset] = "La versión no contiene MicBridge.exe",
        [L.UpdateErrorChecksum] = "No se pudo verificar la suma de comprobación",
        [L.UpdateErrorDownload] = "No se pudo descargar la actualización",
        [L.UpdateErrorNotWritable] = "La carpeta del programa no permite escritura. Descarga la versión manualmente desde la página de la versión.",
        [L.UpdateErrorInstall] = "No se pudo iniciar el instalador de la actualización",

        [L.VideoTitle] = "Cámara virtual",
        [L.VideoWaiting] = "Esperando teléfono",
        [L.VideoStreaming] = "Vídeo del teléfono",
        [L.VideoUnavailableSetup] = "No disponible (ejecute MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "No compatible con Windows",
        [L.VideoCameraUnavailable] = "Cámara no disponible",
        [L.VideoErrorNotConnected] = "La sesión de audio no está conectada",
        [L.VideoErrorUnsupported] = "Parámetros de vídeo no compatibles",
        [L.VideoErrorProtocol] = "Fotograma de vídeo no válido",
        [L.AutostartTitle] = "Iniciar con Windows",
        [L.HelpText] =
            "MicBridge — micrófono inalámbrico para Windows (recibe sonido de un teléfono Android).\n" +
            "\n" +
            "Uso: MicBridge.exe [opciones]\n" +
            "  --show, --show-panel  abrir el panel de la bandeja de inmediato\n" +
            "  --version             mostrar la versión y salir\n" +
            "  --help                mostrar esta ayuda\n" +
            "\n" +
            "Sin opciones, la app se inicia en la bandeja del sistema sin ventana principal.\n" +
            "Si se ejecuta de nuevo con --show, se abre el panel de la instancia en ejecución.\n",
    });
}
