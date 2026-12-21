using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Ja = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — サーバー停止中",
        [L.TooltipWaiting] = "MicBridge — クライアント待機中",
        [L.TooltipConnected] = "MicBridge — 接続済み: {0}",
        [L.TooltipError] = "MicBridge — エラー",
        [L.PhoneFallback] = "スマートフォン",

        [L.HeaderWaiting] = "スマートフォンの接続を待機中",
        [L.HeaderConnected] = "接続済み: {0}",
        [L.HeaderError] = "サーバーの起動エラー",
        [L.HeaderServerOff] = "サーバー停止中",
        [L.HeaderServerStopped] = "サーバー停止済み",

        [L.CardServer] = "サーバー",
        [L.ServerRunningOn] = "0.0.0.0:{0} で実行中",
        [L.ServerOff] = "オフ",
        [L.ServerStopped] = "停止中",
        [L.ServerStartErrorFallback] = "サーバーを起動できませんでした",
        [L.CardPhone] = "スマートフォン",
        [L.PhoneNotConnected] = "未接続",
        [L.MicWaiting] = "スマートフォンを待機中",
        [L.MicOn] = "マイク オン",
        [L.MicOff] = "マイク オフ",
        [L.CardVirtualMic] = "仮想マイク",
        [L.CardPcAudio] = "スマートフォンのスピーカー",
        [L.PcAudioConnectPhone] = "スマートフォンを接続してください",
        [L.PcAudioUnsupported] = "このスマートフォンは非対応です",
        [L.PcAudioOff] = "オフ",
        [L.PcAudioOn] = "スマートフォンへ送信中",
        [L.PcAudioErrorFallback] = "音声出力エラー",
        [L.PcAudioUnavailableMessage] = "PC の音声キャプチャを開始できませんでした。Windows の再生デバイスを確認して、もう一度お試しください。",
        [L.A11yPcAudioToggle] = "スマートフォンスピーカー オン/オフ",

        [L.CardConnection] = "接続",
        [L.LabelIp] = "IP アドレス",
        [L.LabelPort] = "ポート",
        [L.PortInvalid] = "ポートは 1024～65535 の数字で入力してください",
        [L.ButtonCopy] = "コピー",
        [L.ButtonCopied] = "コピーしました",
        [L.ButtonExit] = "終了",

        [L.QrCaption] = "MicBridge アプリでカメラを向けてください",
        [L.QrNoAddress] = "有効なネットワークアドレスがありません",
        [L.QrServerOff] = "サーバー停止中",
        [L.QrServerStopped] = "サーバー停止済み",
        [L.QrServerNotRunning] = "サーバー未起動",

        [L.IpNoAddresses] = "利用可能なアドレスがありません",
        [L.IpSelectAddress] = "アドレスを選択",

        [L.A11yServerToggle] = "サーバー オン/オフ",
        [L.A11yIpSelector] = "IP アドレスの選択",
        [L.A11yPort] = "ポート",
        [L.A11yCopy] = "IP アドレスとポートをコピー",

        [L.PhaseVirtualMicUnavailable] = "仮想マイクを利用できません",
        [L.PhaseBackendUnavailable] = "オーディオバックエンドを利用できません",
        [L.PhaseBackendStartError] = "オーディオバックエンドを起動できませんでした",
        [L.PhaseInternalError] = "サーバー内部エラー",
        [L.BackendChecking] = "仮想マイクを確認中…",
        [L.BackendReinitializing] = "仮想マイクを再初期化中…",
        [L.MicNotFound] = "仮想マイクが見つかりません。まず MicBridge Virtual Microphone（MicBridge アーカイブ内の MicBridge.Setup.exe）をインストールしてください。代替として Steam Streaming Microphone または VB-Audio Virtual Cable も使用できます。その後、MicBridge を再起動してください。",
        [L.MicOpenFailed] = "仮想マイクを開けませんでした。MicBridge Virtual Microphone（または予備の Steam Streaming Microphone / VB-Audio Virtual Cable）のデバイスが有効で、排他使用されていないことを確認してから、サーバーを再起動してください。",

        [L.ProtoIncompleteHeader] = "フレームヘッダーが不完全です",
        [L.ProtoBadMagic] = "フレームの magic が不正です",
        [L.ProtoUnsupportedVersion] = "サポートされていないプロトコルバージョンです",
        [L.ProtoUnknownType] = "不明なフレームタイプです",
        [L.ProtoPayloadTooLarge] = "ペイロードが大きすぎます",
        [L.HelloBadJson] = "HELLO の JSON が不正です",
        [L.HelloNotObject] = "HELLO は JSON オブジェクトである必要があります",
        [L.HelloBadStringFields] = "HELLO の app、version、device は文字列である必要があります",
        [L.HelloMissingAudioFields] = "HELLO のオーディオフィールド sampleRate、channels、bits、frameSamples は必須で、整数である必要があります",
        [L.HelloBadFeatures] = "HELLO の features フィールドは文字列の配列である必要があります",
        [L.HelloUnsupportedAudio] = "対応形式は PCM16、48 kHz、モノラル、960 サンプル/フレームのみです",
        [L.ServerExpectedHello] = "HELLO フレームが必要です",
        [L.ServerBusy] = "別のスマートフォンがすでにサーバーに接続されています",
        [L.ServerVirtualMicUnavailable] = "仮想マイクを利用できません",
        [L.ServerUnsupportedFeature] = "pcAudio 機能はネゴシエートされていません",
        [L.ServerBadSpeaker] = "SPEAKER フレームは 1 バイト（0x00 または 0x01）である必要があります",
        [L.ServerBadAudioLength] = "AUDIO フレームはちょうど 1920 バイトである必要があります",
        [L.ServerBadState] = "STATE フレームは 1 バイト（0x00 または 0x01）である必要があります",
        [L.ServerBadPong] = "PONG フレームにペイロードを含めることはできません",
        [L.ServerUnexpectedFrame] = "クライアントから予期しないフレームタイプ {0} を受信しました",
        [L.ServerClientTimeout] = "クライアントが応答しません",
        [L.ServerBindInUse] = "ポート {0} でサーバーを起動できませんでした: ポート {0} は別のプログラムで使用中です",
        [L.ServerBindFailed] = "ポート {0} でサーバーを起動できませんでした: {1}",

        [L.QrErrEmpty] = "文字列が空です",
        [L.QrErrFormat] = "micbridge://connect?... または IP:PORT が必要です",
        [L.QrErrNoHost] = "アドレスが指定されていません",
        [L.QrErrPortRange] = "ポートは 1～65535 の数字で入力してください",
        [L.QrErrScheme] = "サポートされていないリンクスキームです",
        [L.QrErrAction] = "リンクのアクションが不明です",
        [L.QrErrVersion] = "サポートされていない QR コードバージョンです",
        [L.QrErrNoIp] = "QR コードに IP アドレスが含まれていません",

        [L.UpdateTitle] = "アップデート",
        [L.UpdateCheck] = "更新を確認",
        [L.UpdateChecking] = "確認中…",
        [L.UpdateUpToDate] = "最新バージョンがインストールされています",
        [L.UpdateAvailable] = "アップデート v{0} が利用可能",
        [L.UpdateInstall] = "インストール",
        [L.UpdateDownloading] = "ダウンロード中… {0}%",
        [L.UpdateRestarting] = "アップデートのため再起動中…",
        [L.UpdateIdle] = "現在のバージョン v{0}",
        [L.UpdateOpenRelease] = "リリースを開く",
        [L.UpdateErrorCheck] = "アップデートを確認できませんでした",
        [L.UpdateErrorMissingAsset] = "リリースに MicBridge.exe がありません",
        [L.UpdateErrorChecksum] = "アップデートのチェックサムを検証できませんでした",
        [L.UpdateErrorDownload] = "アップデートをダウンロードできませんでした",
        [L.UpdateErrorNotWritable] = "プログラムのフォルダーに書き込めません。リリースページから手動でダウンロードしてください。",
        [L.UpdateErrorInstall] = "アップデートインストーラーを起動できませんでした",

        [L.VideoTitle] = "仮想カメラ",
        [L.VideoWaiting] = "電話待機中",
        [L.VideoStreaming] = "電話からの映像",
        [L.VideoUnavailableSetup] = "利用不可（MicBridge.Setup.exe を実行）",
        [L.VideoUnsupported] = "Windows では未対応",
        [L.VideoCameraUnavailable] = "カメラ利用不可",
        [L.VideoErrorNotConnected] = "オーディオセッションが接続されていません",
        [L.VideoErrorUnsupported] = "未対応のビデオパラメータ",
        [L.VideoErrorProtocol] = "無効なビデオフレーム",
        [L.AutostartTitle] = "Windows で起動",
        [L.HelpText] =
            "MicBridge — Windows 向けワイヤレスマイク（Android スマートフォンの音声を受信します）。\n" +
            "\n" +
            "使い方: MicBridge.exe [オプション]\n" +
            "  --show, --show-panel  トレイパネルをすぐに開く\n" +
            "  --version             バージョンを表示して終了\n" +
            "  --help                このヘルプを表示\n" +
            "\n" +
            "オプションなしで起動すると、メインウィンドウなしでシステムトレイに常駐します。\n" +
            "--show を付けて再実行すると、実行中のインスタンスのパネルが開きます。\n",
    });
}
