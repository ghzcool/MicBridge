using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Ko = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — 서버 꺼짐",
        [L.TooltipWaiting] = "MicBridge — 클라이언트 대기 중",
        [L.TooltipConnected] = "MicBridge — 연결됨: {0}",
        [L.TooltipError] = "MicBridge — 오류",
        [L.PhoneFallback] = "휴대폰",

        [L.HeaderWaiting] = "휴대폰 연결 대기 중",
        [L.HeaderConnected] = "연결됨: {0}",
        [L.HeaderError] = "서버 시작 오류",
        [L.HeaderServerOff] = "서버 꺼짐",
        [L.HeaderServerStopped] = "서버 중지됨",

        [L.CardServer] = "서버",
        [L.ServerRunningOn] = "0.0.0.0:{0}에서 실행 중",
        [L.ServerOff] = "꺼짐",
        [L.ServerStopped] = "중지됨",
        [L.ServerStartErrorFallback] = "서버를 시작할 수 없습니다",
        [L.CardPhone] = "휴대폰",
        [L.PhoneNotConnected] = "연결 안 됨",
        [L.MicWaiting] = "휴대폰 대기 중",
        [L.MicOn] = "마이크 켜짐",
        [L.MicOff] = "마이크 꺼짐",
        [L.CardVirtualMic] = "가상 마이크",
        [L.CardPcAudio] = "휴대폰 스피커",
        [L.PcAudioConnectPhone] = "휴대폰을 연결하세요",
        [L.PcAudioUnsupported] = "이 휴대폰에서는 지원되지 않음",
        [L.PcAudioOff] = "꺼짐",
        [L.PcAudioOn] = "휴대폰으로 전송 중",
        [L.PcAudioErrorFallback] = "소리 전송 오류",
        [L.PcAudioUnavailableMessage] = "PC 소리 캡처를 시작할 수 없습니다. Windows 재생 장치를 확인한 후 다시 시도하세요.",
        [L.A11yPcAudioToggle] = "휴대폰 스피커 켜기/끄기",

        [L.CardConnection] = "연결",
        [L.LabelIp] = "IP 주소",
        [L.LabelPort] = "포트",
        [L.PortInvalid] = "포트는 1024~65535 사이의 숫자여야 합니다",
        [L.ButtonCopy] = "복사",
        [L.ButtonCopied] = "복사됨",
        [L.ButtonExit] = "종료",

        [L.QrCaption] = "MicBridge 앱으로 QR 코드를 스캔하세요",
        [L.QrNoAddress] = "활성 네트워크 주소 없음",
        [L.QrServerOff] = "서버 꺼짐",
        [L.QrServerStopped] = "서버 중지됨",
        [L.QrServerNotRunning] = "서버가 실행되지 않음",

        [L.IpNoAddresses] = "사용 가능한 주소 없음",
        [L.IpSelectAddress] = "주소 선택",

        [L.A11yServerToggle] = "서버 켜기/끄기",
        [L.A11yIpSelector] = "IP 주소 선택",
        [L.A11yPort] = "포트",
        [L.A11yCopy] = "IP 주소와 포트 복사",

        [L.PhaseVirtualMicUnavailable] = "가상 마이크를 사용할 수 없습니다",
        [L.PhaseBackendUnavailable] = "오디오 백엔드를 사용할 수 없습니다",
        [L.PhaseBackendStartError] = "오디오 백엔드를 시작할 수 없습니다",
        [L.PhaseInternalError] = "서버 내부 오류",
        [L.BackendChecking] = "가상 마이크 확인 중…",
        [L.BackendReinitializing] = "가상 마이크 다시 초기화 중…",
        [L.MicNotFound] = "가상 마이크를 찾을 수 없습니다. 먼저 MicBridge Virtual Microphone(MicBridge 아카이브의 MicBridge.Setup.exe)을 설치하세요. Steam Streaming Microphone 또는 VB-Audio Virtual Cable을 대체 수단으로 사용할 수 있습니다. 그런 다음 MicBridge를 다시 시작하세요.",
        [L.MicOpenFailed] = "가상 마이크를 열 수 없습니다. MicBridge Virtual Microphone(또는 대체 Steam Streaming Microphone / VB-Audio Virtual Cable) 장치가 활성 상태이고 단독 사용 중이 아닌지 확인한 후 서버를 다시 시작하세요.",

        [L.ProtoIncompleteHeader] = "프레임 헤더가 불완전합니다",
        [L.ProtoBadMagic] = "잘못된 프레임 magic입니다",
        [L.ProtoUnsupportedVersion] = "지원하지 않는 프로토콜 버전입니다",
        [L.ProtoUnknownType] = "알 수 없는 프레임 유형입니다",
        [L.ProtoPayloadTooLarge] = "페이로드가 너무 큽니다",
        [L.HelloBadJson] = "HELLO의 JSON이 잘못되었습니다",
        [L.HelloNotObject] = "HELLO는 JSON 객체여야 합니다",
        [L.HelloBadStringFields] = "HELLO의 app, version, device 필드는 문자열이어야 합니다",
        [L.HelloMissingAudioFields] = "HELLO의 오디오 필드 sampleRate, channels, bits, frameSamples는 필수이며 정수여야 합니다",
        [L.HelloBadFeatures] = "HELLO의 features 필드는 문자열 배열이어야 합니다",
        [L.HelloUnsupportedAudio] = "PCM16, 48kHz, 모노, 960샘플 프레임만 지원합니다",
        [L.ServerExpectedHello] = "HELLO 프레임이 필요합니다",
        [L.ServerBusy] = "이미 다른 휴대폰이 서버에 연결되어 있습니다",
        [L.ServerVirtualMicUnavailable] = "가상 마이크를 사용할 수 없습니다",
        [L.ServerUnsupportedFeature] = "pcAudio 기능이 협상되지 않았습니다",
        [L.ServerBadSpeaker] = "SPEAKER 프레임은 1바이트(0x00 또는 0x01)여야 합니다",
        [L.ServerBadAudioLength] = "AUDIO 프레임은 정확히 1920바이트여야 합니다",
        [L.ServerBadState] = "STATE 프레임은 1바이트(0x00 또는 0x01)여야 합니다",
        [L.ServerBadPong] = "PONG 프레임에는 페이로드가 없어야 합니다",
        [L.ServerUnexpectedFrame] = "클라이언트에서 예기치 않은 프레임 유형 {0}을(를) 받았습니다",
        [L.ServerClientTimeout] = "클라이언트가 응답하지 않습니다",
        [L.ServerBindInUse] = "포트 {0}에서 서버를 시작할 수 없습니다: 포트 {0}이(가) 다른 프로그램에서 사용 중입니다",
        [L.ServerBindFailed] = "포트 {0}에서 서버를 시작할 수 없습니다: {1}",

        [L.QrErrEmpty] = "빈 문자열입니다",
        [L.QrErrFormat] = "micbridge://connect?... 또는 IP:PORT 형식이 필요합니다",
        [L.QrErrNoHost] = "주소가 지정되지 않았습니다",
        [L.QrErrPortRange] = "포트는 1~65535 사이의 숫자여야 합니다",
        [L.QrErrScheme] = "지원하지 않는 링크 스킴입니다",
        [L.QrErrAction] = "링크에 알 수 없는 작업이 있습니다",
        [L.QrErrVersion] = "지원하지 않는 QR 코드 버전입니다",
        [L.QrErrNoIp] = "QR 코드에 IP 주소가 없습니다",

        [L.UpdateTitle] = "업데이트",
        [L.UpdateCheck] = "업데이트 확인",
        [L.UpdateChecking] = "확인 중…",
        [L.UpdateUpToDate] = "최신 버전이 설치되어 있습니다",
        [L.UpdateAvailable] = "업데이트 v{0} 사용 가능",
        [L.UpdateInstall] = "설치",
        [L.UpdateDownloading] = "다운로드 중… {0}%",
        [L.UpdateRestarting] = "업데이트를 위해 다시 시작 중…",
        [L.UpdateIdle] = "현재 버전 v{0}",
        [L.UpdateOpenRelease] = "릴리스 열기",
        [L.UpdateErrorCheck] = "업데이트를 확인할 수 없습니다",
        [L.UpdateErrorMissingAsset] = "릴리스에 MicBridge.exe가 없습니다",
        [L.UpdateErrorChecksum] = "업데이트 체크섬을 확인할 수 없습니다",
        [L.UpdateErrorDownload] = "업데이트를 다운로드할 수 없습니다",
        [L.UpdateErrorNotWritable] = "프로그램 폴더에 쓸 수 없습니다. 릴리스 페이지에서 수동으로 다운로드하세요.",
        [L.UpdateErrorInstall] = "업데이트 설치 프로그램을 시작할 수 없습니다",

        [L.VideoTitle] = "가상 카메라",
        [L.VideoWaiting] = "휴대폰 대기 중",
        [L.VideoStreaming] = "휴대폰 영상",
        [L.VideoUnavailableSetup] = "사용 불가(MicBridge.Setup.exe 실행)",
        [L.VideoUnsupported] = "Windows에서 지원되지 않음",
        [L.VideoCameraUnavailable] = "카메라 사용 불가",
        [L.VideoErrorNotConnected] = "오디오 세션이 연결되지 않았습니다",
        [L.VideoErrorUnsupported] = "지원되지 않는 비디오 매개변수",
        [L.VideoErrorProtocol] = "잘못된 비디오 프레임",
        [L.AutostartTitle] = "Windows 시작 시 실행",
        [L.HelpText] =
            "MicBridge — Windows용 무선 마이크(Android 휴대폰의 소리를 수신).\n" +
            "\n" +
            "사용법: MicBridge.exe [옵션]\n" +
            "  --show, --show-panel  트레이 패널을 즉시 열기\n" +
            "  --version             버전을 표시하고 종료\n" +
            "  --help                이 도움말 표시\n" +
            "\n" +
            "옵션 없이 실행하면 기본 창 없이 시스템 트레이에서 시작합니다.\n" +
            "--show와 함께 다시 실행하면 실행 중인 인스턴스의 패널이 열립니다.\n",
    });
}
