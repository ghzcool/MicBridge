using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Hi = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — सर्वर बंद",
        [L.TooltipWaiting] = "MicBridge — क्लाइंट की प्रतीक्षा",
        [L.TooltipConnected] = "MicBridge — कनेक्टेड: {0}",
        [L.TooltipError] = "MicBridge — त्रुटि",
        [L.PhoneFallback] = "फ़ोन",

        [L.HeaderWaiting] = "फ़ोन कनेक्शन की प्रतीक्षा",
        [L.HeaderConnected] = "कनेक्टेड: {0}",
        [L.HeaderError] = "सर्वर शुरू करने में त्रुटि",
        [L.HeaderServerOff] = "सर्वर बंद है",
        [L.HeaderServerStopped] = "सर्वर रुका हुआ है",

        [L.CardServer] = "सर्वर",
        [L.ServerRunningOn] = "0.0.0.0:{0} पर चल रहा है",
        [L.ServerOff] = "बंद",
        [L.ServerStopped] = "रुका हुआ",
        [L.ServerStartErrorFallback] = "सर्वर शुरू नहीं हो सका",
        [L.CardPhone] = "फ़ोन",
        [L.PhoneNotConnected] = "कनेक्ट नहीं है",
        [L.MicWaiting] = "फ़ोन की प्रतीक्षा",
        [L.MicOn] = "माइक्रोफ़ोन चालू",
        [L.MicOff] = "माइक्रोफ़ोन बंद",
        [L.CardVirtualMic] = "वर्चुअल माइक्रोफ़ोन",
        [L.CardPcAudio] = "फ़ोन स्पीकर",
        [L.PcAudioConnectPhone] = "फ़ोन कनेक्ट करें",
        [L.PcAudioUnsupported] = "यह फ़ोन इसे समर्थित नहीं करता",
        [L.PcAudioOff] = "बंद",
        [L.PcAudioOn] = "फ़ोन पर भेजा जा रहा है",
        [L.PcAudioErrorFallback] = "ध्वनि आउटपुट त्रुटि",
        [L.PcAudioUnavailableMessage] = "पीसी की ध्वनि कैप्चर शुरू नहीं हो सकी। Windows प्लेबैक डिवाइस जाँचें और फिर कोशिश करें।",
        [L.A11yPcAudioToggle] = "फ़ोन स्पीकर चालू/बंद",

        [L.CardConnection] = "कनेक्शन",
        [L.LabelIp] = "IP पता",
        [L.LabelPort] = "पोर्ट",
        [L.PortInvalid] = "पोर्ट 1024 से 65535 के बीच की संख्या होनी चाहिए",
        [L.ButtonCopy] = "कॉपी करें",
        [L.ButtonCopied] = "कॉपी हो गया",
        [L.ButtonExit] = "बाहर निकलें",

        [L.QrCaption] = "कैमरे को MicBridge ऐप की ओर करें",
        [L.QrNoAddress] = "कोई सक्रिय नेटवर्क पता नहीं",
        [L.QrServerOff] = "सर्वर बंद है",
        [L.QrServerStopped] = "सर्वर रुका हुआ है",
        [L.QrServerNotRunning] = "सर्वर चालू नहीं है",

        [L.IpNoAddresses] = "कोई पता उपलब्ध नहीं",
        [L.IpSelectAddress] = "पता चुनें",

        [L.A11yServerToggle] = "सर्वर चालू/बंद",
        [L.A11yIpSelector] = "IP पता चयन",
        [L.A11yPort] = "पोर्ट",
        [L.A11yCopy] = "IP पता और पोर्ट कॉपी करें",

        [L.PhaseVirtualMicUnavailable] = "वर्चुअल माइक्रोफ़ोन उपलब्ध नहीं",
        [L.PhaseBackendUnavailable] = "ऑडियो बैकएंड उपलब्ध नहीं",
        [L.PhaseBackendStartError] = "ऑडियो बैकएंड शुरू नहीं हो सका",
        [L.PhaseInternalError] = "सर्वर की आंतरिक त्रुटि",
        [L.BackendChecking] = "वर्चुअल माइक्रोफ़ोन जाँचा जा रहा है…",
        [L.BackendReinitializing] = "वर्चुअल माइक्रोफ़ोन फिर से शुरू हो रहा है…",
        [L.MicNotFound] = "वर्चुअल माइक्रोफ़ोन नहीं मिला। पहले MicBridge Virtual Microphone (MicBridge आर्काइव से MicBridge.Setup.exe) इंस्टॉल करें; Steam Streaming Microphone या VB-Audio Virtual Cable को विकल्प के रूप में उपयोग किया जा सकता है। फिर MicBridge को फिर से शुरू करें।",
        [L.MicOpenFailed] = "वर्चुअल माइक्रोफ़ोन नहीं खुल सका। जाँचें कि MicBridge Virtual Microphone (या वैकल्पिक Steam Streaming Microphone / VB-Audio Virtual Cable) डिवाइस सक्रिय हैं और किसी अन्य द्वारा विशेष रूप से उपयोग नहीं हो रहे हैं, फिर सर्वर को फिर से शुरू करें।",

        [L.ProtoIncompleteHeader] = "फ़्रेम हेडर अधूरा है",
        [L.ProtoBadMagic] = "अमान्य फ़्रेम magic",
        [L.ProtoUnsupportedVersion] = "असमर्थित प्रोटोकॉल संस्करण",
        [L.ProtoUnknownType] = "अज्ञात फ़्रेम प्रकार",
        [L.ProtoPayloadTooLarge] = "पेलोड बहुत बड़ा है",
        [L.HelloBadJson] = "HELLO में अमान्य JSON",
        [L.HelloNotObject] = "HELLO एक JSON ऑब्जेक्ट होना चाहिए",
        [L.HelloBadStringFields] = "HELLO के app, version और device फ़ील्ड स्ट्रिंग होने चाहिए",
        [L.HelloMissingAudioFields] = "HELLO के ऑडियो फ़ील्ड sampleRate, channels, bits और frameSamples आवश्यक हैं और पूर्णांक होने चाहिए",
        [L.HelloBadFeatures] = "HELLO का features फ़ील्ड स्ट्रिंग सरणी होना चाहिए",
        [L.HelloUnsupportedAudio] = "केवल PCM16, 48 kHz, मोनो, 960 सैंपल फ़्रेम समर्थित हैं",
        [L.ServerExpectedHello] = "HELLO फ़्रेम अपेक्षित था",
        [L.ServerBusy] = "सर्वर से पहले से ही दूसरा फ़ोन कनेक्टेड है",
        [L.ServerVirtualMicUnavailable] = "वर्चुअल माइक्रोफ़ोन उपलब्ध नहीं है",
        [L.ServerUnsupportedFeature] = "pcAudio सुविधा पर बातचीत नहीं हुई",
        [L.ServerBadSpeaker] = "SPEAKER फ़्रेम में 1 बाइट होना चाहिए: 0x00 या 0x01",
        [L.ServerBadAudioLength] = "AUDIO फ़्रेम में ठीक 1920 बाइट होने चाहिए",
        [L.ServerBadState] = "STATE फ़्रेम में 1 बाइट होना चाहिए: 0x00 या 0x01",
        [L.ServerBadPong] = "PONG फ़्रेम में पेलोड नहीं होना चाहिए",
        [L.ServerUnexpectedFrame] = "क्लाइंट से अप्रत्याशित फ़्रेम प्रकार {0}",
        [L.ServerClientTimeout] = "क्लाइंट जवाब नहीं दे रहा",
        [L.ServerBindInUse] = "पोर्ट {0} पर सर्वर शुरू नहीं हो सका: पोर्ट {0} पहले से ही किसी अन्य प्रोग्राम द्वारा उपयोग में है",
        [L.ServerBindFailed] = "पोर्ट {0} पर सर्वर शुरू नहीं हो सका: {1}",

        [L.QrErrEmpty] = "खाली स्ट्रिंग",
        [L.QrErrFormat] = "micbridge://connect?... या IP:PORT अपेक्षित है",
        [L.QrErrNoHost] = "कोई पता नहीं दिया गया",
        [L.QrErrPortRange] = "पोर्ट 1 से 65535 के बीच की संख्या होनी चाहिए",
        [L.QrErrScheme] = "असमर्थित लिंक स्कीम",
        [L.QrErrAction] = "लिंक में अज्ञात क्रिया",
        [L.QrErrVersion] = "असमर्थित QR कोड संस्करण",
        [L.QrErrNoIp] = "QR कोड में IP पता नहीं है",

        [L.UpdateTitle] = "अपडेट",
        [L.UpdateCheck] = "अपडेट जांचें",
        [L.UpdateChecking] = "जाँच हो रही है…",
        [L.UpdateUpToDate] = "नवीनतम संस्करण स्थापित है",
        [L.UpdateAvailable] = "अपडेट v{0} उपलब्ध है",
        [L.UpdateInstall] = "इंस्टॉल करें",
        [L.UpdateDownloading] = "डाउनलोड हो रहा है… {0}%",
        [L.UpdateRestarting] = "अपडेट के लिए पुनः आरंभ…",
        [L.UpdateIdle] = "वर्तमान संस्करण v{0}",
        [L.UpdateOpenRelease] = "रिलीज़ खोलें",
        [L.UpdateErrorCheck] = "अपडेट जांचे नहीं जा सके",
        [L.UpdateErrorMissingAsset] = "रिलीज़ में MicBridge.exe नहीं है",
        [L.UpdateErrorChecksum] = "अपडेट चेकसम सत्यापित नहीं हो सका",
        [L.UpdateErrorDownload] = "अपडेट डाउनलोड नहीं हो सका",
        [L.UpdateErrorNotWritable] = "प्रोग्राम फ़ोल्डर में लिखा नहीं जा सकता। रिलीज़ पृष्ठ से मैन्युअल रूप से डाउनलोड करें।",
        [L.UpdateErrorInstall] = "अपडेट इंस्टॉलर प्रारंभ नहीं हो सका",

        [L.VideoTitle] = "वर्चुअल कैमरा",
        [L.VideoWaiting] = "फ़ोन की प्रतीक्षा",
        [L.VideoStreaming] = "फ़ोन से वीडियो",
        [L.VideoUnavailableSetup] = "अनुपलब्ध (MicBridge.Setup.exe चलाएँ)",
        [L.VideoUnsupported] = "Windows द्वारा समर्थित नहीं",
        [L.VideoCameraUnavailable] = "कैमरा अनुपलब्ध",
        [L.VideoErrorNotConnected] = "ऑडियो सत्र कनेक्ट नहीं है",
        [L.VideoErrorUnsupported] = "असमर्थित वीडियो पैरामीटर",
        [L.VideoErrorProtocol] = "अमान्य वीडियो फ़्रेम",
        [L.AutostartTitle] = "Windows के साथ शुरू करें",
        [L.HelpText] =
            "MicBridge — Windows के लिए वायरलेस माइक्रोफ़ोन (Android फ़ोन से ध्वनि प्राप्त करता है)।\n" +
            "\n" +
            "उपयोग: MicBridge.exe [विकल्प]\n" +
            "  --show, --show-panel  ट्रे पैनल तुरंत खोलें\n" +
            "  --version             संस्करण दिखाकर बाहर निकलें\n" +
            "  --help                यह सहायता दिखाएँ\n" +
            "\n" +
            "बिना विकल्प के ऐप मुख्य विंडो के बिना सिस्टम ट्रे में शुरू होता है।\n" +
            "--show के साथ फिर से चलाने पर चल रहे इंस्टेंस का पैनल खुलता है।\n",
    });
}
