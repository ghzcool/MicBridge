using System.Net;
using System.Net.Sockets;
using MicBridge.Core.Audio;
using MicBridge.Core.Localization;
using MicBridge.Core.Protocol;

namespace MicBridge.Core.Server;

public enum ServerPhase
{
    Stopped,
    Listening,
    Error,
}

public sealed record ClientInfo(string DisplayName, string RemoteAddress, int RemotePort, string App, string AppVersion);

/// <summary>
/// TCP-сервер MicBridge v1. Один активный клиент; остальные получают HELLO_ACK ok:false, error:"busy".
/// Все операции ввода-вывода асинхронные; события поднимаются из фоновых потоков.
/// </summary>
public sealed class MicServer
{
    private const int HelloTimeoutMs = 3000;
    private const int PingIntervalMs = 2000;
    private const int InactivityTimeoutMs = 6000;
    private const int SendTimeoutMs = 1500;

    private readonly Func<IVirtualMicBackend?> _backendProvider;
    private readonly object _gate = new();
    private ServerRun? _run;

    /// <summary>Фаза сервера: Listening — слушает порт, Stopped — остановлен, Error — ошибка запуска/работы.</summary>
    public event Action<ServerPhase, string?>? PhaseChanged;

    /// <summary>Активный клиент подключён (не null) или отключён (null).</summary>
    public event Action<ClientInfo?>? ClientChanged;

    /// <summary>Состояние микрофона активного клиента (STATE 1 / STATE 0).</summary>
    public event Action<bool>? MicActiveChanged;

    /// <summary>Уровень входящего сигнала 0..1 (пик со сглаживанием), ~20 раз в секунду.</summary>
    public event Action<float>? LevelChanged;

    public MicServer(Func<IVirtualMicBackend?> backendProvider)
    {
        _backendProvider = backendProvider ?? throw new ArgumentNullException(nameof(backendProvider));
    }

    public bool IsListening => Volatile.Read(ref _run)?.Listening ?? false;

    public ClientInfo? CurrentClient => Volatile.Read(ref _run)?.CurrentClient;

    /// <summary>Запускает прослушивание. Ошибка привязки порта придёт событием PhaseChanged(Error, ...).</summary>
    public void Start(int port)
    {
        if (!AppSettings.IsValidPort(port))
            throw new ArgumentOutOfRangeException(nameof(port), "Порт должен быть в диапазоне 1024–65535");

        ServerRun run;
        lock (_gate)
        {
            if (_run != null)
                throw new InvalidOperationException("Сервер уже запущен");
            run = new ServerRun(this, port);
            _run = run;
        }
        run.Start();
    }

    /// <summary>Останавливает сервер: отменяет сессии, закрывает сокеты, ждёт завершения обработчиков.</summary>
    public async Task StopAsync()
    {
        ServerRun? run;
        lock (_gate)
        {
            run = _run;
            _run = null;
        }
        if (run != null)
            await run.StopAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    private void OnRunFailed(ServerRun run)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_run, run))
                _run = null;
        }
    }

    private void RaisePhase(ServerPhase phase, string? error)
    {
        try { PhaseChanged?.Invoke(phase, error); } catch { }
    }

    private void RaiseClient(ClientInfo? info)
    {
        try { ClientChanged?.Invoke(info); } catch { }
    }

    private void RaiseMicActive(bool active)
    {
        try { MicActiveChanged?.Invoke(active); } catch { }
    }

    private void RaiseLevel(float level)
    {
        try { LevelChanged?.Invoke(level); } catch { }
    }

    private sealed class ServerRun
    {
        private readonly MicServer _owner;
        private readonly int _port;
        private readonly CancellationTokenSource _cts = new();
        private readonly object _handlersGate = new();
        private readonly HashSet<Task> _handlers = new();
        private Task? _acceptTask;
        private volatile bool _listening;
        private volatile bool _failed;
        private TcpListener? _listener;
        private ClientSession? _session;

        public ServerRun(MicServer owner, int port)
        {
            _owner = owner;
            _port = port;
        }

        public bool Listening => _listening;

        public ClientInfo? CurrentClient => Volatile.Read(ref _session)?.ClientInfo;

        private CancellationToken RunToken => _cts.Token;

        private IVirtualMicBackend? Backend => _owner._backendProvider();

        public void Start()
        {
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
                _failed = true;
                string message = ex is SocketException se && se.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? Loc.T(L.ServerBindInUse, _port)
                    : Loc.T(L.ServerBindFailed, _port, ex.Message);
                AppLog.Error(message);
                _owner.OnRunFailed(this);
                _owner.RaisePhase(ServerPhase.Error, message);
                return;
            }

            _listener = listener;
            _listening = true;
            AppLog.Info($"Сервер слушает 0.0.0.0:{_port} (IPv4)");
            _owner.RaisePhase(ServerPhase.Listening, null);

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
                        AppLog.Warn($"Ошибка приёма подключения: {ex.Message}");
                        continue;
                    }

                    var task = Task.Run(() => HandleClientAsync(tcp), CancellationToken.None);
                    lock (_handlersGate)
                        _handlers.Add(task);
                    _ = task.ContinueWith(t =>
                    {
                        lock (_handlersGate)
                            _handlers.Remove(t);
                    }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                }
            }
            finally
            {
                _listening = false;
                try { listener.Stop(); } catch { }
                var session = Interlocked.Exchange(ref _session, null);
                session?.ForceClose();
            }
        }

        public async Task StopAsync()
        {
            _cts.Cancel();
            try { _listener?.Stop(); } catch { }
            var session = Interlocked.Exchange(ref _session, null);
            session?.ForceClose();

            if (_acceptTask != null)
            {
                try { await _acceptTask.ConfigureAwait(false); } catch { }
            }

            Task[] pending;
            lock (_handlersGate)
                pending = _handlers.ToArray();
            if (pending.Length > 0)
            {
                var all = Task.WhenAll(pending);
                await Task.WhenAny(all, Task.Delay(3000)).ConfigureAwait(false);
            }

            if (!_failed)
            {
                AppLog.Info($"Сервер остановлен (порт {_port})");
                _owner.RaisePhase(ServerPhase.Stopped, null);
            }
        }

        private async Task HandleClientAsync(TcpClient tcp)
        {
            string remoteAddr = "?";
            int remotePort = 0;
            try
            {
                using (tcp)
                {
                    tcp.NoDelay = true;
                    var stream = tcp.GetStream();
                    if (tcp.Client.RemoteEndPoint is IPEndPoint ep)
                    {
                        var addr = ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address;
                        remoteAddr = addr.ToString();
                        remotePort = ep.Port;
                    }

                    // --- Фаза HELLO: 3 секунды ---
                    byte[] helloPayload;
                    using (var helloTs = CancellationTokenSource.CreateLinkedTokenSource(RunToken))
                    {
                        helloTs.CancelAfter(HelloTimeoutMs);
                        try
                        {
                            var (header, payload) = await FrameCodec.ReadFrameAsync(stream, helloTs.Token).ConfigureAwait(false);
                            if (header.Type != FrameType.Hello)
                            {
                                AppLog.Warn($"Клиент {remoteAddr}:{remotePort}: первый кадр не HELLO (тип {(byte)header.Type})");
                                await TrySendErrorAsync(stream, "protocol_error", Loc.T(L.ServerExpectedHello), 0, RunToken).ConfigureAwait(false);
                                return;
                            }
                            helloPayload = payload;
                        }
                        catch (OperationCanceledException) when (!RunToken.IsCancellationRequested)
                        {
                            AppLog.Info($"Клиент {remoteAddr}:{remotePort} не прислал HELLO за 3 с — соединение закрыто");
                            return;
                        }
                        catch (OperationCanceledException) { return; }
                        catch (EndOfStreamException) { return; }
                        catch (IOException) { return; }
                        catch (ObjectDisposedException) { return; }
                        catch (ProtocolException ex)
                        {
                            AppLog.Warn($"Клиент {remoteAddr}:{remotePort}: {ex.ErrorCode} — {ex.Message}");
                            await TrySendErrorAsync(stream, ex.ErrorCode, ex.Message, 0, RunToken).ConfigureAwait(false);
                            return;
                        }
                    }

                    if (RunToken.IsCancellationRequested)
                        return;

                    var parse = HelloParser.Parse(helloPayload, out var hello, out var parseMessage);
                    if (parse == HelloParseResult.BadHello || (parse == HelloParseResult.Ok && hello == null))
                    {
                        AppLog.Warn($"Клиент {remoteAddr}:{remotePort}: bad_hello — {parseMessage}");
                        await TrySendErrorAsync(stream, "bad_hello", parseMessage, 0, RunToken).ConfigureAwait(false);
                        return;
                    }
                    if (parse == HelloParseResult.UnsupportedAudio || hello == null)
                    {
                        AppLog.Warn($"Клиент {remoteAddr}:{remotePort}: unsupported_audio — {parseMessage}");
                        await SendFrameAsync(stream, FrameType.HelloAck, 0,
                            ProtocolMessages.HelloAckError("unsupported_audio", parseMessage), RunToken).ConfigureAwait(false);
                        return;
                    }

                    var session = new ClientSession(this, stream, hello, remoteAddr, remotePort);
                    if (Interlocked.CompareExchange(ref _session, session, null) != null)
                    {
                        AppLog.Info($"Клиент {remoteAddr}:{remotePort} ({session.ClientInfo.DisplayName}) отклонён: busy");
                        await SendFrameAsync(stream, FrameType.HelloAck, 0,
                            ProtocolMessages.HelloAckError("busy", Loc.T(L.ServerBusy)), RunToken).ConfigureAwait(false);
                        return;
                    }

                    try
                    {
                        var backend = Backend;
                        if (backend == null)
                        {
                            AppLog.Warn($"Клиент {remoteAddr}:{remotePort}: virtual_mic_unavailable");
                            await SendFrameAsync(stream, FrameType.HelloAck, 0,
                                ProtocolMessages.HelloAckError("virtual_mic_unavailable", Loc.T(L.ServerVirtualMicUnavailable)), RunToken).ConfigureAwait(false);
                            return;
                        }

                        await session.SendHelloAckAsync(backend.DisplayName, RunToken).ConfigureAwait(false);
                        await session.RunAsync(backend, RunToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        Interlocked.CompareExchange(ref _session, null, session);
                        session.ForceClose();
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (IOException) { }
            catch (Exception ex)
            {
                AppLog.Warn($"Соединение {remoteAddr}:{remotePort} завершилось с ошибкой: {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static async Task SendFrameAsync(NetworkStream stream, FrameType type, uint seq, ReadOnlyMemory<byte> payload, CancellationToken ct)
        {
            var buffer = new byte[ProtocolConstants.HeaderSize + payload.Length];
            FrameCodec.Encode(buffer, type, seq, payload.Span);
            await stream.WriteAsync(buffer, ct).ConfigureAwait(false);
        }

        private static async Task TrySendErrorAsync(NetworkStream stream, string error, string message, uint seq, CancellationToken ct)
        {
            try
            {
                using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                sendCts.CancelAfter(SendTimeoutMs);
                var payload = ProtocolMessages.Error(error, message);
                var buffer = new byte[ProtocolConstants.HeaderSize + payload.Length];
                FrameCodec.Encode(buffer, FrameType.Error, seq, payload);
                await stream.WriteAsync(buffer, sendCts.Token).ConfigureAwait(false);
            }
            catch
            {
                // соединение уже недоступно — просто закрываем
            }
        }

        private sealed class ClientSession
        {
            private readonly ServerRun _run;
            private readonly NetworkStream _stream;
            private readonly HelloInfo _hello;
            private readonly string _remoteAddress;
            private readonly int _remotePort;
            private readonly SemaphoreSlim _writeLock = new(1, 1);
            private readonly byte[] _txBuffer = new byte[ProtocolConstants.HeaderSize + ProtocolConstants.MaxPayloadLength];
            private readonly object _seqGate = new();
            private uint _nextServerSeq;
            private volatile bool _micActive;
            private float _smoothedLevel;
            private long _lastLevelTick;

            public ClientInfo ClientInfo { get; }

            public ClientSession(ServerRun run, NetworkStream stream, HelloInfo hello, string remoteAddress, int remotePort)
            {
                _run = run;
                _stream = stream;
                _hello = hello;
                _remoteAddress = remoteAddress;
                _remotePort = remotePort;
                string display = string.IsNullOrEmpty(hello.Device) ? remoteAddress : hello.Device;
                ClientInfo = new ClientInfo(display, remoteAddress, remotePort, hello.App, hello.Version);
            }

            public void ForceClose()
            {
                try { _stream.Socket.Shutdown(SocketShutdown.Both); } catch { }
                try { _stream.Socket.Close(); } catch { }
            }

            private uint NextServerSeq()
            {
                lock (_seqGate)
                    return _nextServerSeq++;
            }

            private async Task SendAsync(FrameType type, uint seq, ReadOnlyMemory<byte> payload, CancellationToken ct)
            {
                await _writeLock.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    int length = FrameCodec.Encode(_txBuffer, type, seq, payload.Span);
                    await _stream.WriteAsync(_txBuffer.AsMemory(0, length), ct).ConfigureAwait(false);
                }
                finally
                {
                    _writeLock.Release();
                }
            }

            public Task SendHelloAckAsync(string virtualMic, CancellationToken ct)
            {
                byte[] payload = ProtocolMessages.HelloAckOk(virtualMic);
                return SendAsync(FrameType.HelloAck, 0, payload, ct);
            }

            private async Task TrySendErrorAsync(string error, string message, CancellationToken ct)
            {
                uint seq = NextServerSeq();
                try
                {
                    using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    sendCts.CancelAfter(SendTimeoutMs);
                    await SendAsync(FrameType.Error, seq, ProtocolMessages.Error(error, message), sendCts.Token).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Не удалось отправить ERROR «{error}» клиенту {_remoteAddress}:{_remotePort}: {ex.Message}");
                }
            }

            public async Task RunAsync(IVirtualMicBackend backend, CancellationToken runToken)
            {
                string reason = "клиент отключился";
                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(runToken);
                Task? pingTask = null;

                try
                {
                    backend.ClearBuffer();
                    _micActive = false;
                    AppLog.Info($"Клиент подключён: «{ClientInfo.DisplayName}» ({_remoteAddress}:{_remotePort}), приложение {_hello.App} {_hello.Version}");
                    _run._owner.RaiseClient(ClientInfo);

                    pingTask = Task.Run(() => PingLoopAsync(sessionCts), CancellationToken.None);
                    reason = await ReadLoopAsync(backend, sessionCts).ConfigureAwait(false) ?? reason;
                }
                catch (OperationCanceledException)
                {
                    reason = "остановка сервера";
                }
                catch (Exception ex)
                {
                    reason = "ошибка: " + ex.Message;
                    AppLog.Warn($"Сессия {_remoteAddress}:{_remotePort}: {ex.GetType().Name}: {ex.Message}");
                }
                finally
                {
                    try { sessionCts.Cancel(); } catch { }
                    if (pingTask != null)
                    {
                        try { await Task.WhenAny(pingTask, Task.Delay(1000)).ConfigureAwait(false); } catch { }
                    }
                    ForceClose();
                    try { backend.ClearBuffer(); } catch { }
                    _micActive = false;
                    _run._owner.RaiseClient(null);
                    _run._owner.RaiseMicActive(false);
                    _run._owner.RaiseLevel(0f);
                    AppLog.Info($"Клиент отключён: «{ClientInfo.DisplayName}» ({_remoteAddress}:{_remotePort}) — {reason}");
                }
            }

            private async Task PingLoopAsync(CancellationTokenSource sessionCts)
            {
                var ct = sessionCts.Token;
                try
                {
                    while (!ct.IsCancellationRequested)
                    {
                        await Task.Delay(PingIntervalMs, ct).ConfigureAwait(false);
                        uint seq = NextServerSeq();
                        await SendAsync(FrameType.Ping, seq, ReadOnlyMemory<byte>.Empty, ct).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                    {
                        AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: не удалось отправить PING: {ex.Message}");
                        try { sessionCts.Cancel(); } catch { }
                        ForceClose();
                    }
                }
            }

            private async Task<string?> ReadLoopAsync(IVirtualMicBackend backend, CancellationTokenSource sessionCts)
            {
                var ct = sessionCts.Token;
                while (true)
                {
                    if (ct.IsCancellationRequested)
                        return "остановка сервера";

                    FrameHeader header;
                    byte[] payload;
                    using (var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        readCts.CancelAfter(InactivityTimeoutMs);
                        try
                        {
                            (header, payload) = await FrameCodec.ReadFrameAsync(_stream, readCts.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                        {
                            AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: нет кадров 6 с — закрываю сессию");
                            await TrySendErrorAsync("timeout", Loc.T(L.ServerClientTimeout), ct).ConfigureAwait(false);
                            return "таймаут неактивности 6 с";
                        }
                        catch (OperationCanceledException) { return "остановка сервера"; }
                        catch (EndOfStreamException) { return "соединение закрыто клиентом"; }
                        catch (IOException ex) { return "обрыв связи: " + ex.Message; }
                        catch (ObjectDisposedException) { return "сокет закрыт"; }
                        catch (ProtocolException ex)
                        {
                            AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: {ex.ErrorCode} — {ex.Message}");
                            await TrySendErrorAsync(ex.ErrorCode, ex.Message, ct).ConfigureAwait(false);
                            return "ошибка протокола: " + ex.Message;
                        }
                    }

                    switch (header.Type)
                    {
                        case FrameType.Audio:
                            if (payload.Length != ProtocolConstants.AudioPayloadLength)
                            {
                                string msg = Loc.T(L.ServerBadAudioLength);
                                AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: {msg} (получено {payload.Length})");
                                await TrySendErrorAsync("protocol_error", msg, ct).ConfigureAwait(false);
                                return "ошибка протокола: " + msg;
                            }
                            if (_micActive)
                            {
                                backend.FeedAudio(payload);
                                UpdateLevel(PcmConverter.ComputePeak(payload));
                            }
                            break;

                        case FrameType.State:
                            if (payload.Length != ProtocolConstants.StatePayloadLength || (payload[0] != 0 && payload[0] != 1))
                            {
                                string msg = Loc.T(L.ServerBadState);
                                AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: {msg}");
                                await TrySendErrorAsync("protocol_error", msg, ct).ConfigureAwait(false);
                                return "ошибка протокола: " + msg;
                            }
                            bool active = payload[0] == 1;
                            bool changed = active != _micActive;
                            if (!active)
                            {
                                backend.ClearBuffer();
                                _smoothedLevel = 0f;
                                _run._owner.RaiseLevel(0f);
                            }
                            else if (!_micActive)
                            {
                                // STATE 1 перед первым кадром — начинаем с чистого буфера
                                backend.ClearBuffer();
                            }
                            _micActive = active;
                            if (changed || !active)
                                _run._owner.RaiseMicActive(active);
                            break;

                        case FrameType.Pong:
                            if (payload.Length != 0)
                            {
                                string msg = Loc.T(L.ServerBadPong);
                                await TrySendErrorAsync("protocol_error", msg, ct).ConfigureAwait(false);
                                return "ошибка протокола: " + msg;
                            }
                            break;

                        case FrameType.Bye:
                            return "клиент отправил BYE";

                        default:
                            {
                                string msg = Loc.T(L.ServerUnexpectedFrame, (byte)header.Type);
                                AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: {msg}");
                                await TrySendErrorAsync("protocol_error", msg, ct).ConfigureAwait(false);
                                return "ошибка протокола: " + msg;
                            }
                    }
                }
            }

            private void UpdateLevel(float peak)
            {
                _smoothedLevel = Math.Max(peak, _smoothedLevel * 0.72f);
                long now = Environment.TickCount64;
                if (now - _lastLevelTick >= 50)
                {
                    _lastLevelTick = now;
                    _run._owner.RaiseLevel(Math.Clamp(_smoothedLevel, 0f, 1f));
                }
            }
        }
    }
}
