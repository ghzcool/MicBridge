using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace MicBridge.Core.Audio;

/// <summary>Преобразование PCM16LE моно 48 кГц (960 сэмплов) в IEEE float stereo.</summary>
public static class PcmConverter
{
    public const int SamplesPerFrame = 960;
    public const int InputBytesPerFrame = SamplesPerFrame * 2;        // 1920
    public const int OutputFloatsPerFrame = SamplesPerFrame * 2;      // L + R
    public const int OutputBytesPerFrame = OutputFloatsPerFrame * 4;  // 7680

    /// <summary>Каждый short → sample / 32768f, дублируется в левый и правый каналы.</summary>
    public static void ConvertMono16ToFloatStereo(ReadOnlySpan<byte> input, Span<float> output)
    {
        int samples = input.Length / 2;
        if (output.Length < samples * 2)
            throw new ArgumentException("Выходной буфер слишком мал", nameof(output));

        for (int i = 0; i < samples; i++)
        {
            short sample = BinaryPrimitives.ReadInt16LittleEndian(input.Slice(i * 2, 2));
            float value = sample / 32768f;
            output[i * 2] = value;
            output[i * 2 + 1] = value;
        }
    }

    /// <summary>Преобразование в байты IEEE float (little-endian, как в памяти x64) для BufferedWaveProvider.</summary>
    public static void ConvertMono16ToFloatStereoBytes(ReadOnlySpan<byte> input, Span<byte> outputBytes)
    {
        Span<float> floats = MemoryMarshal.Cast<byte, float>(outputBytes);
        ConvertMono16ToFloatStereo(input, floats);
    }

    /// <summary>Пиковое значение модуля сигнала в долях полной шкалы (0..1) — для индикатора уровня.</summary>
    public static float ComputePeak(ReadOnlySpan<byte> pcm16le)
    {
        int peak = 0;
        for (int i = 0; i + 1 < pcm16le.Length; i += 2)
        {
            int sample = BinaryPrimitives.ReadInt16LittleEndian(pcm16le.Slice(i, 2));
            int abs = sample < 0 ? -sample : sample;
            if (abs > peak) peak = abs;
        }
        return peak / 32768f;
    }

    /// <summary>Генерирует кадр тона (для тестовых клиентов/harness).</summary>
    public static byte[] GenerateToneFrame(double frequencyHz, double amplitude, int frameIndex, int sampleRate = 48000)
    {
        var frame = new byte[InputBytesPerFrame];
        double twoPi = 2.0 * Math.PI * frequencyHz / sampleRate;
        for (int i = 0; i < SamplesPerFrame; i++)
        {
            long n = (long)frameIndex * SamplesPerFrame + i;
            short sample = (short)Math.Round(amplitude * short.MaxValue * Math.Sin(twoPi * n));
            BinaryPrimitives.WriteInt16LittleEndian(frame.AsSpan(i * 2, 2), sample);
        }
        return frame;
    }
}
