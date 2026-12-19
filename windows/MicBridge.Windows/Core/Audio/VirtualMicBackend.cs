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
    /// <summary>Отображаемое имя виртуального микрофона: «Steam Streaming Microphone» или «VB-Audio Virtual Cable».</summary>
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

public sealed record VirtualMicPair(
    string DisplayName,
    string RenderDeviceName,
    string RenderDeviceId,
    string CaptureDeviceName,
    string CaptureDeviceId,
    bool IsSteam);

/// <summary>Поиск пары виртуального аудиодрайвера и вывод через shared-mode WASAPI.</summary>
public sealed class VirtualMicBackend : IVirtualMicBackend
{
    public const string SteamDisplayName = "Steam Streaming Microphone";
    public const string VbCableDisplayName = "VB-Audio Virtual Cable";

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

    /// <summary>Находит активную пару устройств и возвращает описание; null — если пары нет.</summary>
    public static VirtualMicPair? FindPair(MMDeviceEnumerator enumerator)
    {
        var renders = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        var captures = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);

        // 1. Steam Streaming Microphone
        var steamRender = PickDevice(renders, name => name.Contains(SteamDisplayName, StringComparison.OrdinalIgnoreCase), "Speakers (");
        var steamCapture = PickDevice(captures, name => name.Contains(SteamDisplayName, StringComparison.OrdinalIgnoreCase), "Microphone (");
        if (steamRender != null && steamCapture != null)
        {
            return new VirtualMicPair(
                SteamDisplayName,
                steamRender.FriendlyName, steamRender.ID,
                steamCapture.FriendlyName, steamCapture.ID,
                IsSteam: true);
        }

        // 2. VB-Audio Virtual Cable (резерв)
        var vbRender = PickDevice(renders, name => name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase), "CABLE Input");
        var vbCapture = PickDevice(captures, name => name.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase), "CABLE Output");
        if (vbRender != null && vbCapture != null)
        {
            return new VirtualMicPair(
                VbCableDisplayName,
                vbRender.FriendlyName, vbRender.ID,
                vbCapture.FriendlyName, vbCapture.ID,
                IsSteam: false);
        }

        return null;
    }

    private static MMDevice? PickDevice(IEnumerable<MMDevice> devices, Func<string, bool> predicate, string preferredPrefix)
    {
        MMDevice? fallback = null;
        foreach (var d in devices)
        {
            string name;
            try { name = d.FriendlyName ?? string.Empty; }
            catch { name = string.Empty; }

            if (!predicate(name))
                continue;

            if (name.StartsWith(preferredPrefix, StringComparison.OrdinalIgnoreCase))
                return d;

            fallback ??= d;
        }
        return fallback;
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
