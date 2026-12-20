using System.Buffers.Binary;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MicBridge.Core.Audio;

public sealed class PcAudioUnavailableException : Exception
{
    public PcAudioUnavailableException(string message) : base(message) { }
    public PcAudioUnavailableException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Захват системного звука Windows через WASAPI loopback (render-endpoint по умолчанию multimedia-роли
/// или выбранный подстрокой FriendlyName через MICBRIDGE_PC_AUDIO_DEVICE).
/// Любой формат устройства (float/PCM16/24/32, любая частота и число каналов) преобразуется в PCM16LE моно 48 кГц;
/// кадр — 960 сэмплов (1920 байт). При отсутствии данных loopback выдаются нулевые сэмплы.
/// </summary>
public sealed class PcAudioCapture : IDisposable
{
    public const string DeviceEnvVarName = "MICBRIDGE_PC_AUDIO_DEVICE";
    public const int OutputSampleRate = 48000;
    public const int FrameSamples = 960;
    public const int FrameBytes = FrameSamples * 2;
    private const int BufferDurationMs = 250;
    private const int StopWaitMs = 2000;

    private readonly MMDeviceEnumerator _enumerator;
    private readonly MMDevice _device;
    private readonly WasapiLoopbackCapture _capture;
    private readonly BufferedWaveProvider _buffered;
    private readonly ISampleProvider _output;
    private readonly float[] _frameFloats = new float[FrameSamples];
    private readonly ManualResetEventSlim _stopped = new(false);
    private readonly object _gate = new();
    private readonly int _cushionBytes;
    private readonly int _lowWaterBytes;

    private bool _disposed;
    private bool _streaming;
    private volatile bool _stopRequested;
    private volatile bool _faulted;
    private volatile bool _started;

    public string DeviceName { get; }
    public string DeviceId { get; }

    public bool IsRunning => _started && !_faulted && !_disposed && !_stopRequested;

    private PcAudioCapture(MMDeviceEnumerator enumerator, MMDevice device, WasapiLoopbackCapture capture, string deviceName)
    {
        _enumerator = enumerator;
        _device = device;
        _capture = capture;
        DeviceName = deviceName;
        DeviceId = device.ID;

        WaveFormat format = capture.WaveFormat;
        _buffered = new BufferedWaveProvider(format)
        {
            BufferDuration = TimeSpan.FromMilliseconds(BufferDurationMs),
            ReadFully = true,
            DiscardOnBufferOverflow = true,
        };
        // Небольшой запас (70 мс) накапливается перед чтением потока и удерживается во время звука:
        // сглаживает неравномерность доставки пакетов WASAPI loopback (без «дырок» внутри тона).
        int blockAlign = Math.Max(1, format.BlockAlign);
        _cushionBytes = blockAlign * format.SampleRate * 70 / 1000;
        _lowWaterBytes = blockAlign * format.SampleRate * 5 / 1000;

        // capture format → float (та же частота/каналы) → моно → 48 кГц
        ISampleProvider floats = new CaptureToFloatProvider(_buffered);
        ISampleProvider mono = new MonoDownmixSampleProvider(floats);
        _output = format.SampleRate == OutputSampleRate
            ? mono
            : new WdlResamplingSampleProvider(mono, OutputSampleRate);

        AppLog.Info($"Захват звука ПК: устройство «{deviceName}», формат {format.SampleRate} Гц / {format.Channels} канал(ов) / {format.BitsPerSample} бит ({format.Encoding})");
    }

    /// <summary>Открывает выбранное устройство и запускает WASAPI loopback. При ошибке бросает PcAudioUnavailableException.</summary>
    public static PcAudioCapture Open()
    {
        // Защита от цифрового эха: если после установки драйвера Windows выбрала виртуальный микрофон
        // устройством воспроизведения по умолчанию, возвращаем физический вывод (до 3 ролей).
        DefaultPlaybackGuard.EnsurePhysicalDefault("включение звука на телефон");

        MMDeviceEnumerator? enumerator = null;
        MMDevice? device = null;
        WasapiLoopbackCapture? capture = null;
        try
        {
            (enumerator, device, string name) = SelectDevice();
            capture = new WasapiLoopbackCapture(device);
            var instance = new PcAudioCapture(enumerator, device, capture, name);
            instance.StartRecording();
            return instance;
        }
        catch (PcAudioUnavailableException)
        {
            SafeDispose(capture, device, enumerator);
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось запустить захват звука ПК: {ex.GetType().Name}: {ex.Message}");
            SafeDispose(capture, device, enumerator);
            throw new PcAudioUnavailableException("Could not start WASAPI loopback capture: " + ex.Message, ex);
        }
    }

    private static (MMDeviceEnumerator Enumerator, MMDevice Device, string Name) SelectDevice()
    {
        MMDeviceEnumerator? enumerator = null;
        MMDevice? defaultDevice = null;
        MMDevice? selected = null;
        var enumerated = new List<(MMDevice Device, AudioEndpointInfo Info)>();
        try
        {
            enumerator = new MMDeviceEnumerator();
            var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            try
            {
                foreach (var candidate in devices)
                {
                    try
                    {
                        string name = string.Empty;
                        try { name = candidate.FriendlyName ?? string.Empty; } catch { }
                        string id = string.Empty;
                        try { id = candidate.ID ?? string.Empty; } catch { }
                        if (id.Length > 0)
                        {
                            enumerated.Add((candidate, new AudioEndpointInfo(id, name)));
                        }
                        else
                        {
                            try { candidate.Dispose(); } catch { }
                        }
                    }
                    catch
                    {
                        try { candidate.Dispose(); } catch { }
                    }
                }
            }
            finally
            {
                (devices as IDisposable)?.Dispose();
            }

            AudioEndpointInfo? defaultInfo = null;
            try
            {
                defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                string name = string.Empty;
                try { name = defaultDevice.FriendlyName ?? string.Empty; } catch { }
                string id = string.Empty;
                try { id = defaultDevice.ID ?? string.Empty; } catch { }
                defaultInfo = new AudioEndpointInfo(id, name);
            }
            catch
            {
                defaultDevice = null;
            }

            string? wanted = Environment.GetEnvironmentVariable(DeviceEnvVarName)?.Trim();
            var decision = PcAudioDeviceSelector.Select(wanted, defaultInfo, enumerated.Select(e => e.Info));
            string displayName;
            switch (decision.Kind)
            {
                case PcAudioSelectionKind.Candidate:
                    var match = enumerated.FirstOrDefault(e => string.Equals(e.Info.Id, decision.DeviceId, StringComparison.OrdinalIgnoreCase));
                    if (match.Device == null)
                        throw new PcAudioUnavailableException("Playback device is unavailable for PC audio capture");
                    selected = match.Device;
                    displayName = string.IsNullOrEmpty(decision.DeviceName) ? match.Info.FriendlyName : decision.DeviceName!;
                    break;

                case PcAudioSelectionKind.Default:
                    if (defaultDevice == null)
                        throw new PcAudioUnavailableException("Playback device is unavailable for PC audio capture");
                    selected = defaultDevice;
                    defaultDevice = null;
                    displayName = string.IsNullOrEmpty(decision.DeviceName) ? "?" : decision.DeviceName!;
                    break;

                case PcAudioSelectionKind.EnvNotFound:
                    throw new PcAudioUnavailableException($"Playback device containing '{wanted}' was not found for PC audio capture");

                case PcAudioSelectionKind.NoPhysicalCandidate:
                    throw new PcAudioUnavailableException("Default playback device is a virtual microphone and no physical playback device is available for PC audio capture");

                default:
                    throw new PcAudioUnavailableException("Playback device is unavailable for PC audio capture");
            }

            foreach (var item in enumerated)
            {
                if (!ReferenceEquals(item.Device, selected))
                {
                    try { item.Device.Dispose(); } catch { }
                }
            }
            enumerated.Clear();
            if (defaultDevice != null)
            {
                try { defaultDevice.Dispose(); } catch { }
                defaultDevice = null;
            }

            var resultEnumerator = enumerator!;
            var resultDevice = selected!;
            enumerator = null;
            selected = null;
            return (resultEnumerator, resultDevice, displayName);
        }
        catch (PcAudioUnavailableException)
        {
            DisposeAll();
            throw;
        }
        catch (Exception ex)
        {
            DisposeAll();
            throw new PcAudioUnavailableException("Playback device is unavailable for PC audio capture: " + ex.Message, ex);
        }

        void DisposeAll()
        {
            foreach (var item in enumerated)
            {
                if (!ReferenceEquals(item.Device, selected))
                {
                    try { item.Device.Dispose(); } catch { }
                }
            }
            enumerated.Clear();
            if (selected != null)
            {
                try { selected.Dispose(); } catch { }
                selected = null;
            }
            if (defaultDevice != null)
            {
                try { defaultDevice.Dispose(); } catch { }
                defaultDevice = null;
            }
            if (enumerator != null)
            {
                try { enumerator.Dispose(); } catch { }
                enumerator = null;
            }
        }
    }

    private static void SafeDispose(WasapiLoopbackCapture? capture, MMDevice? device, MMDeviceEnumerator? enumerator)
    {
        try { capture?.Dispose(); } catch { }
        try { device?.Dispose(); } catch { }
        try { enumerator?.Dispose(); } catch { }
    }

    private void StartRecording()
    {
        _capture.DataAvailable += OnDataAvailable;
        _capture.RecordingStopped += OnRecordingStopped;
        _capture.StartRecording();
        _started = true;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_disposed || e.BytesRecorded <= 0)
            return;
        try
        {
            _buffered.AddSamples(e.Buffer, 0, e.BytesRecorded);
        }
        catch
        {
            // переполнение/закрытие буфера не должно ронять захват
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        _stopped.Set();
        if (!_stopRequested && !_disposed)
        {
            _faulted = true;
            AppLog.Warn($"Захват системного звука остановлен: {(e.Exception != null ? e.Exception.Message : "без исключения")}");
        }
    }

    /// <summary>
    /// Выдаёт ровно один кадр PCM16LE моно 48 кГц (1920 байт) из захваченного потока; при отсутствии данных — нули.
    /// Возвращает false, если захват остановлен/сломан (тогда вызывающий должен выключить режим и отправить STATUS с ошибкой).
    /// </summary>
    public bool TryReadFrame(byte[] destination, int offset = 0)
    {
        if (destination == null || destination.Length - offset < FrameBytes)
            throw new ArgumentException("Буфер назначения меньше 1920 байт", nameof(destination));
        if (_disposed || _faulted || _stopRequested)
            return false;

        Span<byte> outSpan = destination.AsSpan(offset, FrameBytes);

        // Ждём накопления запаса, пока звук только начался: в это время отдаём нулевой кадр.
        if (!_streaming)
        {
            if (_buffered.BufferedBytes < _cushionBytes)
            {
                outSpan.Clear();
                return !(_disposed || _faulted || _stopRequested);
            }
            _streaming = true;
        }

        int filled = 0;
        int guard = 0;
        while (filled < FrameSamples && guard++ < 16)
        {
            int n;
            try
            {
                n = _output.Read(_frameFloats, filled, FrameSamples - filled);
            }
            catch (Exception ex)
            {
                _faulted = true;
                AppLog.Warn($"Ошибка чтения захвата звука ПК: {ex.GetType().Name}: {ex.Message}");
                return false;
            }
            if (n <= 0)
                break;
            filled += n;
        }
        if (filled < FrameSamples)
            Array.Clear(_frameFloats, filled, FrameSamples - filled);

        for (int i = 0; i < FrameSamples; i++)
        {
            float v = _frameFloats[i];
            if (float.IsNaN(v)) v = 0f;
            else if (v > 1f) v = 1f;
            else if (v < -1f) v = -1f;
            int sample = (int)Math.Round(v * 32768f);
            if (sample > short.MaxValue) sample = short.MaxValue;
            else if (sample < short.MinValue) sample = short.MinValue;
            BinaryPrimitives.WriteInt16LittleEndian(outSpan.Slice(i * 2, 2), (short)sample);
        }

        // Если запас исчерпан (звук в системе закончился) — снова ждём накопления перед следующим фрагментом.
        if (_buffered.BufferedBytes < _lowWaterBytes)
            _streaming = false;

        return !(_disposed || _faulted || _stopRequested);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            _stopRequested = true;
        }

        try { _capture.StopRecording(); } catch { }
        try { _stopped.Wait(StopWaitMs); } catch { }
        try { _capture.DataAvailable -= OnDataAvailable; } catch { }
        try { _capture.RecordingStopped -= OnRecordingStopped; } catch { }
        try { _capture.Dispose(); } catch { }
        try { _device.Dispose(); } catch { }
        try { _enumerator.Dispose(); } catch { }
        try { _stopped.Dispose(); } catch { }
    }
}

/// <summary>Преобразует сырые байты capture-формата (float/PCM 8/16/24/32, в т. ч. WaveFormatExtensible) в IEEE float.</summary>
internal sealed class CaptureToFloatProvider : ISampleProvider
{
    private delegate float SampleDecoder(byte[] data, int offset);

    private static readonly Guid SubTypeIeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");
    private static readonly Guid SubTypePcm = new("00000001-0000-0010-8000-00aa00389b71");

    private readonly IWaveProvider _source;
    private readonly int _channels;
    private readonly int _frameBytes;
    private readonly SampleDecoder _decode;
    private byte[] _raw = Array.Empty<byte>();

    public WaveFormat WaveFormat { get; }

    public CaptureToFloatProvider(IWaveProvider source)
    {
        _source = source;
        WaveFormat format = source.WaveFormat;
        _channels = Math.Max(1, format.Channels);
        int bytesPerSample = Math.Max(1, format.BitsPerSample / 8);
        _frameBytes = bytesPerSample * _channels;
        _decode = CreateDecoder(format);
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(format.SampleRate, _channels);
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int frames = count / _channels;
        if (frames <= 0)
            return 0;

        int needBytes = frames * _frameBytes;
        if (_raw.Length < needBytes)
            _raw = new byte[needBytes];

        int got = 0;
        while (got < needBytes)
        {
            int n = _source.Read(_raw, got, needBytes - got);
            if (n <= 0)
                break;
            got += n;
        }

        int gotFrames = got / _frameBytes;
        for (int f = 0; f < frames; f++)
        {
            if (f < gotFrames)
            {
                int baseOffset = f * _frameBytes;
                for (int ch = 0; ch < _channels; ch++)
                    buffer[offset + f * _channels + ch] = _decode(_raw, baseOffset + ch * (_frameBytes / _channels));
            }
            else
            {
                for (int ch = 0; ch < _channels; ch++)
                    buffer[offset + f * _channels + ch] = 0f;
            }
        }
        return frames * _channels;
    }

    private static SampleDecoder CreateDecoder(WaveFormat format)
    {
        bool isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat;
        if (format.Encoding == WaveFormatEncoding.Extensible && format is WaveFormatExtensible ext)
        {
            if (ext.SubFormat == SubTypeIeeeFloat) isFloat = true;
            else if (ext.SubFormat == SubTypePcm) isFloat = false;
        }

        int bits = format.BitsPerSample;
        if (isFloat)
        {
            if (bits == 32) return (d, o) => BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o, 4));
            if (bits == 64) return (d, o) => (float)BinaryPrimitives.ReadDoubleLittleEndian(d.AsSpan(o, 8));
            throw new NotSupportedException($"Unsupported float capture format: {bits} bit");
        }

        switch (bits)
        {
            case 16:
                return (d, o) => BinaryPrimitives.ReadInt16LittleEndian(d.AsSpan(o, 2)) / 32768f;
            case 24:
                return (d, o) =>
                {
                    int v = d[o] | (d[o + 1] << 8) | ((sbyte)d[o + 2] << 16);
                    return v / 8388608f;
                };
            case 32:
                return (d, o) => BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(o, 4)) / 2147483648f;
            case 8:
                return (d, o) => (d[o] - 128) / 128f;
            default:
                throw new NotSupportedException($"Unsupported PCM capture format: {bits} bit");
        }
    }
}

/// <summary>Downmix многоканального float-потока в моно (среднее каналов); при 1 канале — прозрачно.</summary>
internal sealed class MonoDownmixSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private readonly int _channels;
    private float[] _scratch = Array.Empty<float>();

    public WaveFormat WaveFormat { get; }

    public MonoDownmixSampleProvider(ISampleProvider source)
    {
        _source = source;
        _channels = Math.Max(1, source.WaveFormat.Channels);
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 1);
    }

    public int Read(float[] buffer, int offset, int count)
    {
        if (_channels == 1)
            return _source.Read(buffer, offset, count);

        int need = count * _channels;
        if (_scratch.Length < need)
            _scratch = new float[need];

        int got = 0;
        while (got < need)
        {
            int n = _source.Read(_scratch, got, need - got);
            if (n <= 0)
                break;
            got += n;
        }

        int frames = got / _channels;
        for (int f = 0; f < frames; f++)
        {
            float sum = 0f;
            int baseIndex = f * _channels;
            for (int ch = 0; ch < _channels; ch++)
                sum += _scratch[baseIndex + ch];
            buffer[offset + f] = sum / _channels;
        }
        if (frames < count)
            Array.Clear(buffer, offset + frames, count - frames);
        return count;
    }
}
