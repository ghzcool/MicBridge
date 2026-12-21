using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Id = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — server mati",
        [L.TooltipWaiting] = "MicBridge — menunggu klien",
        [L.TooltipConnected] = "MicBridge — terhubung: {0}",
        [L.TooltipError] = "MicBridge — kesalahan",
        [L.PhoneFallback] = "ponsel",

        [L.HeaderWaiting] = "Menunggu koneksi ponsel",
        [L.HeaderConnected] = "Terhubung: {0}",
        [L.HeaderError] = "Gagal memulai server",
        [L.HeaderServerOff] = "Server mati",
        [L.HeaderServerStopped] = "Server dihentikan",

        [L.CardServer] = "Server",
        [L.ServerRunningOn] = "Aktif di 0.0.0.0:{0}",
        [L.ServerOff] = "Mati",
        [L.ServerStopped] = "Dihentikan",
        [L.ServerStartErrorFallback] = "Server tidak dapat dimulai",
        [L.CardPhone] = "Ponsel",
        [L.PhoneNotConnected] = "Tidak terhubung",
        [L.MicWaiting] = "Menunggu ponsel",
        [L.MicOn] = "Mikrofon aktif",
        [L.MicOff] = "Mikrofon nonaktif",
        [L.CardVirtualMic] = "Mikrofon virtual",
        [L.CardPcAudio] = "Pengeras suara ponsel",
        [L.PcAudioConnectPhone] = "Hubungkan ponsel",
        [L.PcAudioUnsupported] = "Tidak didukung oleh ponsel ini",
        [L.PcAudioOff] = "Mati",
        [L.PcAudioOn] = "Mengirim ke ponsel",
        [L.PcAudioErrorFallback] = "Kesalahan keluaran suara",
        [L.PcAudioUnavailableMessage] = "Tidak dapat memulai penangkapan suara PC. Periksa perangkat pemutaran Windows dan coba lagi.",
        [L.A11yPcAudioToggle] = "Pengeras suara ponsel hidup/mati",

        [L.CardConnection] = "Koneksi",
        [L.LabelIp] = "Alamat IP",
        [L.LabelPort] = "Port",
        [L.PortInvalid] = "Port harus berupa angka 1024 hingga 65535",
        [L.ButtonCopy] = "Salin",
        [L.ButtonCopied] = "Tersalin",
        [L.ButtonExit] = "Keluar",

        [L.QrCaption] = "Arahkan kamera ke aplikasi MicBridge",
        [L.QrNoAddress] = "Tidak ada alamat jaringan aktif",
        [L.QrServerOff] = "Server mati",
        [L.QrServerStopped] = "Server dihentikan",
        [L.QrServerNotRunning] = "Server tidak berjalan",

        [L.IpNoAddresses] = "Tidak ada alamat tersedia",
        [L.IpSelectAddress] = "Pilih alamat",

        [L.A11yServerToggle] = "Server hidup/mati",
        [L.A11yIpSelector] = "Pilih alamat IP",
        [L.A11yPort] = "Port",
        [L.A11yCopy] = "Salin alamat IP dan port",

        [L.PhaseVirtualMicUnavailable] = "Mikrofon virtual tidak tersedia",
        [L.PhaseBackendUnavailable] = "Backend audio tidak tersedia",
        [L.PhaseBackendStartError] = "Backend audio tidak dapat dimulai",
        [L.PhaseInternalError] = "Kesalahan internal server",
        [L.BackendChecking] = "Memeriksa mikrofon virtual…",
        [L.BackendReinitializing] = "Menginisialisasi ulang mikrofon virtual…",
        [L.MicNotFound] = "Mikrofon virtual tidak ditemukan. Pasang MicBridge Virtual Microphone terlebih dahulu (MicBridge.Setup.exe dari arsip MicBridge); Steam Streaming Microphone atau VB-Audio Virtual Cable dapat digunakan sebagai cadangan. Lalu mulai ulang MicBridge.",
        [L.MicOpenFailed] = "Mikrofon virtual tidak dapat dibuka. Pastikan perangkat MicBridge Virtual Microphone (atau cadangan Steam Streaming Microphone / VB-Audio Virtual Cable) aktif dan tidak dipakai secara eksklusif, lalu mulai ulang server.",

        [L.ProtoIncompleteHeader] = "Header frame tidak lengkap",
        [L.ProtoBadMagic] = "Magic frame tidak valid",
        [L.ProtoUnsupportedVersion] = "Versi protokol tidak didukung",
        [L.ProtoUnknownType] = "Jenis frame tidak dikenal",
        [L.ProtoPayloadTooLarge] = "Payload terlalu besar",
        [L.HelloBadJson] = "JSON tidak valid dalam HELLO",
        [L.HelloNotObject] = "HELLO harus berupa objek JSON",
        [L.HelloBadStringFields] = "Kolom app, version, dan device pada HELLO harus berupa string",
        [L.HelloMissingAudioFields] = "Kolom audio sampleRate, channels, bits, dan frameSamples pada HELLO wajib ada dan harus berupa bilangan bulat",
        [L.HelloBadFeatures] = "Kolom features pada HELLO harus berupa array string",
        [L.HelloUnsupportedAudio] = "Hanya PCM16, 48 kHz, mono, frame 960 sampel yang didukung",
        [L.ServerExpectedHello] = "Frame HELLO diharapkan",
        [L.ServerBusy] = "Ponsel lain sudah terhubung ke server",
        [L.ServerVirtualMicUnavailable] = "Mikrofon virtual tidak tersedia",
        [L.ServerUnsupportedFeature] = "Fitur pcAudio tidak dinegosiasikan",
        [L.ServerBadSpeaker] = "Frame SPEAKER harus berisi 1 byte: 0x00 atau 0x01",
        [L.ServerBadAudioLength] = "Frame AUDIO harus berisi tepat 1920 byte",
        [L.ServerBadState] = "Frame STATE harus berisi 1 byte: 0x00 atau 0x01",
        [L.ServerBadPong] = "Frame PONG tidak boleh berisi payload",
        [L.ServerUnexpectedFrame] = "Jenis frame {0} tidak terduga dari klien",
        [L.ServerClientTimeout] = "Klien tidak merespons",
        [L.ServerBindInUse] = "Server tidak dapat dimulai pada port {0}: port {0} sudah dipakai program lain",
        [L.ServerBindFailed] = "Server tidak dapat dimulai pada port {0}: {1}",

        [L.QrErrEmpty] = "String kosong",
        [L.QrErrFormat] = "Diharapkan micbridge://connect?... atau IP:PORT",
        [L.QrErrNoHost] = "Alamat tidak ditentukan",
        [L.QrErrPortRange] = "Port harus berupa angka 1 hingga 65535",
        [L.QrErrScheme] = "Skema tautan tidak didukung",
        [L.QrErrAction] = "Tindakan tidak dikenal dalam tautan",
        [L.QrErrVersion] = "Versi kode QR tidak didukung",
        [L.QrErrNoIp] = "Kode QR tidak berisi alamat IP",

        [L.UpdateTitle] = "Pembaruan",
        [L.UpdateCheck] = "Periksa pembaruan",
        [L.UpdateChecking] = "Memeriksa…",
        [L.UpdateUpToDate] = "Versi terbaru sudah terpasang",
        [L.UpdateAvailable] = "Pembaruan v{0} tersedia",
        [L.UpdateInstall] = "Pasang",
        [L.UpdateDownloading] = "Mengunduh… {0}%",
        [L.UpdateRestarting] = "Memulai ulang untuk pembaruan…",
        [L.UpdateIdle] = "Versi saat ini v{0}",
        [L.UpdateOpenRelease] = "Buka rilis",
        [L.UpdateErrorCheck] = "Tidak dapat memeriksa pembaruan",
        [L.UpdateErrorMissingAsset] = "Rilis tidak berisi MicBridge.exe",
        [L.UpdateErrorChecksum] = "Tidak dapat memverifikasi checksum pembaruan",
        [L.UpdateErrorDownload] = "Tidak dapat mengunduh pembaruan",
        [L.UpdateErrorNotWritable] = "Folder program tidak dapat ditulis. Unduh rilis secara manual dari halaman rilis.",
        [L.UpdateErrorInstall] = "Tidak dapat menjalankan pemasang pembaruan",

        [L.VideoTitle] = "Kamera virtual",
        [L.VideoWaiting] = "Menunggu ponsel",
        [L.VideoStreaming] = "Video dari ponsel",
        [L.VideoUnavailableSetup] = "Tidak tersedia (jalankan MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "Tidak didukung Windows",
        [L.VideoCameraUnavailable] = "Kamera tidak tersedia",
        [L.VideoErrorNotConnected] = "Sesi audio tidak terhubung",
        [L.VideoErrorUnsupported] = "Parameter video tidak didukung",
        [L.VideoErrorProtocol] = "Bingkai video tidak valid",
        [L.AutostartTitle] = "Mulai dengan Windows",
        [L.HelpText] =
            "MicBridge — mikrofon nirkabel untuk Windows (menerima suara dari ponsel Android).\n" +
            "\n" +
            "Penggunaan: MicBridge.exe [opsi]\n" +
            "  --show, --show-panel  segera buka panel baki sistem\n" +
            "  --version             tampilkan versi lalu keluar\n" +
            "  --help                tampilkan bantuan ini\n" +
            "\n" +
            "Tanpa opsi, aplikasi berjalan di baki sistem tanpa jendela utama.\n" +
            "Menjalankannya lagi dengan --show membuka panel instans yang sedang berjalan.\n",
    });
}
