using System.Net;
using System.Net.Sockets;
using MicBridge.Core.Localization;

namespace MicBridge.Core.Video;

/// <summary>
/// Отдельный TCP-сервер видео (порт audioPort+1, протокол MBV1 из docs/webcam.md §3).
/// Принимает одного видео-клиента и только при активной аудиосессии; кадры JPEG декодируются
/// в фоне и публикуются в разделяемую память для media source виртуальной камеры.
/// </summary>
public sealed class VideoServer : IAsyncDisposable
{
    private readonly int _port;
    private readonly Func<bool> _audioSessionActive;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _gate = new();
    private readonly HashSet<Task> _handlers = new();
    private TcpListener? _listener;
    private Task? _acceptTask;
    private VideoSession? _activeSession;
    private VideoFramePipeline? _pipeline;
    private int _stopped;

    public event Action<bool>? ActiveChanged;
    public event Action<bool>? PublisherAvailableChanged;

    public int Port => _port;
    public bool Active => Volatile.Read(ref _activeSession) != null;
    public VideoFramePipeline? Pipeline => _pipeline;

    public VideoServer(int port, Func<bool> audioSessionActive)
    {
        _port = port;
        _audioSessionActive = audioSessionActive ?? throw new ArgumentNullException(nameof(audioSessionActive));
    }

    public void Start()
    {
        _pipeline = new VideoFramePipeline();
        _pipeline.PublisherAvailableChanged += available =>
        {
            try { PublisherAvailableChanged?.Invoke(available); } catch { }
        };
        _acceptTask = Task.Run(AcceptLoopAsync);
    }

    private async Task AcceptLoopAsync()
    {
        var listener = new TcpListener(IPAddress.Any, _port);
        try
        {
            listener.Start();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Видеосервер не смог занять порт {_port}: {ex.Message}");
            return;
        }

        _listener = listener;
        AppLog.Info($"Видеосервер слушает 0.0.0.0:{_port} (IPv4)");
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient tcp;
                try
                {
                    tcp = await listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }
                catch (SocketException) when (_cts.IsCancellationRequested) { break; }
                catch (SocketException ex)
                {
                    AppLog.Warn($"Видеосервер: ошибка приёма подключения: {ex.Message}");
                    continue;
                }

                var task = Task.Run(() => HandleClientAsync(tcp), CancellationToken.None);
                lock (_gate)
                    _handlers.Add(task);
                _ = task.ContinueWith(t =>
                {
                    lock (_gate)
                        _handlers.Remove(t);
                }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
        finally
        {
            try { listener.Stop(); } catch { }
        }
    }

    private async Task HandleClientAsync(TcpClient tcp)
    {
        string remote = "?";
        try
        {
            using (tcp)
            {
                tcp.NoDelay = true;
                if (tcp.Client.RemoteEndPoint is IPEndPoint ep)
                    remote = ep.Address.ToString();

                var stream = tcp.GetStream();
                VideoFrameHeader header;
                byte[] payload;
                using (var helloTs = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token))
                {
                    helloTs.CancelAfter(VideoProtocolConstants.HelloTimeoutMs);
                    try
                    {
                        (header, payload) = await VideoFrameCodec.ReadFrameAsync(stream, helloTs.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!_cts.IsCancellationRequested)
                    {
                        AppLog.Info($"Видео-клиент {remote} не прислал HELLO за 3 с — соединение закрыто");
                        return;
                    }
                    catch (OperationCanceledException) { return; }
                    catch (VideoProtocolException ex)
                    {
                        AppLog.Warn($"Видео-клиент {remote}: {ex.ErrorCode} — {ex.Message}");
                        await TrySendHandshakeErrorAsync(stream, ex.ErrorCode, Loc.T(L.VideoErrorProtocol), _cts.Token).ConfigureAwait(false);
                        return;
                    }
                    catch (EndOfStreamException) { return; }
                    catch (IOException) { return; }
                    catch (ObjectDisposedException) { return; }
                }

                if (header.Type != VideoProtocolConstants.TypeHello)
                {
                    AppLog.Warn($"Видео-клиент {remote}: первый кадр не HELLO (тип {header.Type})");
                    await TrySendHandshakeErrorAsync(stream, "protocol_error", Loc.T(L.VideoErrorProtocol), _cts.Token).ConfigureAwait(false);
                    return;
                }

                var parsed = VideoHelloParser.Parse(payload);
                if (parsed.Status == VideoHelloParseStatus.InvalidJson)
                {
                    AppLog.Warn($"Видео-клиент {remote}: некорректный HELLO — {parsed.Error}");
                    await TrySendHandshakeErrorAsync(stream, "protocol_error", Loc.T(L.VideoErrorProtocol), _cts.Token).ConfigureAwait(false);
                    return;
                }
                if (parsed.Status == VideoHelloParseStatus.Unsupported || parsed.Hello == null)
                {
                    AppLog.Info($"Видео-клиент {remote}: unsupported_video — {parsed.Error}");
                    await TrySendHandshakeAckErrorAsync(stream, "unsupported_video", Loc.T(L.VideoErrorUnsupported), _cts.Token).ConfigureAwait(false);
                    return;
                }

                VideoSession? session = null;
                string? rejectError = null;
                string? rejectMessage = null;
                lock (_gate)
                {
                    if (_activeSession != null)
                    {
                        rejectError = "busy";
                        rejectMessage = Loc.T(L.ServerBusy);
                    }
                    else if (!_audioSessionActive())
                    {
                        rejectError = "not_connected";
                        rejectMessage = Loc.T(L.VideoErrorNotConnected);
                    }
                    else
                    {
                        session = new VideoSession(this, tcp, stream, parsed.Hello, remote, _pipeline!);
                        _activeSession = session;
                    }
                }

                if (session == null)
                {
                    AppLog.Info($"Видео-клиент {remote} отклонён: {rejectError}");
                    await TrySendHandshakeAckErrorAsync(stream, rejectError ?? "not_connected", rejectMessage ?? Loc.T(L.VideoErrorNotConnected), _cts.Token).ConfigureAwait(false);
                    return;
                }

                try
                {
                    await session.RunAsync(parsed.Hello, _cts.Token).ConfigureAwait(false);
                }
                finally
                {
                    lock (_gate)
                    {
                        if (ReferenceEquals(_activeSession, session))
                            _activeSession = null;
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (IOException) { }
        catch (Exception ex)
        {
            AppLog.Warn($"Видео-соединение {remote} завершилось с ошибкой: {ex.GetType().Name}: {ex.Message}");
        }
    }

    internal void RaiseActive(bool active)
    {
        try { ActiveChanged?.Invoke(active); } catch { }
    }

    /// <summary>Закрывает активное видео-соединение (например, при завершении аудиосессии).</summary>
    public void CloseActiveSession(string reason)
    {
        VideoSession? session;
        lock (_gate)
            session = _activeSession;
        if (session != null)
        {
            AppLog.Info($"Закрытие видео-сессии: {reason}");
            session.ForceClose(reason);
        }
    }

    private static async Task TrySendHandshakeAckErrorAsync(NetworkStream stream, string error, string message, CancellationToken ct)
    {
        try
        {
            var payload = VideoProtocolMessages.AckError(error, message);
            await SendDirectAsync(stream, VideoProtocolConstants.TypeAck, 0, payload, ct).ConfigureAwait(false);
        }
        catch { }
    }

    private static async Task TrySendHandshakeErrorAsync(NetworkStream stream, string error, string message, CancellationToken ct)
    {
        try
        {
            var payload = VideoProtocolMessages.Error(error, message);
            await SendDirectAsync(stream, VideoProtocolConstants.TypeError, 0, payload, ct).ConfigureAwait(false);
        }
        catch { }
    }

    private static async Task SendDirectAsync(NetworkStream stream, byte type, uint seq, byte[] payload, CancellationToken ct)
    {
        using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        sendCts.CancelAfter(VideoProtocolConstants.SendTimeoutMs);
        byte[] frame = VideoFrameCodec.Encode(type, seq, payload);
        await stream.WriteAsync(frame, sendCts.Token).ConfigureAwait(false);
    }

    public async Task StopAsync()
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0)
            return;
        try { _cts.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        CloseActiveSession("остановка сервера");
        if (_acceptTask != null)
        {
            try { await Task.WhenAny(_acceptTask, Task.Delay(2000)).ConfigureAwait(false); } catch { }
        }
        Task[] pending;
        lock (_gate)
            pending = _handlers.ToArray();
        if (pending.Length > 0)
        {
            try { await Task.WhenAny(Task.WhenAll(pending), Task.Delay(3000)).ConfigureAwait(false); } catch { }
        }
        if (_pipeline != null)
        {
            try { await _pipeline.DisposeAsync().ConfigureAwait(false); } catch { }
        }
        AppLog.Info($"Видеосервер остановлен (порт {_port})");
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        try { _cts.Dispose(); } catch { }
    }

    private sealed class VideoSession
    {
        private readonly VideoServer _server;
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly string _remote;
        private readonly VideoFramePipeline _pipeline;
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private readonly CancellationTokenSource _closeCts = new();
        private uint _nextSeq;
        private int _closed;
        private string? _closeReason;

        public VideoSession(VideoServer server, TcpClient tcp, NetworkStream stream, VideoHello hello, string remote, VideoFramePipeline pipeline)
        {
            _server = server;
            _tcp = tcp;
            _stream = stream;
            _remote = remote;
            _pipeline = pipeline;
        }

        public void ForceClose(string reason)
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0)
                return;
            _closeReason = reason;
            try { _closeCts.Cancel(); } catch { }
            try { _stream.Socket.Shutdown(SocketShutdown.Both); } catch { }
            try { _tcp.Close(); } catch { }
        }

        public async Task RunAsync(VideoHello hello, CancellationToken serverToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(serverToken, _closeCts.Token);
            bool activeRaised = false;
            string reason = "клиент отключился";
            try
            {
                byte[] ack = VideoProtocolMessages.AckOk(hello.Width, hello.Height, hello.Fps);
                await SendFirstAsync(VideoProtocolConstants.TypeAck, ack, linked.Token).ConfigureAwait(false);
                _pipeline.SetSessionActive(true);
                _server.RaiseActive(true);
                activeRaised = true;
                AppLog.Info($"Видео-клиент подключён: «{(string.IsNullOrEmpty(hello.Device) ? _remote : hello.Device)}» ({_remote}), {hello.Codec} {hello.Width}x{hello.Height}@{hello.Fps}");
                Task pingTask = Task.Run(() => PingLoopAsync(linked.Token));
                try
                {
                    reason = await ReadLoopAsync(linked.Token).ConfigureAwait(false) ?? reason;
                }
                finally
                {
                    try { linked.Cancel(); } catch { }
                    try { await Task.WhenAny(pingTask, Task.Delay(1000)).ConfigureAwait(false); } catch { }
                }
            }
            catch (OperationCanceledException)
            {
                reason = _closeReason ?? "остановка сервера";
            }
            catch (Exception ex)
            {
                reason = _closeReason ?? ("ошибка: " + ex.Message);
            }
            finally
            {
                ForceClose(reason);
                if (activeRaised)
                {
                    _pipeline.SetSessionActive(false);
                    _server.RaiseActive(false);
                }
                AppLog.Info($"Видео-клиент отключён ({_remote}) — {_closeReason ?? reason}");
                try { _writeLock.Dispose(); } catch { }
                try { _closeCts.Dispose(); } catch { }
            }
        }

        private async Task<uint> SendFrameAsync(byte type, byte flags, ReadOnlyMemory<byte> payload, CancellationToken ct, bool first = false)
        {
            await _writeLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                uint seq = first ? 0 : _nextSeq;
                if (first)
                    _nextSeq = 1;
                else
                    _nextSeq++;
                byte[] frame = VideoFrameCodec.Encode(type, seq, payload.Span, flags);
                using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                sendCts.CancelAfter(VideoProtocolConstants.SendTimeoutMs);
                await _stream.WriteAsync(frame, sendCts.Token).ConfigureAwait(false);
                return seq;
            }
            finally
            {
                _writeLock.Release();
            }
        }

        private Task SendFirstAsync(byte type, byte[] payload, CancellationToken ct) =>
            SendFrameAsync(type, 0, payload, ct, first: true);

        private async Task PingLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await Task.Delay(VideoProtocolConstants.PingIntervalMs, ct).ConfigureAwait(false);
                    await SendFrameAsync(VideoProtocolConstants.TypePing, 0, ReadOnlyMemory<byte>.Empty, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                {
                    AppLog.Warn($"Видео-клиент {_remote}: не удалось отправить PING: {ex.Message}");
                    ForceClose("ошибка отправки PING");
                }
            }
        }

        private async Task<string?> ReadLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                VideoFrameHeader header;
                byte[] payload;
                using (var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    readCts.CancelAfter(VideoProtocolConstants.InactivityTimeoutMs);
                    try
                    {
                        (header, payload) = await VideoFrameCodec.ReadFrameAsync(_stream, readCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    {
                        AppLog.Warn($"Видео-клиент {_remote}: нет кадров 6 с — закрываю сессию");
                        await TrySendErrorAsync("timeout", Loc.T(L.ServerClientTimeout), ct).ConfigureAwait(false);
                        return "таймаут неактивности 6 с";
                    }
                    catch (OperationCanceledException) { return _closeReason ?? "остановка сервера"; }
                    catch (EndOfStreamException) { return _closeReason ?? "соединение закрыто клиентом"; }
                    catch (IOException ex) { return _closeReason ?? ("обрыв связи: " + ex.Message); }
                    catch (ObjectDisposedException) { return _closeReason ?? "сокет закрыт"; }
                    catch (VideoProtocolException ex)
                    {
                        AppLog.Warn($"Видео-клиент {_remote}: {ex.ErrorCode} — {ex.Message}");
                        await TrySendErrorAsync(ex.ErrorCode, Loc.T(L.VideoErrorProtocol), ct).ConfigureAwait(false);
                        return "ошибка протокола: " + ex.Message;
                    }
                }

                switch (header.Type)
                {
                    case VideoProtocolConstants.TypeFrame:
                        if (!VideoFrameParser.TryParseFrame(payload, out VideoJpegFrame? frame, out string frameError) || frame == null)
                        {
                            AppLog.Warn($"Видео-клиент {_remote}: некорректный FRAME — {frameError}");
                            await TrySendErrorAsync("protocol_error", Loc.T(L.VideoErrorProtocol), ct).ConfigureAwait(false);
                            return "ошибка протокола: " + frameError;
                        }
                        _pipeline.Submit(frame);
                        break;

                    case VideoProtocolConstants.TypePong:
                        if (payload.Length != 0)
                        {
                            AppLog.Warn($"Видео-клиент {_remote}: PONG с payload {payload.Length} байт");
                            await TrySendErrorAsync("protocol_error", Loc.T(L.VideoErrorProtocol), ct).ConfigureAwait(false);
                            return "ошибка протокола: PONG с payload";
                        }
                        break;

                    case VideoProtocolConstants.TypeBye:
                        return _closeReason ?? "клиент отправил BYE";

                    default:
                        AppLog.Warn($"Видео-клиент {_remote}: неожиданный тип кадра {header.Type}");
                        await TrySendErrorAsync("protocol_error", Loc.T(L.VideoErrorProtocol), ct).ConfigureAwait(false);
                        return $"ошибка протокола: неожиданный тип {header.Type}";
                }
            }
            return _closeReason ?? "сессия завершена";
        }

        private async Task TrySendErrorAsync(string error, string message, CancellationToken ct)
        {
            try
            {
                byte[] payload = VideoProtocolMessages.Error(error, message);
                await SendFrameAsync(VideoProtocolConstants.TypeError, 0, payload, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Видео-клиент {_remote}: не удалось отправить ERROR «{error}»: {ex.Message}");
            }
        }
    }
}
