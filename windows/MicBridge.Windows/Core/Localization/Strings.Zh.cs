using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Zh = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — 服务器已关闭",
        [L.TooltipWaiting] = "MicBridge — 等待客户端",
        [L.TooltipConnected] = "MicBridge — 已连接：{0}",
        [L.TooltipError] = "MicBridge — 错误",
        [L.PhoneFallback] = "手机",

        [L.HeaderWaiting] = "等待手机连接",
        [L.HeaderConnected] = "已连接：{0}",
        [L.HeaderError] = "服务器启动失败",
        [L.HeaderServerOff] = "服务器已关闭",
        [L.HeaderServerStopped] = "服务器已停止",

        [L.CardServer] = "服务器",
        [L.ServerRunningOn] = "运行于 0.0.0.0:{0}",
        [L.ServerOff] = "已关闭",
        [L.ServerStopped] = "已停止",
        [L.ServerStartErrorFallback] = "无法启动服务器",
        [L.CardPhone] = "手机",
        [L.PhoneNotConnected] = "未连接",
        [L.MicWaiting] = "等待手机",
        [L.MicOn] = "麦克风已开启",
        [L.MicOff] = "麦克风已关闭",
        [L.CardVirtualMic] = "虚拟麦克风",
        [L.CardPcAudio] = "手机扬声器",
        [L.PcAudioConnectPhone] = "请连接手机",
        [L.PcAudioUnsupported] = "此手机不支持",
        [L.PcAudioOff] = "已关闭",
        [L.PcAudioOn] = "正在发送到手机",
        [L.PcAudioErrorFallback] = "声音输出错误",
        [L.PcAudioUnavailableMessage] = "无法启动电脑声音捕获。请检查 Windows 播放设备后重试。",
        [L.A11yPcAudioToggle] = "手机扬声器开关",

        [L.CardConnection] = "连接",
        [L.LabelIp] = "IP 地址",
        [L.LabelPort] = "端口",
        [L.PortInvalid] = "端口必须是 1024 到 65535 之间的数字",
        [L.ButtonCopy] = "复制",
        [L.ButtonCopied] = "已复制",
        [L.ButtonExit] = "退出",

        [L.QrCaption] = "请用 MicBridge 应用扫描此二维码",
        [L.QrNoAddress] = "没有活动的网络地址",
        [L.QrServerOff] = "服务器已关闭",
        [L.QrServerStopped] = "服务器已停止",
        [L.QrServerNotRunning] = "服务器未运行",

        [L.IpNoAddresses] = "没有可用的地址",
        [L.IpSelectAddress] = "选择地址",

        [L.A11yServerToggle] = "服务器开关",
        [L.A11yIpSelector] = "选择 IP 地址",
        [L.A11yPort] = "端口",
        [L.A11yCopy] = "复制 IP 地址和端口",

        [L.PhaseVirtualMicUnavailable] = "虚拟麦克风不可用",
        [L.PhaseBackendUnavailable] = "音频后端不可用",
        [L.PhaseBackendStartError] = "无法启动音频后端",
        [L.PhaseInternalError] = "服务器内部错误",
        [L.BackendChecking] = "正在检查虚拟麦克风…",
        [L.BackendReinitializing] = "正在重新初始化虚拟麦克风…",
        [L.MicNotFound] = "未找到虚拟麦克风。请先安装 MicBridge Virtual Microphone（MicBridge 压缩包中的 MicBridge.Setup.exe）；也可使用 Steam Streaming Microphone 或 VB-Audio Virtual Cable 作为备用。然后重新启动 MicBridge。",
        [L.MicOpenFailed] = "无法打开虚拟麦克风。请检查 MicBridge Virtual Microphone（或备用 Steam Streaming Microphone / VB-Audio Virtual Cable）设备是否已启用且未被独占使用，然后重新启动服务器。",

        [L.ProtoIncompleteHeader] = "帧头不完整",
        [L.ProtoBadMagic] = "帧 magic 无效",
        [L.ProtoUnsupportedVersion] = "不支持的协议版本",
        [L.ProtoUnknownType] = "未知的帧类型",
        [L.ProtoPayloadTooLarge] = "负载过大",
        [L.HelloBadJson] = "HELLO 中的 JSON 无效",
        [L.HelloNotObject] = "HELLO 必须是 JSON 对象",
        [L.HelloBadStringFields] = "HELLO 的 app、version 和 device 字段必须是字符串",
        [L.HelloMissingAudioFields] = "HELLO 的音频字段 sampleRate、channels、bits 和 frameSamples 为必填项且必须是整数",
        [L.HelloBadFeatures] = "HELLO 的 features 字段必须是字符串数组",
        [L.HelloUnsupportedAudio] = "仅支持 PCM16、48 kHz、单声道、每帧 960 个采样",
        [L.ServerExpectedHello] = "应收到 HELLO 帧",
        [L.ServerBusy] = "服务器已连接另一部手机",
        [L.ServerVirtualMicUnavailable] = "虚拟麦克风不可用",
        [L.ServerUnsupportedFeature] = "未协商 pcAudio 功能",
        [L.ServerBadSpeaker] = "SPEAKER 帧必须包含 1 字节：0x00 或 0x01",
        [L.ServerBadAudioLength] = "AUDIO 帧必须正好包含 1920 字节",
        [L.ServerBadState] = "STATE 帧必须包含 1 字节：0x00 或 0x01",
        [L.ServerBadPong] = "PONG 帧不能包含负载",
        [L.ServerUnexpectedFrame] = "收到客户端意外的帧类型 {0}",
        [L.ServerClientTimeout] = "客户端无响应",
        [L.ServerBindInUse] = "无法在端口 {0} 上启动服务器：端口 {0} 已被其他程序占用",
        [L.ServerBindFailed] = "无法在端口 {0} 上启动服务器：{1}",

        [L.QrErrEmpty] = "字符串为空",
        [L.QrErrFormat] = "应为 micbridge://connect?... 或 IP:PORT",
        [L.QrErrNoHost] = "未指定地址",
        [L.QrErrPortRange] = "端口必须是 1 到 65535 之间的数字",
        [L.QrErrScheme] = "不支持的链接协议",
        [L.QrErrAction] = "链接中的操作未知",
        [L.QrErrVersion] = "不支持的二维码版本",
        [L.QrErrNoIp] = "二维码中没有 IP 地址",

        [L.UpdateTitle] = "更新",
        [L.UpdateCheck] = "检查更新",
        [L.UpdateChecking] = "检查中…",
        [L.UpdateUpToDate] = "已安装最新版本",
        [L.UpdateAvailable] = "有可用更新 v{0}",
        [L.UpdateInstall] = "安装",
        [L.UpdateDownloading] = "下载中… {0}%",
        [L.UpdateRestarting] = "正在重启以更新…",
        [L.UpdateIdle] = "当前版本 v{0}",
        [L.UpdateOpenRelease] = "打开发布页",
        [L.UpdateErrorCheck] = "无法检查更新",
        [L.UpdateErrorMissingAsset] = "发布中缺少 MicBridge.exe",
        [L.UpdateErrorChecksum] = "无法验证更新校验和",
        [L.UpdateErrorDownload] = "无法下载更新",
        [L.UpdateErrorNotWritable] = "程序文件夹不可写。请从发布页面手动下载版本。",
        [L.UpdateErrorInstall] = "无法启动更新安装程序",

        [L.VideoTitle] = "虚拟摄像头",
        [L.VideoWaiting] = "等待手机",
        [L.VideoStreaming] = "手机视频",
        [L.VideoUnavailableSetup] = "不可用（请运行 MicBridge.Setup.exe）",
        [L.VideoUnsupported] = "Windows 不支持",
        [L.VideoCameraUnavailable] = "摄像头不可用",
        [L.VideoErrorNotConnected] = "音频会话未连接",
        [L.VideoErrorUnsupported] = "不支持的视频参数",
        [L.VideoErrorProtocol] = "无效的视频帧",
        [L.AutostartTitle] = "随 Windows 启动",
        [L.HelpText] =
            "MicBridge — Windows 无线麦克风（接收 Android 手机的声音）。\n" +
            "\n" +
            "用法：MicBridge.exe [选项]\n" +
            "  --show, --show-panel  立即打开托盘面板\n" +
            "  --version             显示版本并退出\n" +
            "  --help                显示此帮助\n" +
            "\n" +
            "不带选项时，应用在系统托盘中启动，无主窗口。\n" +
            "再次使用 --show 运行会打开正在运行实例的面板。\n",
    });
}
