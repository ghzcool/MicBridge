using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Pt = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — servidor desligado",
        [L.TooltipWaiting] = "MicBridge — aguardando cliente",
        [L.TooltipConnected] = "MicBridge — conectado: {0}",
        [L.TooltipError] = "MicBridge — erro",
        [L.PhoneFallback] = "telefone",

        [L.HeaderWaiting] = "Aguardando conexão do telefone",
        [L.HeaderConnected] = "Conectado: {0}",
        [L.HeaderError] = "Erro ao iniciar o servidor",
        [L.HeaderServerOff] = "Servidor desligado",
        [L.HeaderServerStopped] = "Servidor parado",

        [L.CardServer] = "Servidor",
        [L.ServerRunningOn] = "Ativo em 0.0.0.0:{0}",
        [L.ServerOff] = "Desligado",
        [L.ServerStopped] = "Parado",
        [L.ServerStartErrorFallback] = "Não foi possível iniciar o servidor",
        [L.CardPhone] = "Telefone",
        [L.PhoneNotConnected] = "Desconectado",
        [L.MicWaiting] = "Aguardando telefone",
        [L.MicOn] = "Microfone ligado",
        [L.MicOff] = "Microfone desligado",
        [L.CardVirtualMic] = "Microfone virtual",
        [L.CardPcAudio] = "Alto-falante do telefone",
        [L.PcAudioConnectPhone] = "Conecte um telefone",
        [L.PcAudioUnsupported] = "Não suportado por este telefone",
        [L.PcAudioOff] = "Desligado",
        [L.PcAudioOn] = "Enviando ao telefone",
        [L.PcAudioErrorFallback] = "Erro ao enviar som",
        [L.PcAudioUnavailableMessage] = "Não foi possível iniciar a captura de som do PC. Verifique o dispositivo de reprodução do Windows e tente novamente.",
        [L.A11yPcAudioToggle] = "Alto-falante do telefone ligado/desligado",

        [L.CardConnection] = "Conexão",
        [L.LabelIp] = "Endereço IP",
        [L.LabelPort] = "Porta",
        [L.PortInvalid] = "A porta deve ser um número de 1024 a 65535",
        [L.ButtonCopy] = "Copiar",
        [L.ButtonCopied] = "Copiado",
        [L.ButtonExit] = "Sair",

        [L.QrCaption] = "Aponte a câmera para o app MicBridge",
        [L.QrNoAddress] = "Nenhum endereço de rede ativo",
        [L.QrServerOff] = "Servidor desligado",
        [L.QrServerStopped] = "Servidor parado",
        [L.QrServerNotRunning] = "Servidor não iniciado",

        [L.IpNoAddresses] = "Nenhum endereço disponível",
        [L.IpSelectAddress] = "Escolha um endereço",

        [L.A11yServerToggle] = "Servidor ligado/desligado",
        [L.A11yIpSelector] = "Seleção de endereço IP",
        [L.A11yPort] = "Porta",
        [L.A11yCopy] = "Copiar endereço IP e porta",

        [L.PhaseVirtualMicUnavailable] = "Microfone virtual indisponível",
        [L.PhaseBackendUnavailable] = "Áudio indisponível",
        [L.PhaseBackendStartError] = "Não foi possível iniciar o áudio",
        [L.PhaseInternalError] = "Erro interno do servidor",
        [L.BackendChecking] = "Verificando microfone virtual…",
        [L.BackendReinitializing] = "Reiniciando microfone virtual…",
        [L.MicNotFound] = "Microfone virtual não encontrado. Instale primeiro o MicBridge Virtual Microphone (MicBridge.Setup.exe do arquivo do MicBridge); Steam Streaming Microphone ou VB-Audio Virtual Cable podem ser usados como alternativa. Depois reinicie o MicBridge.",
        [L.MicOpenFailed] = "Não foi possível abrir o microfone virtual. Verifique se os dispositivos MicBridge Virtual Microphone (ou os alternativos Steam Streaming Microphone / VB-Audio Virtual Cable) estão ativos e sem uso exclusivo e reinicie o servidor.",

        [L.ProtoIncompleteHeader] = "Cabeçalho de quadro incompleto",
        [L.ProtoBadMagic] = "Magic do quadro inválido",
        [L.ProtoUnsupportedVersion] = "Versão de protocolo não suportada",
        [L.ProtoUnknownType] = "Tipo de quadro desconhecido",
        [L.ProtoPayloadTooLarge] = "Carga útil muito grande",
        [L.HelloBadJson] = "JSON inválido em HELLO",
        [L.HelloNotObject] = "HELLO deve ser um objeto JSON",
        [L.HelloBadStringFields] = "Os campos app, version e device do HELLO devem ser textos",
        [L.HelloMissingAudioFields] = "Os campos de áudio sampleRate, channels, bits e frameSamples do HELLO são obrigatórios e devem ser inteiros",
        [L.HelloBadFeatures] = "O campo features do HELLO deve ser um array de textos",
        [L.HelloUnsupportedAudio] = "Somente PCM16, 48 kHz, mono, quadros de 960 amostras são suportados",
        [L.ServerExpectedHello] = "Esperado um quadro HELLO",
        [L.ServerBusy] = "Outro telefone já está conectado ao servidor",
        [L.ServerVirtualMicUnavailable] = "Microfone virtual indisponível",
        [L.ServerUnsupportedFeature] = "O recurso pcAudio não foi negociado",
        [L.ServerBadSpeaker] = "O quadro SPEAKER deve conter 1 byte: 0x00 ou 0x01",
        [L.ServerBadAudioLength] = "O quadro AUDIO deve conter exatamente 1920 bytes",
        [L.ServerBadState] = "O quadro STATE deve conter 1 byte: 0x00 ou 0x01",
        [L.ServerBadPong] = "O quadro PONG não deve conter carga útil",
        [L.ServerUnexpectedFrame] = "Tipo de quadro {0} inesperado do cliente",
        [L.ServerClientTimeout] = "O cliente não está respondendo",
        [L.ServerBindInUse] = "Não foi possível iniciar o servidor na porta {0}: a porta {0} já está em uso por outro programa",
        [L.ServerBindFailed] = "Não foi possível iniciar o servidor na porta {0}: {1}",

        [L.QrErrEmpty] = "Texto vazio",
        [L.QrErrFormat] = "Esperado micbridge://connect?... ou IP:PORTA",
        [L.QrErrNoHost] = "Endereço não informado",
        [L.QrErrPortRange] = "A porta deve ser um número de 1 a 65535",
        [L.QrErrScheme] = "Esquema de link não suportado",
        [L.QrErrAction] = "Ação desconhecida no link",
        [L.QrErrVersion] = "Versão de código QR não suportada",
        [L.QrErrNoIp] = "O código QR não contém um endereço IP",

        [L.UpdateTitle] = "Atualizações",
        [L.UpdateCheck] = "Verificar atualizações",
        [L.UpdateChecking] = "Verificando…",
        [L.UpdateUpToDate] = "Você está na versão mais recente",
        [L.UpdateAvailable] = "Atualização v{0} disponível",
        [L.UpdateInstall] = "Instalar",
        [L.UpdateDownloading] = "Baixando… {0}%",
        [L.UpdateRestarting] = "Reiniciando para atualizar…",
        [L.UpdateIdle] = "Versão atual v{0}",
        [L.UpdateOpenRelease] = "Abrir versão",
        [L.UpdateErrorCheck] = "Não foi possível verificar atualizações",
        [L.UpdateErrorMissingAsset] = "A versão não contém MicBridge.exe",
        [L.UpdateErrorChecksum] = "Não foi possível verificar a soma de verificação",
        [L.UpdateErrorDownload] = "Não foi possível baixar a atualização",
        [L.UpdateErrorNotWritable] = "A pasta do programa não permite gravação. Baixe a versão manualmente na página da versão.",
        [L.UpdateErrorInstall] = "Não foi possível iniciar o instalador da atualização",

        [L.VideoTitle] = "Câmera virtual",
        [L.VideoWaiting] = "Aguardando telefone",
        [L.VideoStreaming] = "Vídeo do telefone",
        [L.VideoUnavailableSetup] = "Indisponível (execute MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "Não suportado pelo Windows",
        [L.VideoCameraUnavailable] = "Câmera indisponível",
        [L.VideoErrorNotConnected] = "A sessão de áudio não está conectada",
        [L.VideoErrorUnsupported] = "Parâmetros de vídeo não suportados",
        [L.VideoErrorProtocol] = "Quadro de vídeo inválido",
        [L.AutostartTitle] = "Iniciar com o Windows",
        [L.HelpText] =
            "MicBridge — microfone sem fio para Windows (recebe som de um telefone Android).\n" +
            "\n" +
            "Uso: MicBridge.exe [opções]\n" +
            "  --show, --show-panel  abrir o painel da bandeja imediatamente\n" +
            "  --version             mostrar a versão e sair\n" +
            "  --help                mostrar esta ajuda\n" +
            "\n" +
            "Sem opções, o app inicia na bandeja do sistema sem janela principal.\n" +
            "Executá-lo novamente com --show abre o painel da instância em execução.\n",
    });
}
