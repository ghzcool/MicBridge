using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.MemoryMappedFiles;
using MicBridge.Core.Video;

namespace MicBridge.Tests;

public class JpegAndSharedFrameTests
{
    [Fact]
    public void JpegDecoder_1280x720_DecodesToBgraWithTopDownRowsAndOpaqueAlpha()
    {
        byte[] jpeg = CreateJpeg(1280, 720, g =>
        {
            g.FillRectangle(Brushes.Red, 0, 0, 1280, 360);
            g.FillRectangle(Brushes.Blue, 0, 360, 1280, 360);
        });

        byte[] bgra = JpegFrameDecoder.Decode(jpeg);

        Assert.Equal(JpegFrameDecoder.FrameBytes, bgra.Length);
        var top = JpegFrameDecoder.GetPixel(bgra, 640, 100);
        Assert.True(top.R > 170 && top.G < 90 && top.B < 90, $"top pixel={top}");
        Assert.Equal(255, top.A);
        var bottom = JpegFrameDecoder.GetPixel(bgra, 640, 620);
        Assert.True(bottom.B > 170 && bottom.R < 90 && bottom.G < 90, $"bottom pixel={bottom}");
        Assert.Equal(255, bottom.A);
        for (int i = 3; i < bgra.Length; i += 4)
        {
            if (bgra[i] != 255)
                Assert.Fail($"Alpha не 255 на смещении {i}");
        }
    }

    [Fact]
    public void JpegDecoder_SmallerImage_LetterboxedInto1280x720WithDarkFields()
    {
        byte[] jpeg = CreateJpeg(640, 480, g => g.Clear(Color.FromArgb(0, 200, 0)));

        byte[] bgra = JpegFrameDecoder.Decode(jpeg);

        Assert.Equal(JpegFrameDecoder.FrameBytes, bgra.Length);
        var center = JpegFrameDecoder.GetPixel(bgra, 640, 360);
        Assert.True(center.G > 150 && center.R < 90 && center.B < 90, $"center pixel={center}");
        Assert.Equal(255, center.A);

        var leftField = JpegFrameDecoder.GetPixel(bgra, 20, 360);
        Assert.True(leftField.R < 60 && leftField.G < 60 && leftField.B < 60, $"left field={leftField}");
        Assert.Equal(255, leftField.A);
        var rightField = JpegFrameDecoder.GetPixel(bgra, 1260, 360);
        Assert.True(rightField.R < 60 && rightField.G < 60 && rightField.B < 60, $"right field={rightField}");
        var topLeftField = JpegFrameDecoder.GetPixel(bgra, 10, 10);
        Assert.True(topLeftField.R < 60 && topLeftField.G < 60 && topLeftField.B < 60, $"top-left field={topLeftField}");
    }

    [Fact]
    public void JpegDecoder_Portrait720x1280_LetterboxedWithDarkSideFieldsAndOpaqueAlpha()
    {
        byte[] jpeg = CreateJpeg(720, 1280, g => g.Clear(Color.FromArgb(0, 200, 0)));

        byte[] bgra = JpegFrameDecoder.Decode(jpeg);

        Assert.Equal(JpegFrameDecoder.FrameBytes, bgra.Length);
        // 720×1280 вписывается в 1280×720 как 405×720 по центру: x = 437..842.
        var center = JpegFrameDecoder.GetPixel(bgra, 640, 360);
        Assert.True(center.G > 150 && center.R < 90 && center.B < 90, $"center pixel={center}");
        Assert.Equal(255, center.A);

        var leftField = JpegFrameDecoder.GetPixel(bgra, 100, 360);
        Assert.True(leftField.R < 60 && leftField.G < 60 && leftField.B < 60, $"left field={leftField}");
        Assert.Equal(255, leftField.A);
        var rightField = JpegFrameDecoder.GetPixel(bgra, 1180, 360);
        Assert.True(rightField.R < 60 && rightField.G < 60 && rightField.B < 60, $"right field={rightField}");
        Assert.Equal(255, rightField.A);
        var topLeft = JpegFrameDecoder.GetPixel(bgra, 10, 10);
        Assert.True(topLeft.R < 60 && topLeft.G < 60 && topLeft.B < 60, $"top-left={topLeft}");

        for (int i = 3; i < bgra.Length; i += 4)
        {
            if (bgra[i] != 255)
                Assert.Fail($"Alpha не 255 на смещении {i}");
        }
    }

    [Fact]
    public void JpegDecoder_ReusableSession_PortraitThenExactFrame_HasNoStaleLetterbox()
    {
        byte[] portrait = CreateJpeg(720, 1280, g => g.Clear(Color.FromArgb(0, 200, 0)));
        byte[] exact = CreateJpeg(1280, 720, g => g.Clear(Color.FromArgb(200, 0, 0)));
        byte[] destination = new byte[JpegFrameDecoder.FrameBytes];

        using (var session = new JpegFrameDecodeSession())
        {
            session.DecodeToBgra(portrait, destination);
            var leftField = JpegFrameDecoder.GetPixel(destination, 100, 360);
            Assert.True(leftField.G < 60, $"portrait left field={leftField}");

            session.DecodeToBgra(exact, destination);
            var corner = JpegFrameDecoder.GetPixel(destination, 10, 10);
            Assert.True(corner.R > 150 && corner.G < 90 && corner.B < 90, $"after exact corner={corner}");
            Assert.Equal(255, corner.A);
            var center = JpegFrameDecoder.GetPixel(destination, 640, 360);
            Assert.True(center.R > 150 && center.G < 90 && center.B < 90, $"after exact center={center}");
            var right = JpegFrameDecoder.GetPixel(destination, 1270, 710);
            Assert.True(right.R > 150 && right.G < 90 && right.B < 90, $"after exact right={right}");
            Assert.Equal(255, right.A);

            session.DecodeToBgra(portrait, destination);
            var portraitAgain = JpegFrameDecoder.GetPixel(destination, 640, 360);
            Assert.True(portraitAgain.G > 150, $"portrait again center={portraitAgain}");
            var fieldAgain = JpegFrameDecoder.GetPixel(destination, 100, 360);
            Assert.True(fieldAgain.G < 60 && fieldAgain.A == 255, $"portrait again field={fieldAgain}");
        }
    }

    [Fact]
    public void JpegDecoder_InvalidData_ThrowsInvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => JpegFrameDecoder.Decode(Array.Empty<byte>()));
        Assert.Throws<InvalidDataException>(() => JpegFrameDecoder.Decode(new byte[200]));
        Assert.Throws<ArgumentException>(() => JpegFrameDecoder.DecodeToBgra(new byte[200], new byte[10]));
    }

    [Fact]
    public void SharedFramePublisher_OpensExistingLocalSection_PublishesSlotsSeqlockAndHeader()
    {
        string sectionName = "Local\\MicBridge.Test.Frame." + Guid.NewGuid().ToString("N");
        string? previousEnv = Environment.GetEnvironmentVariable(SharedFrameLayout.SectionEnvVar);
        const uint width = 1280, height = 720;
        int frameBytes = SharedFrameLayout.FrameBytes(width, height);
        int totalBytes = SharedFrameLayout.TotalBytes(width, height);
        try
        {
            using var section = MemoryMappedFile.CreateNew(sectionName, totalBytes);
            using var accessor = section.CreateViewAccessor(0, totalBytes, MemoryMappedFileAccess.ReadWrite);
            InitializeHeader(accessor, width, height);
            Environment.SetEnvironmentVariable(SharedFrameLayout.SectionEnvVar, sectionName);

            byte[] frame1 = MakeFrame(frameBytes, 0x11, 0x22, 0x33, 0x44);
            byte[] frame2 = MakeFrame(frameBytes, 0x55, 0x66, 0x77, 0x88);
            byte[] frame3 = MakeFrame(frameBytes, 0x99, 0xAA, 0xBB, 0xCC);
            byte[] frame4 = MakeFrame(frameBytes, 0x12, 0x34, 0x56, 0x78);

            using (var publisher = new SharedFramePublisher())
            {
                Assert.Equal(sectionName, publisher.SectionName);
                Assert.Equal(width, publisher.Width);
                Assert.Equal(height, publisher.Height);
                Assert.Equal(SharedFrameLayout.SlotBytes(width, height), publisher.SlotBytes);

                publisher.Publish(frame1, 1234);
                AssertHeader(accessor, sequenceExpectedParity: 0, minSequence: 2, activeSlot: 0, capturedMs: 1234, width, height);
                int generation1 = accessor.ReadInt32(SharedFrameLayout.OffsetGeneration);
                Assert.True(generation1 >= 1);
                Assert.Equal(frame1, ReadSlot(accessor, 0, frameBytes));
                long seq1 = accessor.ReadInt64(SharedFrameLayout.OffsetSequence);
                Assert.True((seq1 & 1) == 0);
                Assert.Equal(seq1, ReadSequenceVolatile(accessor));

                publisher.Publish(frame2, 2345);
                Assert.Equal(1, accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot));
                Assert.Equal(2345L, accessor.ReadInt64(SharedFrameLayout.OffsetFrameTimestampMs));
                Assert.Equal(frame2, ReadSlot(accessor, 1, frameBytes));
                long seq2 = accessor.ReadInt64(SharedFrameLayout.OffsetSequence);
                Assert.True(seq2 > seq1 && (seq2 & 1) == 0);

                publisher.Publish(frame3, 3456);
                Assert.Equal(2, accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot));
                Assert.Equal(frame3, ReadSlot(accessor, 2, frameBytes));

                publisher.Publish(frame4, 4567);
                Assert.Equal(0, accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot));
                Assert.Equal(frame4, ReadSlot(accessor, 0, frameBytes));
                long seq4 = accessor.ReadInt64(SharedFrameLayout.OffsetSequence);
                Assert.True(seq4 > seq2 && (seq4 & 1) == 0);
            }

            // Второй писатель продолжает с активного слота из заголовка.
            using (var publisher2 = new SharedFramePublisher(sectionName))
            {
                byte[] frame5 = MakeFrame(frameBytes, 0xCA, 0xFE, 0xBA, 0xBE);
                publisher2.Publish(frame5, 5678);
                Assert.Equal(1, accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot));
                Assert.Equal(5678L, accessor.ReadInt64(SharedFrameLayout.OffsetFrameTimestampMs));
                Assert.Equal(frame5, ReadSlot(accessor, 1, frameBytes));
                Assert.Equal(SharedFrameLayout.Version, (uint)accessor.ReadInt32(SharedFrameLayout.OffsetVersion));
                Assert.Equal(SharedFrameLayout.HeaderSize, accessor.ReadInt32(SharedFrameLayout.OffsetHeaderSize));
                Assert.Equal((int)SharedFrameLayout.SlotCount, accessor.ReadInt32(SharedFrameLayout.OffsetSlotCount));
                Assert.Equal(SharedFrameLayout.FormatBgra32, (uint)accessor.ReadInt32(SharedFrameLayout.OffsetFormat));
                Assert.Equal((int)(width * 4), accessor.ReadInt32(SharedFrameLayout.OffsetStride));
                Assert.Equal(frameBytes, accessor.ReadInt32(SharedFrameLayout.OffsetFrameBytes));
                Assert.Equal(frameBytes, accessor.ReadInt32(SharedFrameLayout.OffsetDataLength));
                Assert.True(accessor.ReadInt64(SharedFrameLayout.OffsetHeartbeatMs) > 0);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(SharedFrameLayout.SectionEnvVar, previousEnv);
        }
    }

    [Fact]
    public void SharedFramePublisher_MissingSection_TimesOutWithError()
    {
        string name = "Local\\MicBridge.Test.Missing." + Guid.NewGuid().ToString("N");
        Assert.Throws<Win32Exception>(() => new SharedFramePublisher(name, SharedFrameLayout.DefaultWidth, SharedFrameLayout.DefaultHeight, timeoutMs: 40));
    }

    private static void InitializeHeader(MemoryMappedViewAccessor accessor, uint width, uint height)
    {
        int frameBytes = SharedFrameLayout.FrameBytes(width, height);
        accessor.Write(SharedFrameLayout.OffsetMagic, unchecked((int)SharedFrameLayout.Magic));
        accessor.Write(SharedFrameLayout.OffsetVersion, (int)SharedFrameLayout.Version);
        accessor.Write(SharedFrameLayout.OffsetHeaderSize, SharedFrameLayout.HeaderSize);
        accessor.Write(SharedFrameLayout.OffsetSlotCount, (int)SharedFrameLayout.SlotCount);
        accessor.Write(SharedFrameLayout.OffsetWidth, (int)width);
        accessor.Write(SharedFrameLayout.OffsetHeight, (int)height);
        accessor.Write(SharedFrameLayout.OffsetFormat, (int)SharedFrameLayout.FormatBgra32);
        accessor.Write(SharedFrameLayout.OffsetStride, (int)(width * 4));
        accessor.Write(SharedFrameLayout.OffsetFrameBytes, frameBytes);
        accessor.Write(SharedFrameLayout.OffsetFps, 30);
        accessor.Write(SharedFrameLayout.OffsetSequence, 0L);
        accessor.Write(SharedFrameLayout.OffsetHeartbeatMs, 0L);
        accessor.Write(SharedFrameLayout.OffsetActiveSlot, -1);
        accessor.Write(SharedFrameLayout.OffsetDataLength, 0);
        accessor.Write(SharedFrameLayout.OffsetFrameTimestampMs, 0L);
        accessor.Write(SharedFrameLayout.OffsetGeneration, 0);
        accessor.Write(SharedFrameLayout.OffsetReserved, 0);
    }

    private static void AssertHeader(MemoryMappedViewAccessor accessor, int sequenceExpectedParity, long minSequence, int activeSlot, long capturedMs, uint width, uint height)
    {
        Assert.Equal(unchecked((int)SharedFrameLayout.Magic), accessor.ReadInt32(SharedFrameLayout.OffsetMagic));
        Assert.Equal(activeSlot, accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot));
        Assert.Equal(capturedMs, accessor.ReadInt64(SharedFrameLayout.OffsetFrameTimestampMs));
        long seq = ReadSequenceVolatile(accessor);
        Assert.True(seq >= minSequence, $"sequence={seq}");
        Assert.Equal(sequenceExpectedParity, (int)(seq & 1));
        Assert.True(accessor.ReadInt64(SharedFrameLayout.OffsetHeartbeatMs) > 0);
    }

    private static long ReadSequenceVolatile(MemoryMappedViewAccessor accessor) => accessor.ReadInt64(SharedFrameLayout.OffsetSequence);

    private static byte[] ReadSlot(MemoryMappedViewAccessor accessor, int slot, int frameBytes)
    {
        int slotBytes = SharedFrameLayout.Align(frameBytes, SharedFrameLayout.SlotAlignment);
        byte[] buffer = new byte[frameBytes];
        accessor.ReadArray(SharedFrameLayout.HeaderSize + (long)slot * slotBytes, buffer, 0, frameBytes);
        return buffer;
    }

    private static byte[] MakeFrame(int frameBytes, byte b, byte g, byte r, byte a)
    {
        byte[] bytes = new byte[frameBytes];
        for (int i = 0; i + 3 < frameBytes; i += 4)
        {
            bytes[i] = (byte)(b + (i / 4) % 251);
            bytes[i + 1] = (byte)(g + (i / 4) % 241);
            bytes[i + 2] = (byte)(r + (i / 4) % 239);
            bytes[i + 3] = a;
        }
        return bytes;
    }

    private static byte[] CreateJpeg(int width, int height, Action<Graphics> draw)
    {
        using var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Black);
            draw(graphics);
        }
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
    }
}
