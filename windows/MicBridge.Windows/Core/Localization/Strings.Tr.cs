using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Tr = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — sunucu kapalı",
        [L.TooltipWaiting] = "MicBridge — istemci bekleniyor",
        [L.TooltipConnected] = "MicBridge — bağlandı: {0}",
        [L.TooltipError] = "MicBridge — hata",
        [L.PhoneFallback] = "telefon",

        [L.HeaderWaiting] = "Telefon bağlantısı bekleniyor",
        [L.HeaderConnected] = "Bağlandı: {0}",
        [L.HeaderError] = "Sunucu başlatma hatası",
        [L.HeaderServerOff] = "Sunucu kapalı",
        [L.HeaderServerStopped] = "Sunucu durduruldu",

        [L.CardServer] = "Sunucu",
        [L.ServerRunningOn] = "Çalışıyor: 0.0.0.0:{0}",
        [L.ServerOff] = "Kapalı",
        [L.ServerStopped] = "Durduruldu",
        [L.ServerStartErrorFallback] = "Sunucu başlatılamadı",
        [L.CardPhone] = "Telefon",
        [L.PhoneNotConnected] = "Bağlı değil",
        [L.MicWaiting] = "Telefon bekleniyor",
        [L.MicOn] = "Mikrofon açık",
        [L.MicOff] = "Mikrofon kapalı",
        [L.CardVirtualMic] = "Sanal mikrofon",
        [L.CardPcAudio] = "Telefon hoparlörü",
        [L.PcAudioConnectPhone] = "Telefon bağlayın",
        [L.PcAudioUnsupported] = "Bu telefon tarafından desteklenmiyor",
        [L.PcAudioOff] = "Kapalı",
        [L.PcAudioOn] = "Telefona gönderiliyor",
        [L.PcAudioErrorFallback] = "Ses gönderme hatası",
        [L.PcAudioUnavailableMessage] = "Bilgisayar sesi yakalama başlatılamadı. Windows oynatma aygıtını denetleyip yeniden deneyin.",
        [L.A11yPcAudioToggle] = "Telefon hoparlörü aç/kapat",

        [L.CardConnection] = "Bağlantı",
        [L.LabelIp] = "IP adresi",
        [L.LabelPort] = "Port",
        [L.PortInvalid] = "Port 1024 ile 65535 arasında bir sayı olmalıdır",
        [L.ButtonCopy] = "Kopyala",
        [L.ButtonCopied] = "Kopyalandı",
        [L.ButtonExit] = "Çıkış",

        [L.QrCaption] = "Kamerayı MicBridge uygulamasına tutun",
        [L.QrNoAddress] = "Etkin ağ adresi yok",
        [L.QrServerOff] = "Sunucu kapalı",
        [L.QrServerStopped] = "Sunucu durduruldu",
        [L.QrServerNotRunning] = "Sunucu çalışmıyor",

        [L.IpNoAddresses] = "Kullanılabilir adres yok",
        [L.IpSelectAddress] = "Bir adres seçin",

        [L.A11yServerToggle] = "Sunucu aç/kapat",
        [L.A11yIpSelector] = "IP adresi seçimi",
        [L.A11yPort] = "Port",
        [L.A11yCopy] = "IP adresi ve portu kopyala",

        [L.PhaseVirtualMicUnavailable] = "Sanal mikrofon kullanılamıyor",
        [L.PhaseBackendUnavailable] = "Ses arka ucu kullanılamıyor",
        [L.PhaseBackendStartError] = "Ses arka ucu başlatılamadı",
        [L.PhaseInternalError] = "Sunucu iç hatası",
        [L.BackendChecking] = "Sanal mikrofon denetleniyor…",
        [L.BackendReinitializing] = "Sanal mikrofon yeniden başlatılıyor…",
        [L.MicNotFound] = "Sanal mikrofon bulunamadı. Önce MicBridge Virtual Microphone'u (MicBridge arşivindeki MicBridge.Setup.exe) kurun; Steam Streaming Microphone veya VB-Audio Virtual Cable yedek olarak kullanılabilir. Ardından MicBridge'i yeniden başlatın.",
        [L.MicOpenFailed] = "Sanal mikrofon açılamadı. MicBridge Virtual Microphone (veya yedek Steam Streaming Microphone / VB-Audio Virtual Cable) aygıtlarının etkin ve özel kullanımda olmadığından emin olun, ardından sunucuyu yeniden başlatın.",

        [L.ProtoIncompleteHeader] = "Çerçeve başlığı eksik",
        [L.ProtoBadMagic] = "Geçersiz çerçeve magic değeri",
        [L.ProtoUnsupportedVersion] = "Desteklenmeyen protokol sürümü",
        [L.ProtoUnknownType] = "Bilinmeyen çerçeve türü",
        [L.ProtoPayloadTooLarge] = "Yük verisi çok büyük",
        [L.HelloBadJson] = "HELLO içinde geçersiz JSON",
        [L.HelloNotObject] = "HELLO bir JSON nesnesi olmalıdır",
        [L.HelloBadStringFields] = "HELLO alanları app, version ve device metin olmalıdır",
        [L.HelloMissingAudioFields] = "HELLO ses alanları sampleRate, channels, bits ve frameSamples zorunludur ve tam sayı olmalıdır",
        [L.HelloBadFeatures] = "HELLO features alanı bir metin dizisi olmalıdır",
        [L.HelloUnsupportedAudio] = "Yalnızca PCM16, 48 kHz, mono, 960 örnekli çerçeveler desteklenir",
        [L.ServerExpectedHello] = "HELLO çerçevesi bekleniyordu",
        [L.ServerBusy] = "Sunucuya zaten başka bir telefon bağlı",
        [L.ServerVirtualMicUnavailable] = "Sanal mikrofon kullanılamıyor",
        [L.ServerUnsupportedFeature] = "pcAudio özelliği üzerinde anlaşılmadı",
        [L.ServerBadSpeaker] = "SPEAKER çerçevesi 1 bayt içermelidir: 0x00 veya 0x01",
        [L.ServerBadAudioLength] = "AUDIO çerçevesi tam olarak 1920 bayt içermelidir",
        [L.ServerBadState] = "STATE çerçevesi 1 bayt içermelidir: 0x00 veya 0x01",
        [L.ServerBadPong] = "PONG çerçevesi yük verisi içermemelidir",
        [L.ServerUnexpectedFrame] = "İstemciden beklenmeyen çerçeve türü {0}",
        [L.ServerClientTimeout] = "İstemci yanıt vermiyor",
        [L.ServerBindInUse] = "Sunucu {0} portunda başlatılamadı: {0} portu başka bir program tarafından kullanılıyor",
        [L.ServerBindFailed] = "Sunucu {0} portunda başlatılamadı: {1}",

        [L.QrErrEmpty] = "Boş metin",
        [L.QrErrFormat] = "micbridge://connect?... veya IP:PORT bekleniyordu",
        [L.QrErrNoHost] = "Adres belirtilmedi",
        [L.QrErrPortRange] = "Port 1 ile 65535 arasında bir sayı olmalıdır",
        [L.QrErrScheme] = "Desteklenmeyen bağlantı şeması",
        [L.QrErrAction] = "Bağlantıda bilinmeyen işlem",
        [L.QrErrVersion] = "Desteklenmeyen QR kod sürümü",
        [L.QrErrNoIp] = "QR kodda IP adresi yok",

        [L.UpdateTitle] = "Güncellemeler",
        [L.UpdateCheck] = "Güncellemeleri denetle",
        [L.UpdateChecking] = "Denetleniyor…",
        [L.UpdateUpToDate] = "En son sürüm yüklü",
        [L.UpdateAvailable] = "v{0} güncellemesi mevcut",
        [L.UpdateInstall] = "Yükle",
        [L.UpdateDownloading] = "İndiriliyor… {0}%",
        [L.UpdateRestarting] = "Güncelleme için yeniden başlatılıyor…",
        [L.UpdateIdle] = "Geçerli sürüm v{0}",
        [L.UpdateOpenRelease] = "Sürümü aç",
        [L.UpdateErrorCheck] = "Güncellemeler denetlenemedi",
        [L.UpdateErrorMissingAsset] = "Sürümde MicBridge.exe yok",
        [L.UpdateErrorChecksum] = "Güncelleme sağlama toplamı doğrulanamadı",
        [L.UpdateErrorDownload] = "Güncelleme indirilemedi",
        [L.UpdateErrorNotWritable] = "Program klasörü yazılabilir değil. Sürümü sürüm sayfasından el ile indirin.",
        [L.UpdateErrorInstall] = "Güncelleme yükleyicisi başlatılamadı",

        [L.VideoTitle] = "Sanal kamera",
        [L.VideoWaiting] = "Telefon bekleniyor",
        [L.VideoStreaming] = "Telefondan video",
        [L.VideoUnavailableSetup] = "Kullanılamıyor (MicBridge.Setup.exe çalıştırın)",
        [L.VideoUnsupported] = "Windows tarafından desteklenmiyor",
        [L.VideoCameraUnavailable] = "Kamera kullanılamıyor",
        [L.VideoErrorNotConnected] = "Ses oturumu bağlı değil",
        [L.VideoErrorUnsupported] = "Desteklenmeyen video parametreleri",
        [L.VideoErrorProtocol] = "Geçersiz video karesi",
        [L.AutostartTitle] = "Windows ile başlat",
        [L.HelpText] =
            "MicBridge — Windows için kablosuz mikrofon (Android telefondan ses alır).\n" +
            "\n" +
            "Kullanım: MicBridge.exe [seçenekler]\n" +
            "  --show, --show-panel  sistem tepsisi panelini hemen aç\n" +
            "  --version             sürümü yazdır ve çık\n" +
            "  --help                bu yardımı göster\n" +
            "\n" +
            "Seçenek olmadan uygulama ana pencere olmadan sistem tepsisinde başlar.\n" +
            "--show ile tekrar çalıştırmak, çalışan örneğin panelini açar.\n",
    });
}
