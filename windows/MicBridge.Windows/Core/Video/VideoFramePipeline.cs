using System.Threading.Channels;

namespace MicBridge.Core.Video;

/// <summary>Абстракция писателя кадров в разделяемую память (в тестах подменяется fake-публикатором).</summary>
public interface IVideoFramePublisher : IDisposable
{
    string SectionName { get; }
    void Publish(ReadOnlySpan<byte> bgra, long capturedMs);
}

public sealed class VideoFramePipelineOptions
{
    public Func<long>? NowMs { get; init; }
    public Func<int, IVideoFramePublisher>? PublisherFactory { get; init; }
    public int PublishMinIntervalMs { get; init; } = VideoProtocolConstants.PublishMinIntervalMs;
    public int KeepaliveIntervalMs { get; init; } = 200;
    public int StatsIntervalMs { get; init; } = 5000;
    public bool EnableStatsLog { get; init; } = true;
}

/// <summary>
/// Конвейер декодирования последнего JPEG-кадра в фоне и публикации BGRA32 1280×720 в разделяемую память.
/// Промежуточные кадры при занятом декодировании отбрасываются (канал ёмкостью 1 с DropOldest).
/// Троттлинг публикации не блокирует чтение новых кадров: пришедший кадр сразу декодируется и заменяет
/// ожидающий публикации, публикация происходит по достижении минимального интервала.
/// При активной видео-сессии и паузе в поступлении новых кадров повторно публикует последний
/// успешно декодированный кадр (keepalive heartbeat), пока сессия не закрыта.
/// </summary>
public sealed class VideoFramePipeline : IAsyncDisposable
{
    private readonly record struct PendingFrame(VideoJpegFrame Frame, int Epoch);

    private readonly Channel<PendingFrame> _frames = Channel.CreateBounded<PendingFrame>(new BoundedChannelOptions(1)
    {
        SingleReader = true,
        SingleWriter = false,
        FullMode = BoundedChannelFullMode.DropOldest,
        AllowSynchronousContinuations = false,
    });
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly Task _worker;
    private readonly JpegFrameDecodeSession _decoder = new();
    private readonly byte[] _decoded = new byte[JpegFrameDecoder.FrameBytes];
    private readonly Func<long> _nowMs;
    private readonly Func<int, IVideoFramePublisher> _publisherFactory;
    private readonly int _publishMinIntervalMs;
    private readonly int _keepaliveIntervalMs;
    private readonly int _statsIntervalMs;
    private readonly bool _enableStatsLog;
    private readonly object _statsGate = new();

    private IVideoFramePublisher? _publisher;
    private bool _firstOpenAttemptDone;
    private long _lastOpenAttemptTick;
    private long _lastPublishTick;
    private long _lastRealPublishTick;
    private long _lastRealFrameCapturedMs;
    private int _sessionActive;
    private int _sessionEpoch;
    private int _hasLastFrame;
    private bool _hasPendingPublish;
    private int _pendingEpoch;
    private long _pendingCapturedMs;
    private long _lastStatsLogTick;
    private bool _sessionStatsOpen;
    private long _sessionStartReceived;
    private long _sessionStartDecoded;
    private long _sessionStartPublished;
    private long _sessionStartKeepalive;
    private long _sessionStartErrors;
    private long _sessionStartMs;
    private bool? _publisherAvailable;
    private long _framesReceived;
    private long _framesDecoded;
    private long _framesPublished;
    private long _keepalivePublished;
    private long _decodeErrors;

    public event Action<bool>? PublisherAvailableChanged;

    public bool? PublisherAvailable => _publisherAvailable;
    public long FramesReceived => Volatile.Read(ref _framesReceived);
    public long FramesDecoded => Volatile.Read(ref _framesDecoded);
    public long FramesPublished => Volatile.Read(ref _framesPublished);
    public long KeepalivePublished => Volatile.Read(ref _keepalivePublished);
    public long DecodeErrors => Volatile.Read(ref _decodeErrors);
    public bool SessionActive => Volatile.Read(ref _sessionActive) != 0;

    public VideoFramePipeline() : this(new VideoFramePipelineOptions())
    {
    }

    public VideoFramePipeline(VideoFramePipelineOptions options)
    {
        options ??= new VideoFramePipelineOptions();
        _nowMs = options.NowMs ?? (() => Environment.TickCount64);
        _publisherFactory = options.PublisherFactory ?? (timeoutMs =>
            new SharedFramePublisher(
                null,
                SharedFrameLayout.DefaultWidth,
                SharedFrameLayout.DefaultHeight,
                timeoutMs: timeoutMs));
        _publishMinIntervalMs = Math.Max(0, options.PublishMinIntervalMs);
        _keepaliveIntervalMs = Math.Max(1, options.KeepaliveIntervalMs);
        _statsIntervalMs = Math.Max(1, options.StatsIntervalMs);
        _enableStatsLog = options.EnableStatsLog;

        long now = _nowMs();
        _lastPublishTick = now;
        _lastRealPublishTick = now - _publishMinIntervalMs;
        _lastRealFrameCapturedMs = now;
        _lastStatsLogTick = now;
        _worker = Task.Run(WorkerLoopAsync);
    }

    /// <summary>Открывает/закрывает видео-сессию. При закрытии keepalive прекращается, статистика пишется в журнал.</summary>
    public void SetSessionActive(bool active)
    {
        if (active)
        {
            if (Interlocked.CompareExchange(ref _sessionActive, 1, 0) != 0)
                return;
            Interlocked.Increment(ref _sessionEpoch);
            Volatile.Write(ref _hasLastFrame, 0);
            long now = _nowMs();
            lock (_statsGate)
            {
                _sessionStartReceived = FramesReceived;
                _sessionStartDecoded = FramesDecoded;
                _sessionStartPublished = FramesPublished;
                _sessionStartKeepalive = KeepalivePublished;
                _sessionStartErrors = DecodeErrors;
                _sessionStartMs = now;
                _sessionStatsOpen = true;
            }
            Interlocked.Exchange(ref _lastStatsLogTick, now);
            Wake();
            return;
        }

        if (Interlocked.Exchange(ref _sessionActive, 0) == 0)
            return;
        Interlocked.Increment(ref _sessionEpoch);
        Volatile.Write(ref _hasLastFrame, 0);
        // _hasPendingPublish очищается worker-потоком при смене epoch/active.
        Wake();
        if (_enableStatsLog)
            LogSessionStats("закрытие сессии", closeSession: true);
        else
            CloseSessionStats();
    }

    public void Submit(VideoJpegFrame frame)
    {
        if (frame == null || _cts.IsCancellationRequested)
            return;
        if (Volatile.Read(ref _sessionActive) == 0)
            return;
        int epoch = Volatile.Read(ref _sessionEpoch);
        Interlocked.Increment(ref _framesReceived);
        _frames.Writer.TryWrite(new PendingFrame(frame, epoch));
        Wake();
    }

    private void Wake()
    {
        try { _wake.Release(); }
        catch (SemaphoreFullException) { }
        catch (ObjectDisposedException) { }
    }

    private async Task WorkerLoopAsync()
    {
        var reader = _frames.Reader;
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                if (reader.TryRead(out var envelope))
                {
                    var latest = envelope;
                    while (reader.TryRead(out var next))
                        latest = next;
                    DecodeLatest(latest);
                    continue;
                }

                if (_hasPendingPublish && !IsSessionEpochActive(_pendingEpoch))
                    _hasPendingPublish = false;

                if (_hasPendingPublish)
                {
                    long now = _nowMs();
                    if (now - _lastRealPublishTick >= _publishMinIntervalMs)
                    {
                        TryPublishPending(_pendingEpoch, now);
                        continue;
                    }
                }

                if (!_hasPendingPublish && TryKeepalive())
                    continue;

                MaybeLogPeriodicStats();

                int waitMs = ComputeWaitMs();
                try
                {
                    if (waitMs == Timeout.Infinite)
                        await _wake.WaitAsync(_cts.Token).ConfigureAwait(false);
                    else
                        await _wake.WaitAsync(waitMs, _cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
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
            try { _decoder.Dispose(); } catch { }
            try { _wake.Dispose(); } catch { }
            bool wasActive = Interlocked.Exchange(ref _sessionActive, 0) != 0;
            if (wasActive)
            {
                Interlocked.Increment(ref _sessionEpoch);
                Volatile.Write(ref _hasLastFrame, 0);
                _hasPendingPublish = false;
            }
            if (_enableStatsLog)
                LogSessionStats("остановка конвейера", closeSession: true);
            else
                CloseSessionStats();
        }
    }

    private bool IsSessionEpochActive(int epoch) =>
        Volatile.Read(ref _sessionActive) != 0 && Volatile.Read(ref _sessionEpoch) == epoch;

    private void DecodeLatest(PendingFrame pending)
    {
        if (!IsSessionEpochActive(pending.Epoch))
            return;

        try
        {
            _decoder.DecodeToBgra(pending.Frame.Jpeg, _decoded);
            Interlocked.Increment(ref _framesDecoded);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _decodeErrors);
            AppLog.Warn($"Не удалось декодировать JPEG-кадр видео ({pending.Frame.Jpeg.Length} байт): {ex.Message}");
            return;
        }

        if (!IsSessionEpochActive(pending.Epoch))
            return;
        _pendingEpoch = pending.Epoch;
        _pendingCapturedMs = _nowMs();
        _hasPendingPublish = true;
    }

    private void TryPublishPending(int epoch, long now)
    {
        if (!IsSessionEpochActive(epoch))
        {
            _hasPendingPublish = false;
            return;
        }

        EnsurePublisher();
        var publisher = _publisher;
        if (publisher == null)
        {
            _hasPendingPublish = false;
            return;
        }
        if (!IsSessionEpochActive(epoch))
        {
            _hasPendingPublish = false;
            return;
        }

        long capturedMs = _pendingCapturedMs;
        try
        {
            publisher.Publish(_decoded, capturedMs);
            _lastRealPublishTick = now;
            _lastPublishTick = now;
            _lastRealFrameCapturedMs = capturedMs;
            Volatile.Write(ref _hasLastFrame, 1);
            Interlocked.Increment(ref _framesPublished);
            _hasPendingPublish = false;
        }
        catch (Exception ex)
        {
            _hasPendingPublish = false;
            AppLog.Warn($"Не удалось опубликовать видеокадр в разделяемую память: {ex.Message}");
            try { publisher.Dispose(); } catch { }
            if (ReferenceEquals(_publisher, publisher))
                _publisher = null;
            SetPublisherAvailable(false);
        }
    }

    private bool TryKeepalive()
    {
        if (Volatile.Read(ref _sessionActive) == 0 || Volatile.Read(ref _hasLastFrame) == 0)
            return false;
        var publisher = _publisher;
        if (publisher == null)
            return false;

        long now = _nowMs();
        if (now - _lastRealPublishTick < _keepaliveIntervalMs ||
            now - _lastPublishTick < _keepaliveIntervalMs)
        {
            return false;
        }

        try
        {
            publisher.Publish(_decoded, _lastRealFrameCapturedMs);
            _lastPublishTick = now;
            Interlocked.Increment(ref _keepalivePublished);
        }
        catch (Exception ex)
        {
            _lastPublishTick = now;
            AppLog.Warn($"Не удалось опубликовать keepalive-кадр в разделяемую память: {ex.Message}");
            try { publisher.Dispose(); } catch { }
            if (ReferenceEquals(_publisher, publisher))
                _publisher = null;
            SetPublisherAvailable(false);
        }
        return true;
    }

    private void EnsurePublisher()
    {
        if (_publisher != null)
            return;
        long now = _nowMs();
        if (_firstOpenAttemptDone && now - _lastOpenAttemptTick < 2000)
            return;
        bool first = !_firstOpenAttemptDone;
        _firstOpenAttemptDone = true;
        _lastOpenAttemptTick = now;
        try
        {
            _publisher = _publisherFactory(first ? 5000 : 500);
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

    private int ComputeWaitMs()
    {
        if (_cts.IsCancellationRequested)
            return 0;
        if (Volatile.Read(ref _sessionActive) == 0)
            return Timeout.Infinite;

        long now = _nowMs();
        long? nextDue = null;

        if (_hasPendingPublish)
        {
            long publishDue = _lastRealPublishTick + _publishMinIntervalMs;
            if (publishDue <= now)
                return 0;
            nextDue = publishDue;
        }
        else
        {
            if (_enableStatsLog)
            {
                long statsDue = Interlocked.Read(ref _lastStatsLogTick) + _statsIntervalMs;
                if (statsDue <= now)
                    return 0;
                nextDue = statsDue;
            }

            if (Volatile.Read(ref _hasLastFrame) != 0 && _publisher != null)
            {
                long keepaliveDue = Math.Max(_lastRealPublishTick, _lastPublishTick) + _keepaliveIntervalMs;
                if (keepaliveDue <= now)
                    return 0;
                nextDue = nextDue.HasValue ? Math.Min(nextDue.Value, keepaliveDue) : keepaliveDue;
            }
        }

        if (!nextDue.HasValue)
            return Timeout.Infinite;
        long wait = nextDue.Value - now;
        if (wait < 1)
            wait = 1;
        if (wait > int.MaxValue)
            wait = int.MaxValue;
        return (int)wait;
    }

    private void MaybeLogPeriodicStats()
    {
        if (!_enableStatsLog || Volatile.Read(ref _sessionActive) == 0)
            return;
        long now = _nowMs();
        long last = Interlocked.Read(ref _lastStatsLogTick);
        if (now - last < _statsIntervalMs)
            return;
        if (Interlocked.CompareExchange(ref _lastStatsLogTick, now, last) != last)
            return;
        LogSessionStats("периодически", closeSession: false);
    }

    private void CloseSessionStats()
    {
        lock (_statsGate)
            _sessionStatsOpen = false;
    }

    private void LogSessionStats(string reason, bool closeSession)
    {
        long recv, decoded, published, keepalive, errors, elapsed;
        lock (_statsGate)
        {
            if (!_sessionStatsOpen)
                return;
            if (closeSession)
                _sessionStatsOpen = false;
            long now = _nowMs();
            recv = FramesReceived - _sessionStartReceived;
            decoded = FramesDecoded - _sessionStartDecoded;
            published = FramesPublished - _sessionStartPublished;
            keepalive = KeepalivePublished - _sessionStartKeepalive;
            errors = DecodeErrors - _sessionStartErrors;
            elapsed = Math.Max(1, now - _sessionStartMs);
        }
        double fps = published * 1000.0 / elapsed;
        AppLog.Info($"Видео-сессия ({reason}): получено {recv}, декодировано {decoded}, опубликовано {published} (+ keepalive {keepalive}), ошибок {errors}, длительность {elapsed} мс, средний fps {fps:F1}");
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts.IsCancellationRequested)
            return;
        _cts.Cancel();
        _frames.Writer.TryComplete();
        Wake();
        try
        {
            var all = Task.WhenAll(_worker);
            await Task.WhenAny(all, Task.Delay(6000)).ConfigureAwait(false);
        }
        catch { }
        try { _cts.Dispose(); } catch { }
    }
}
