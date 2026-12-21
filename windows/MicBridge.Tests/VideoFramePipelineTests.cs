using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.MemoryMappedFiles;
using MicBridge.Core.Video;

namespace MicBridge.Tests;

public class VideoFramePipelineTests
{
    [Fact]
    public async Task Keepalive_WaitsForFirstFrame_ThenRepublishesLastFrameDuringPause()
    {
        var fake = new FakePublisher();
        var options = new VideoFramePipelineOptions
        {
            PublisherFactory = _ => fake,
            KeepaliveIntervalMs = 60,
            PublishMinIntervalMs = 0,
            StatsIntervalMs = 60_000,
            EnableStatsLog = false,
        };
        await using var pipeline = new VideoFramePipeline(options);

        pipeline.SetSessionActive(true);
        await Task.Delay(180);
        Assert.Equal(0, fake.CallCount);
        Assert.Equal(0, pipeline.KeepalivePublished);
        Assert.Equal(0, pipeline.FramesPublished);

        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, CreateSolidJpeg(1280, 720, Color.Red)));
        await WaitUntilAsync(() => pipeline.FramesPublished >= 1 && fake.CallCount >= 1);
        long firstCapturedMs = fake.LastCapturedMs;
        var first = fake.LastCall;
        Assert.True(first.Red > 150 && first.Green < 90 && first.Blue < 90, $"first={first}");
        Assert.Equal(255, first.Alpha);

        await WaitUntilAsync(() => pipeline.KeepalivePublished >= 2);
        Assert.True(fake.CallCount >= 3, $"calls={fake.CallCount}");
        Assert.Equal(firstCapturedMs, fake.LastCapturedMs);
        Assert.True(fake.LastCall.Red > 150 && fake.LastCall.Green < 90, $"keepalive frame changed: {fake.LastCall}");

        pipeline.SetSessionActive(false);
        await Task.Delay(60);
        long countAfterClose = fake.CallCount;
        await Task.Delay(180);
        Assert.Equal(countAfterClose, fake.CallCount);
    }

    [Fact]
    public async Task Keepalive_StopsAfterSessionClosed_AndNewSessionWaitsForFreshFrame()
    {
        var fake = new FakePublisher();
        var options = new VideoFramePipelineOptions
        {
            PublisherFactory = _ => fake,
            KeepaliveIntervalMs = 50,
            PublishMinIntervalMs = 0,
            StatsIntervalMs = 60_000,
            EnableStatsLog = false,
        };
        await using var pipeline = new VideoFramePipeline(options);

        pipeline.SetSessionActive(true);
        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, CreateSolidJpeg(1280, 720, Color.Red)));
        await WaitUntilAsync(() => pipeline.KeepalivePublished >= 1);

        pipeline.SetSessionActive(false);
        await Task.Delay(50);
        long callsClosed = fake.CallCount;
        await Task.Delay(150);
        Assert.Equal(callsClosed, fake.CallCount);
        Assert.False(pipeline.SessionActive);

        // Новая сессия без нового кадра не должна публиковать старый кадр прошлой сессии.
        pipeline.SetSessionActive(true);
        await Task.Delay(170);
        Assert.Equal(callsClosed, fake.CallCount);
        long publishedBeforeNewFrame = pipeline.FramesPublished;
        long keepaliveBeforeSecondFrame = pipeline.KeepalivePublished;

        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, CreateSolidJpeg(1280, 720, Color.Blue)));
        await WaitUntilAsync(() => pipeline.FramesPublished > publishedBeforeNewFrame);
        Assert.Equal(publishedBeforeNewFrame + 1, pipeline.FramesPublished);
        var last = fake.LastCall;
        Assert.True(last.Blue > 150 && last.Red < 90, $"new frame={last}");
        Assert.Equal(2, pipeline.FramesPublished);

        await WaitUntilAsync(() => pipeline.KeepalivePublished > keepaliveBeforeSecondFrame);
        Assert.True(fake.LastCall.Blue > 150 && fake.LastCall.Red < 90, $"keepalive of new frame={fake.LastCall}");
    }

    [Fact]
    public async Task NewFrames_HavePriorityOverKeepalive_AndAreAllDecodedAndPublished()
    {
        var fake = new FakePublisher();
        var options = new VideoFramePipelineOptions
        {
            PublisherFactory = _ => fake,
            KeepaliveIntervalMs = 60,
            PublishMinIntervalMs = 0,
            StatsIntervalMs = 60_000,
            EnableStatsLog = false,
        };
        await using var pipeline = new VideoFramePipeline(options);
        pipeline.SetSessionActive(true);

        byte[] red = CreateSolidJpeg(1280, 720, Color.Red);
        byte[] blue = CreateSolidJpeg(1280, 720, Color.Blue);
        byte[] green = CreateSolidJpeg(1280, 720, Color.Lime);
        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, red));
        await WaitUntilAsync(() => pipeline.FramesPublished == 1);
        await WaitUntilAsync(() => pipeline.KeepalivePublished >= 1);

        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, blue));
        await WaitUntilAsync(() => pipeline.FramesPublished == 2);
        Assert.True(fake.LastCall.Blue > 150 && fake.LastCall.Red < 90, $"blue={fake.LastCall}");

        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, green));
        await WaitUntilAsync(() => pipeline.FramesPublished == 3);
        Assert.True(fake.LastCall.Green > 150 && fake.LastCall.Red < 90, $"green={fake.LastCall}");

        await WaitUntilAsync(() => pipeline.KeepalivePublished >= 2);
        Assert.True(fake.LastCall.Green > 150 && fake.LastCall.Red < 90, $"green keepalive={fake.LastCall}");
        Assert.Equal(3, pipeline.FramesPublished);
        Assert.Equal(3, pipeline.FramesDecoded);
        Assert.Equal(3, pipeline.FramesReceived);
    }

    [Fact]
    public async Task Counters_TrackReceivedDecodedPublishedKeepaliveAndErrors()
    {
        var fake = new FakePublisher();
        var options = new VideoFramePipelineOptions
        {
            PublisherFactory = _ => fake,
            KeepaliveIntervalMs = 50,
            PublishMinIntervalMs = 0,
            StatsIntervalMs = 60_000,
            EnableStatsLog = false,
        };
        await using var pipeline = new VideoFramePipeline(options);
        pipeline.SetSessionActive(true);

        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, CreateSolidJpeg(1280, 720, Color.Red)));
        await WaitUntilAsync(() => pipeline.FramesPublished == 1);
        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, new byte[200]));
        await WaitUntilAsync(() => pipeline.DecodeErrors == 1);
        await WaitUntilAsync(() => pipeline.KeepalivePublished >= 1);

        Assert.Equal(2, pipeline.FramesReceived);
        Assert.Equal(1, pipeline.FramesDecoded);
        Assert.Equal(1, pipeline.FramesPublished);
        Assert.Equal(1, pipeline.DecodeErrors);
        Assert.True(pipeline.KeepalivePublished >= 1);
        Assert.True(fake.CallCount >= 2);
    }

    [Fact]
    public async Task InactiveSession_IgnoresSubmittedFrames()
    {
        var fake = new FakePublisher();
        var options = new VideoFramePipelineOptions
        {
            PublisherFactory = _ => fake,
            KeepaliveIntervalMs = 50,
            PublishMinIntervalMs = 0,
            StatsIntervalMs = 60_000,
            EnableStatsLog = false,
        };
        await using var pipeline = new VideoFramePipeline(options);

        pipeline.Submit(new VideoJpegFrame(0, 1280, 720, CreateSolidJpeg(1280, 720, Color.Red)));
        await Task.Delay(120);
        Assert.Equal(0, pipeline.FramesReceived);
        Assert.Equal(0, pipeline.FramesDecoded);
        Assert.Equal(0, pipeline.FramesPublished);
        Assert.Equal(0, fake.CallCount);
    }

    [Fact]
    public async Task Keepalive_UpdatesSharedMemoryHeartbeatButKeepsFrameTimestamp()
    {
        string sectionName = "Local\\MicBridge.Test.Keepalive." + Guid.NewGuid().ToString("N");
        string? previousEnv = Environment.GetEnvironmentVariable(SharedFrameLayout.SectionEnvVar);
        const uint width = SharedFrameLayout.DefaultWidth;
        const uint height = SharedFrameLayout.DefaultHeight;
        int frameBytes = SharedFrameLayout.FrameBytes(width, height);
        int totalBytes = SharedFrameLayout.TotalBytes(width, height);
        try
        {
            using var section = MemoryMappedFile.CreateNew(sectionName, totalBytes);
            using var accessor = section.CreateViewAccessor(0, totalBytes, MemoryMappedFileAccess.ReadWrite);
            InitializeHeader(accessor, width, height);
            Environment.SetEnvironmentVariable(SharedFrameLayout.SectionEnvVar, sectionName);

            var options = new VideoFramePipelineOptions
            {
                KeepaliveIntervalMs = 80,
                PublishMinIntervalMs = 0,
                StatsIntervalMs = 60_000,
                EnableStatsLog = false,
            };
            await using var pipeline = new VideoFramePipeline(options);
            pipeline.SetSessionActive(true);
            pipeline.Submit(new VideoJpegFrame(0, 1280, 720, CreateSolidJpeg(1280, 720, Color.Red)));
            await WaitUntilAsync(() => pipeline.FramesPublished >= 1);

            long seq1 = accessor.ReadInt64(SharedFrameLayout.OffsetSequence);
            long heartbeat1 = accessor.ReadInt64(SharedFrameLayout.OffsetHeartbeatMs);
            long timestamp1 = accessor.ReadInt64(SharedFrameLayout.OffsetFrameTimestampMs);
            int generation1 = accessor.ReadInt32(SharedFrameLayout.OffsetGeneration);
            Assert.Equal(0, accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot));

            await WaitUntilAsync(() => pipeline.KeepalivePublished >= 2);
            long seq2 = accessor.ReadInt64(SharedFrameLayout.OffsetSequence);
            long heartbeat2 = accessor.ReadInt64(SharedFrameLayout.OffsetHeartbeatMs);
            long timestamp2 = accessor.ReadInt64(SharedFrameLayout.OffsetFrameTimestampMs);
            int generation2 = accessor.ReadInt32(SharedFrameLayout.OffsetGeneration);
            Assert.True(seq2 > seq1, $"seq {seq1} -> {seq2}");
            Assert.True(generation2 > generation1, $"generation {generation1} -> {generation2}");
            Assert.True(heartbeat2 >= heartbeat1, $"heartbeat {heartbeat1} -> {heartbeat2}");
            Assert.Equal(timestamp1, timestamp2);
            Assert.Equal(0, (int)(seq2 & 1));

            int activeSlot = accessor.ReadInt32(SharedFrameLayout.OffsetActiveSlot);
            Assert.InRange(activeSlot, 0, (int)SharedFrameLayout.SlotCount - 1);
            byte[] slot = new byte[frameBytes];
            int slotBytes = SharedFrameLayout.SlotBytes(width, height);
            accessor.ReadArray(SharedFrameLayout.HeaderSize + (long)activeSlot * slotBytes, slot, 0, frameBytes);
            int center = (JpegFrameDecoder.TargetHeight / 2) * JpegFrameDecoder.TargetStride + (JpegFrameDecoder.TargetWidth / 2) * 4;
            Assert.True(slot[center + 2] > 150 && slot[center + 1] < 90, $"slot center B={slot[center]} G={slot[center + 1]} R={slot[center + 2]}");

            pipeline.SetSessionActive(false);
            await Task.Delay(80);
            long seqClosed = accessor.ReadInt64(SharedFrameLayout.OffsetSequence);
            await Task.Delay(220);
            Assert.Equal(seqClosed, accessor.ReadInt64(SharedFrameLayout.OffsetSequence));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SharedFrameLayout.SectionEnvVar, previousEnv);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 4000)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.ElapsedMilliseconds > timeoutMs)
                throw new TimeoutException("Условие не выполнилось вовремя");
            await Task.Delay(10);
        }
    }

    private static byte[] CreateSolidJpeg(int width, int height, Color color)
    {
        using var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
            graphics.Clear(color);
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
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

    private sealed class FakePublisher : IVideoFramePublisher
    {
        private readonly object _gate = new();
        private readonly List<(byte Blue, byte Green, byte Red, byte Alpha, long CapturedMs)> _calls = new();

        public string SectionName => "fake";
        public int CallCount { get { lock (_gate) return _calls.Count; } }
        public (byte Blue, byte Green, byte Red, byte Alpha) LastCall
        {
            get
            {
                lock (_gate)
                {
                    var c = _calls[^1];
                    return (c.Blue, c.Green, c.Red, c.Alpha);
                }
            }
        }
        public long LastCapturedMs { get { lock (_gate) return _calls[^1].CapturedMs; } }

        public void Publish(ReadOnlySpan<byte> bgra, long capturedMs)
        {
            int i = (JpegFrameDecoder.TargetHeight / 2) * JpegFrameDecoder.TargetStride + (JpegFrameDecoder.TargetWidth / 2) * 4;
            lock (_gate)
                _calls.Add((bgra[i], bgra[i + 1], bgra[i + 2], bgra[i + 3], capturedMs));
        }

        public void Dispose() { }
    }
}
