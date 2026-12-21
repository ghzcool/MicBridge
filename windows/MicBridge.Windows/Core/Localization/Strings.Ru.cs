using System.Collections.Frozen;

namespace MicBridge.Core.Localization;

internal static partial class Strings
{
    public static readonly FrozenDictionary<string, string> Ru = Create(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [L.TooltipDisconnected] = "MicBridge — сервер выключен",
        [L.TooltipWaiting] = "MicBridge — ожидание клиента",
        [L.TooltipConnected] = "MicBridge — подключён: {0}",
        [L.TooltipError] = "MicBridge — ошибка",
        [L.PhoneFallback] = "телефон",

        [L.HeaderWaiting] = "Ожидание подключения телефона",
        [L.HeaderConnected] = "Подключён: {0}",
        [L.HeaderError] = "Ошибка запуска сервера",
        [L.HeaderServerOff] = "Сервер выключен",
        [L.HeaderServerStopped] = "Сервер остановлен",

        [L.CardServer] = "Сервер",
        [L.ServerRunningOn] = "Запущен на 0.0.0.0:{0}",
        [L.ServerOff] = "Выключен",
        [L.ServerStopped] = "Остановлен",
        [L.ServerStartErrorFallback] = "Не удалось запустить сервер",
        [L.CardPhone] = "Телефон",
        [L.PhoneNotConnected] = "Не подключён",
        [L.MicWaiting] = "Ожидание телефона",
        [L.MicOn] = "Микрофон включён",
        [L.MicOff] = "Микрофон выключен",
        [L.CardVirtualMic] = "Виртуальный микрофон",
        [L.CardPcAudio] = "Звук на телефон",
        [L.PcAudioConnectPhone] = "Подключите телефон",
        [L.PcAudioUnsupported] = "Недоступно для этого телефона",
        [L.PcAudioOff] = "Выключен",
        [L.PcAudioOn] = "Передаётся на телефон",
        [L.PcAudioErrorFallback] = "Ошибка передачи звука",
        [L.PcAudioUnavailableMessage] = "Не удалось запустить захват звука компьютера. Проверьте устройство воспроизведения Windows и повторите попытку.",
        [L.A11yPcAudioToggle] = "Звук на телефон вкл/выкл",

        [L.CardConnection] = "Подключение",
        [L.LabelIp] = "IP-адрес",
        [L.LabelPort] = "Порт",
        [L.PortInvalid] = "Порт должен быть числом от 1024 до 65535",
        [L.ButtonCopy] = "Копировать",
        [L.ButtonCopied] = "Скопировано",
        [L.ButtonExit] = "Выход",

        [L.QrCaption] = "Наведите камеру в приложении MicBridge",
        [L.QrNoAddress] = "Нет активного сетевого адреса",
        [L.QrServerOff] = "Сервер выключен",
        [L.QrServerStopped] = "Сервер остановлен",
        [L.QrServerNotRunning] = "Сервер не запущен",

        [L.IpNoAddresses] = "Нет доступных адресов",
        [L.IpSelectAddress] = "Выберите адрес",

        [L.A11yServerToggle] = "Сервер вкл/выкл",
        [L.A11yIpSelector] = "Выбор IP-адреса",
        [L.A11yPort] = "Порт",
        [L.A11yCopy] = "Копировать IP-адрес и порт",

        [L.PhaseVirtualMicUnavailable] = "Виртуальный микрофон недоступен",
        [L.PhaseBackendUnavailable] = "Аудиобэкенд недоступен",
        [L.PhaseBackendStartError] = "Не удалось запустить аудиобэкенд",
        [L.PhaseInternalError] = "Внутренняя ошибка сервера",
        [L.BackendChecking] = "Проверка виртуального микрофона…",
        [L.BackendReinitializing] = "Переинициализация виртуального микрофона…",
        [L.MicNotFound] = "Виртуальный микрофон не найден. Сначала установите MicBridge Virtual Microphone (MicBridge.Setup.exe из архива MicBridge); Steam Streaming Microphone или VB-Audio Virtual Cable можно использовать как резерв. Затем перезапустите MicBridge.",
        [L.MicOpenFailed] = "Не удалось открыть виртуальный микрофон. Проверьте, что устройства MicBridge Virtual Microphone (или резервные Steam Streaming Microphone / VB-Audio Virtual Cable) включены и не используются монопольно, и перезапустите сервер.",

        [L.ProtoIncompleteHeader] = "Неполный заголовок кадра",
        [L.ProtoBadMagic] = "Неверный magic кадра",
        [L.ProtoUnsupportedVersion] = "Неподдерживаемая версия протокола",
        [L.ProtoUnknownType] = "Неизвестный тип кадра",
        [L.ProtoPayloadTooLarge] = "Слишком большая длина полезной нагрузки",
        [L.HelloBadJson] = "Некорректный JSON в HELLO",
        [L.HelloNotObject] = "HELLO должен быть JSON-объектом",
        [L.HelloBadStringFields] = "Поля app, version, device в HELLO должны быть строками",
        [L.HelloMissingAudioFields] = "Аудиополя sampleRate, channels, bits, frameSamples обязательны и должны быть целыми числами",
        [L.HelloBadFeatures] = "Поле features в HELLO должно быть массивом строк",
        [L.HelloUnsupportedAudio] = "Поддерживается только PCM16, 48 кГц, моно, кадры по 960 сэмплов",
        [L.ServerExpectedHello] = "Ожидался кадр HELLO",
        [L.ServerBusy] = "К серверу уже подключён другой телефон",
        [L.ServerVirtualMicUnavailable] = "Виртуальный микрофон недоступен",
        [L.ServerUnsupportedFeature] = "Возможность pcAudio не согласована",
        [L.ServerBadSpeaker] = "Кадр SPEAKER должен содержать 1 байт: 0x00 или 0x01",
        [L.ServerBadAudioLength] = "Кадр AUDIO должен содержать ровно 1920 байт",
        [L.ServerBadState] = "Кадр STATE должен содержать 1 байт: 0x00 или 0x01",
        [L.ServerBadPong] = "Кадр PONG не должен содержать payload",
        [L.ServerUnexpectedFrame] = "Неожиданный тип кадра {0} от клиента",
        [L.ServerClientTimeout] = "Клиент не отвечает",
        [L.ServerBindInUse] = "Не удалось запустить сервер на порту {0}: порт {0} уже используется другой программой",
        [L.ServerBindFailed] = "Не удалось запустить сервер на порту {0}: {1}",

        [L.QrErrEmpty] = "Пустая строка",
        [L.QrErrFormat] = "Ожидается строка micbridge://connect?... или IP:PORT",
        [L.QrErrNoHost] = "Не указан адрес",
        [L.QrErrPortRange] = "Порт должен быть числом от 1 до 65535",
        [L.QrErrScheme] = "Неподдерживаемая схема ссылки",
        [L.QrErrAction] = "Неизвестное действие в ссылке",
        [L.QrErrVersion] = "Неподдерживаемая версия QR-кода",
        [L.QrErrNoIp] = "В QR-коде не указан IP-адрес",

        // Обновления
        [L.UpdateTitle] = "Обновления",
        [L.UpdateCheck] = "Проверить обновления",
        [L.UpdateChecking] = "Проверка…",
        [L.UpdateUpToDate] = "Установлена последняя версия",
        [L.UpdateAvailable] = "Доступно обновление v{0}",
        [L.UpdateInstall] = "Установить",
        [L.UpdateDownloading] = "Загрузка… {0}%",
        [L.UpdateRestarting] = "Перезапуск для обновления…",
        [L.UpdateIdle] = "Текущая версия v{0}",
        [L.UpdateOpenRelease] = "Открыть релиз",
        [L.UpdateErrorCheck] = "Не удалось проверить обновления",
        [L.UpdateErrorMissingAsset] = "В релизе нет файла MicBridge.exe",
        [L.UpdateErrorChecksum] = "Не удалось проверить контрольную сумму обновления",
        [L.UpdateErrorDownload] = "Не удалось скачать обновление",
        [L.UpdateErrorNotWritable] = "Папка программы недоступна для записи. Скачайте релиз вручную со страницы релиза.",
        [L.UpdateErrorInstall] = "Не удалось запустить установку обновления",

        // Виртуальная камера
        [L.VideoTitle] = "Виртуальная камера",
        [L.VideoWaiting] = "Ожидание телефона",
        [L.VideoStreaming] = "Видео с телефона",
        [L.VideoUnavailableSetup] = "Недоступна (запустите MicBridge.Setup.exe)",
        [L.VideoUnsupported] = "Не поддерживается Windows",
        [L.VideoCameraUnavailable] = "Камера недоступна",
        [L.VideoErrorNotConnected] = "Аудиосессия не подключена",
        [L.VideoErrorUnsupported] = "Неподдерживаемые параметры видео",
        [L.VideoErrorProtocol] = "Некорректный видеокадр",
        [L.AutostartTitle] = "Запуск с Windows",
        [L.HelpText] =
            "MicBridge — беспроводной микрофон для Windows (приём звука с телефона Android).\n" +
            "\n" +
            "Использование: MicBridge.exe [параметры]\n" +
            "  --show, --show-panel  сразу открыть панель в трее\n" +
            "  --version             вывести версию и завершиться\n" +
            "  --help                показать эту справку\n" +
            "\n" +
            "Без параметров приложение запускается в системном трее без главного окна.\n" +
            "Повторный запуск с --show открывает панель уже работающего экземпляра.\n",
    });
}
