using System.Buffers.Binary;
using MicBridge.Core.Audio;

namespace MicBridge.Tests;

public class PcmConverterTests
{
    private static byte[] Pcm(params short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2, 2), samples[i]);
        return bytes;
    }

    [Fact]
    public void Convert_MapsSamplesToFloatAndDuplicatesIntoBothChannels()
    {
        byte[] input = Pcm(0, 16384, -16384, 32767, -32768);
        var output = new float[input.Length]; // 5 samples * 2 channels

        PcmConverter.ConvertMono16ToFloatStereo(input, output);

        Assert.Equal(0f, output[0]);
        Assert.Equal(0f, output[1]);
        Assert.Equal(0.5f, output[2]);
        Assert.Equal(0.5f, output[3]);
        Assert.Equal(-0.5f, output[4]);
        Assert.Equal(-0.5f, output[5]);
        Assert.Equal(32767 / 32768f, output[6], 6);
        Assert.Equal(32767 / 32768f, output[7], 6);
        Assert.Equal(-1f, output[8]);
        Assert.Equal(-1f, output[9]);
    }

    [Fact]
    public void Convert_FullAudioFrame_Produces7680BytesWithStereoInterleaving()
    {
        var input = new byte[PcmConverter.InputBytesPerFrame];
        // первый сэмпл = 16384 (0x4000), остальные нули
        input[0] = 0x00;
        input[1] = 0x40;
        var output = new byte[PcmConverter.OutputBytesPerFrame];

        PcmConverter.ConvertMono16ToFloatStereoBytes(input, output);

        Assert.Equal(7680, output.Length);
        Assert.Equal(0.5f, BinaryPrimitives.ReadSingleLittleEndian(output.AsSpan(0, 4)));
        Assert.Equal(0.5f, BinaryPrimitives.ReadSingleLittleEndian(output.AsSpan(4, 4)));
        Assert.Equal(0f, BinaryPrimitives.ReadSingleLittleEndian(output.AsSpan(8, 4)));
        Assert.Equal(0f, BinaryPrimitives.ReadSingleLittleEndian(output.AsSpan(7676, 4)));
    }

    [Fact]
    public void Convert_TooSmallOutput_Throws()
    {
        var input = Pcm(1, 2, 3);
        Assert.Throws<ArgumentException>(() => PcmConverter.ConvertMono16ToFloatStereo(input, new float[5]));
    }

    [Fact]
    public void ComputePeak_ReturnsNormalizedPeak()
    {
        Assert.Equal(0f, PcmConverter.ComputePeak(Pcm(0, 0, 0)));
        Assert.Equal(0.5f, PcmConverter.ComputePeak(Pcm(16384, -16384, 100)));
        Assert.Equal(1f, PcmConverter.ComputePeak(Pcm(-32768, 0)));
        Assert.Equal(0f, PcmConverter.ComputePeak(Array.Empty<byte>()));
    }

    [Fact]
    public void GenerateToneFrame_ProducesExpectedLengthAndAmplitude()
    {
        var frame = PcmConverter.GenerateToneFrame(440.0, 0.5, 0);

        Assert.Equal(1920, frame.Length);
        float peak = PcmConverter.ComputePeak(frame);
        Assert.InRange(peak, 0.4999f, 0.5001f);
    }

    [Fact]
    public void GenerateToneFrame_IsPhaseContinuousAcrossFrames()
    {
        // 440 Гц * 960 / 48000 = 8.8 периодов на кадр; на границе кадров фаза продолжается
        byte[] f0 = PcmConverter.GenerateToneFrame(440.0, 0.5, 0);
        byte[] f1 = PcmConverter.GenerateToneFrame(440.0, 0.5, 1);

        double s0 = BinaryPrimitives.ReadInt16LittleEndian(f0.AsSpan(959 * 2, 2));
        double expectedNext = 0.5 * short.MaxValue * Math.Sin(2 * Math.PI * 440.0 * 960 / 48000.0);
        double actualNext = BinaryPrimitives.ReadInt16LittleEndian(f1.AsSpan(0, 2));
        Assert.InRange(Math.Abs(actualNext - expectedNext), 0, 1.0);
        Assert.NotEqual(0, s0);
    }
}
