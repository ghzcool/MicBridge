using System.Threading.Channels;

namespace MicBridge.Core.Video;

/// <summary>
/// Конвейер декодирования последнего JPEG-кадра в фоне и публикации BGRA32 1280×720 в разделяемую память.
/// Промежуточные кадры при занятом декодировании отбрасываются (канал ёмкостью 1 с DropOldest).
/// </summary>
public sealed class VideoFramePipeline : IAsyncDisposable
{
    private readonly Channel<VideoJpegFrame> _frames = Channel.CreateBounded<VideoJpegFrame>(new BoundedChannelOptions(1)
    {
        SingleReader = true,
        SingleWriter = false,
        FullMode = BoundedChannelFullMode.DropOldest,
        AllowSynchronousContinuations = false,
    });
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _worker;
    private readonly byte[] _decoded = new byte[JpegFrameDecoder.FrameBytes];
    private SharedFramePublisher? _publisher;
    private bool _firstOpenAttemptDone;
    private long _lastOpenAttemptTick;
    private long _lastPublishTick;
    private bool? _publisherAvailable;
    private long _framesReceived;
    private long _framesDecoded;
    private long _framesPublished;
    private long _decodeErrors;

    public event Action<bool>? PublisherAvailableChanged;

    public bool? PublisherAvailable => _publisherAvailable;
    public long FramesReceived => Volatile.Read(ref _framesReceived);
    public long FramesDecoded => Volatile.Read(ref _framesDecoded);
    public long FramesPublished => Volatile.Read(ref _framesPublished);
    public long DecodeErrors => Volatile.Read(ref _decodeErrors);

    public VideoFramePipeline()
    {
        _worker = Task.Run(WorkerLoopAsync);
    }

    public void Submit(VideoJpegFrame frame)
    {
        if (frame == null || _cts.IsCancellationRequested)
            return;
        Interlocked.Increment(ref _framesReceived);
        _frames.Writer.TryWrite(frame);
    }

    private async Task WorkerLoopAsync()
    {
        var reader = _frames.Reader;
        try
        {
            while (await reader.WaitToReadAsync(_cts.Token).ConfigureAwait(false))
            {
                VideoJpegFrame? latest = null;
                while (reader.TryRead(out var frame))
                    latest = frame;
                if (latest == null)
                    continue;

                try
                {
                    JpegFrameDecoder.DecodeToBgra(latest.Jpeg, _decoded);
                    Interlocked.Increment(ref _framesDecoded);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _decodeErrors);
                    AppLog.Warn($"Не удалось декодировать JPEG-кадр видео ({latest.Jpeg.Length} байт): {ex.Message}");
                    continue;
                }

                EnsurePublisher();
                if (_publisher == null)
                    continue;

                long elapsed = Environment.TickCount64 - _lastPublishTick;
                if (elapsed < VideoProtocolConstants.PublishMinIntervalMs)
                {
                    try
                    {
                        await Task.Delay((int)(VideoProtocolConstants.PublishMinIntervalMs - elapsed), _cts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }

                try
                {
                    _publisher.Publish(_decoded, Environment.TickCount64);
                    _lastPublishTick = Environment.TickCount64;
                    Interlocked.Increment(ref _framesPublished);
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Не удалось опубликовать видеокадр в разделяемую память: {ex.Message}");
                    try { _publisher.Dispose(); } catch { }
                    _publisher = null;
                    SetPublisherAvailable(false);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            AppLog.Warn($"Конвейер видео завершился с ошибкой: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            try { _publisher?.Dispose(); } catch { }
            _publisher = null;
        }
    }

    private void EnsurePublisher()
    {
        if (_publisher != null)
            return;
        long now = Environment.TickCount64;
        if (_firstOpenAttemptDone && now - _lastOpenAttemptTick < 2000)
            return;
        bool first = !_firstOpenAttemptDone;
        _firstOpenAttemptDone = true;
        _lastOpenAttemptTick = now;
        try
        {
            _publisher = new SharedFramePublisher(
                null,
                SharedFrameLayout.DefaultWidth,
                SharedFrameLayout.DefaultHeight,
                timeoutMs: first ? 5000 : 500);
            SetPublisherAvailable(true);
            AppLog.Info($"Открыта разделяемая память кадров: {_publisher.SectionName}");
        }
        catch (Exception ex)
        {
            SetPublisherAvailable(false);
            AppLog.Warn($"Не удалось открыть разделяемую память кадров ({SharedFrameLayout.ResolveSectionName()}): {ex.Message}");
        }
    }

    private void SetPublisherAvailable(bool available)
    {
        if (_publisherAvailable == available)
            return;
        _publisherAvailable = available;
        try { PublisherAvailableChanged?.Invoke(available); } catch { }
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts.IsCancellationRequested)
            return;
        _cts.Cancel();
        _frames.Writer.TryComplete();
        try
        {
            var all = Task.WhenAll(_worker);
            await Task.WhenAny(all, Task.Delay(6000)).ConfigureAwait(false);
        }
        catch { }
        try { _cts.Dispose(); } catch { }
    }
}
