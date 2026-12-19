using System.Runtime.InteropServices;
using MicBridge.Core.Localization;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MicBridge.Core.Audio;

public sealed class VirtualMicUnavailableException : Exception
{
    public VirtualMicUnavailableException(string message) : base(message) { }
    public VirtualMicUnavailableException(string message, Exception inner) : base(message, inner) { }
}

public interface IVirtualMicBackend : IDisposable
{
    /// <summary>Отображаемое имя виртуального микрофона: «MicBridge Virtual Microphone», «Steam Streaming Microphone» или «VB-Audio Virtual Cable».</summary>
    string DisplayName { get; }

    /// <summary>Полное имя capture-устройства, которое выбирают программы Windows.</summary>
    string CaptureDeviceName { get; }

    /// <summary>Полное имя render-устройства, в которое пишет MicBridge.</summary>
    string RenderDeviceName { get; }

    /// <summary>true, пока WASAPI-вывод в состоянии Playing и бэкенд не освобождён.</summary>
    bool IsHealthy { get; }

    /// <summary>Принять кадр AUDIO (PCM16LE моно 48 кГц, 960 сэмплов) и добавить в буфер вывода.</summary>
    void FeedAudio(ReadOnlySpan<byte> pcm16leMono);

    /// <summary>Очистить буфер вывода (тишина).</summary>
    void ClearBuffer();
}

/// <summary>Поиск пары виртуального аудиодрайвера (MicBridge Virtual Microphone → Steam → VB-Cable) и вывод через shared-mode WASAPI.</summary>
public sealed class VirtualMicBackend : IVirtualMicBackend
{
    public const string MicBridgeDisplayName = VirtualMicPairSelector.MicBridgeDisplayName;
    public const string SteamDisplayName = VirtualMicPairSelector.SteamDisplayName;
    public const string VbCableDisplayName = VirtualMicPairSelector.VbCableDisplayName;

    /// <summary>Локализованное сообщение об отсутствии пары виртуального микрофона.</summary>
    public static string NotFoundMessage => Loc.T(L.MicNotFound);

    private const int SampleRate = 48000;
    private const int Channels = 2;

    private readonly object _gate = new();
    private readonly MMDeviceEnumerator _enumerator;
    private readonly MMDevice _renderDevice;
    private readonly MMDevice _captureDevice;
    private readonly BufferedWaveProvider _buffered;
    private readonly WasapiOut _output;
    private readonly byte[] _outputBytes = new byte[PcmConverter.OutputBytesPerFrame];
    private bool _disposed;

    public string DisplayName { get; }
    public string CaptureDeviceName { get; }
    public string RenderDeviceName { get; }

    public bool IsHealthy
    {
        get
        {
            lock (_gate)
            {
                if (_disposed) return false;
                try
                {
                    return _output.PlaybackState == PlaybackState.Playing;
                }
                catch
                {
                    return false;
                }
            }
        }
    }

    private VirtualMicBackend(
        MMDeviceEnumerator enumerator,
        VirtualMicPair pair,
        MMDevice renderDevice,
        MMDevice captureDevice,
        BufferedWaveProvider buffered,
        WasapiOut output)
    {
        _enumerator = enumerator;
        _renderDevice = renderDevice;
        _captureDevice = captureDevice;
        _buffered = buffered;
        _output = output;
        DisplayName = pair.DisplayName;
        RenderDeviceName = renderDevice.FriendlyName;
        CaptureDeviceName = captureDevice.FriendlyName;
    }

    /// <summary>
    /// Находит активную пару устройств по приоритету MicBridge Virtual Microphone (UnitraMic) → Steam Streaming Microphone → VB-Audio Virtual Cable;
    /// null — если ни одной полной пары нет.
    /// </summary>
    public static VirtualMicPair? FindPair(MMDeviceEnumerator enumerator)
    {
        var renders = EnumerateActive(enumerator, DataFlow.Render);
        var captures = EnumerateActive(enumerator, DataFlow.Capture);
        return VirtualMicPairSelector.Select(renders, captures);
    }

    private static List<AudioEndpointInfo> EnumerateActive(MMDeviceEnumerator enumerator, DataFlow flow)
    {
        var result = new List<AudioEndpointInfo>();
        var devices = enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active);
        try
        {
            foreach (var d in devices)
            {
                try
                {
                    string name = string.Empty;
                    string id = string.Empty;
                    try { name = d.FriendlyName ?? string.Empty; } catch { }
                    try { id = d.ID ?? string.Empty; } catch { }
                    if (id.Length > 0)
                        result.Add(new AudioEndpointInfo(id, name));
                }
                finally
                {
                    try { d.Dispose(); } catch { }
                }
            }
        }
        finally
        {
            (devices as IDisposable)?.Dispose();
        }
        return result;
    }

    /// <summary>Открывает бэкенд: находит пару, снимает Mute, выставляет 0 дБ, запускает WASAPI-вывод.</summary>
    public static VirtualMicBackend Open()
    {
        // Диагностический хук для проверки сценария W11 (виртуальный микрофон недоступен) без отключения устройств.
        if (Environment.GetEnvironmentVariable("MICBRIDGE_SIMULATE_NO_MIC") == "1")
            throw new VirtualMicUnavailableException(NotFoundMessage);

        MMDeviceEnumerator? enumerator = null;
        MMDevice? render = null;
        MMDevice? capture = null;
        BufferedWaveProvider? buffered = null;
        WasapiOut? output = null;

        try
        {
            enumerator = new MMDeviceEnumerator();
            var pair = FindPair(enumerator);
            if (pair == null)
                throw new VirtualMicUnavailableException(NotFoundMessage);

            render = enumerator.GetDevice(pair.RenderDeviceId);
            capture = enumerator.GetDevice(pair.CaptureDeviceId);

            PrepareEndpoint(capture, "capture");
            PrepareEndpoint(render, "render");

            var format = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels);
            buffered = new BufferedWaveProvider(format)
            {
                BufferDuration = TimeSpan.FromMilliseconds(300),
                ReadFully = true,
                DiscardOnBufferOverflow = true,
            };

            // Проверенная конфигурация: shared mode, useEventSync=false, задержка 100 мс, нативный формат 48 кГц / 2ch / float
            output = new WasapiOut(render, AudioClientShareMode.Shared, false, 100);
            output.Init(buffered);
            output.Play();

            var backend = new VirtualMicBackend(enumerator, pair, render, capture, buffered, output);
            if (pair.Kind == VirtualMicKind.MicBridgeVirtualMicrophone)
                AppLog.Info("Выбран встроенный виртуальный микрофон MicBridge (драйвер UnitraMic: Unitra Virtual Audio Cable)");
            else if (pair.Kind == VirtualMicKind.SteamStreamingMicrophone)
                AppLog.Info("Встроенный виртуальный микрофон MicBridge (UnitraMic) не найден — используется резерв Steam Streaming Microphone");
            else
                AppLog.Info("Встроенный микрофон MicBridge и Steam Streaming Microphone не найдены — используется резерв VB-Audio Virtual Cable");
            AppLog.Info($"Аудиобэкенд запущен: {pair.DisplayName} | вывод: «{pair.RenderDeviceName}» | захват: «{pair.CaptureDeviceName}»");
            return backend;
        }
        catch (VirtualMicUnavailableException)
        {
            SafeDispose(output, render, capture, enumerator);
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error($"Не удалось запустить аудиобэкенд: {ex.GetType().Name}: {ex.Message}");
            SafeDispose(output, render, capture, enumerator);
            throw new VirtualMicUnavailableException(Loc.T(L.MicOpenFailed), ex);
        }
    }

    private static void SafeDispose(WasapiOut? output, MMDevice? render, MMDevice? capture, MMDeviceEnumerator? enumerator)
    {
        try { output?.Dispose(); } catch { }
        try { render?.Dispose(); } catch { }
        try { capture?.Dispose(); } catch { }
        try { enumerator?.Dispose(); } catch { }
    }

    /// <summary>Снимает Mute и выставляет громкость 0 дБ (unity gain). Ошибки не фатальны — пишутся в журнал.</summary>
    private static void PrepareEndpoint(MMDevice device, string role)
    {
        string name = "?";
        try
        {
            name = device.FriendlyName;
            var volume = device.AudioEndpointVolume;
            volume.Mute = false;
            try
            {
                volume.MasterVolumeLevel = 0f;
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Не удалось установить MasterVolumeLevel=0 дБ ({role}) «{name}»: {ex.Message}; пробую MasterVolumeLevelScalar=1");
                try { volume.MasterVolumeLevelScalar = 1f; }
                catch (Exception ex2) { AppLog.Warn($"Не удалось установить MasterVolumeLevelScalar=1 ({role}) «{name}»: {ex2.Message}"); }
            }

            string detail = string.Empty;
            try
            {
                detail = $"Mute={volume.Mute}, MasterVolumeLevel={volume.MasterVolumeLevel:F2} дБ, Scalar={volume.MasterVolumeLevelScalar:F3}";
            }
            catch
            {
                // чтение не обязательно
            }
            AppLog.Info($"Подготовлено устройство ({role}) «{name}»: {detail}");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось изменить Mute/громкость устройства ({role}) «{name}»: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public void FeedAudio(ReadOnlySpan<byte> pcm16leMono)
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            if (pcm16leMono.Length < PcmConverter.InputBytesPerFrame)
            {
                // дополняем недостающие сэмплы нулями (не должно случаться при валидации протокола)
                Span<byte> padded = stackalloc byte[PcmConverter.InputBytesPerFrame];
                pcm16leMono.CopyTo(padded);
                PcmConverter.ConvertMono16ToFloatStereoBytes(padded, _outputBytes);
            }
            else
            {
                PcmConverter.ConvertMono16ToFloatStereoBytes(pcm16leMono.Slice(0, PcmConverter.InputBytesPerFrame), _outputBytes);
            }

            try
            {
                _buffered.AddSamples(_outputBytes, 0, _outputBytes.Length);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Ошибка добавления аудио в буфер вывода: {ex.Message}");
            }
        }
    }

    public void ClearBuffer()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            try { _buffered.ClearBuffer(); } catch { }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            try { _output.Stop(); } catch { }
            try { _output.Dispose(); } catch { }
            try { _buffered.ClearBuffer(); } catch { }
            try { _renderDevice.Dispose(); } catch { }
            try { _captureDevice.Dispose(); } catch { }
            try { _enumerator.Dispose(); } catch { }
        }
    }
}
