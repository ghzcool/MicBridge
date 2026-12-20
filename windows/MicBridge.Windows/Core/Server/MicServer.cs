using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using MicBridge.Core.Audio;
using MicBridge.Core.Localization;
using MicBridge.Core.Protocol;
using MicBridge.Core.Video;

namespace MicBridge.Core.Server;

public enum ServerPhase
{
    Stopped,
    Listening,
    Error,
}

public sealed record ClientInfo(string DisplayName, string RemoteAddress, int RemotePort, string App, string AppVersion);

/// <summary>Состояние режима «Звук на телефон» (pcAudio) для UI: согласован ли, идёт ли передача, текст ошибки.</summary>
public sealed record PcAudioState(bool Negotiated, bool Running, string? Error);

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

    /// <summary>Состояние режима «Звук на телефон» (pcAudio): согласование, передача, ошибка.</summary>
    public event Action<PcAudioState>? PcAudioChanged;

    /// <summary>Активна ли видео-сессия (видео-клиент подключён и принят сервером).</summary>
    public event Action<bool>? VideoActiveChanged;

    /// <summary>Доступна ли разделяемая память кадров для публикации (false — media source/секция не открыты).</summary>
    public event Action<bool>? VideoPublisherAvailableChanged;

    public MicServer(Func<IVirtualMicBackend?> backendProvider)
    {
        _backendProvider = backendProvider ?? throw new ArgumentNullException(nameof(backendProvider));
    }

    public bool IsListening => Volatile.Read(ref _run)?.Listening ?? false;

    public ClientInfo? CurrentClient => Volatile.Read(ref _run)?.CurrentClient;

    /// <summary>Переключение «Звук на телефон» из панели Windows: применяет состояние в активной сессии и шлёт SPEAKER_STATUS.</summary>
    public Task RequestPcAudioAsync(bool enabled)
    {
        var run = Volatile.Read(ref _run);
        return run == null ? Task.CompletedTask : run.RequestPcAudioAsync(enabled);
    }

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

    private void RaisePcAudio(PcAudioState state)
    {
        try { PcAudioChanged?.Invoke(state); } catch { }
    }

    private void RaiseVideoActive(bool active)
    {
        try { VideoActiveChanged?.Invoke(active); } catch { }
    }

    private void RaiseVideoPublisherAvailable(bool available)
    {
        try { VideoPublisherAvailableChanged?.Invoke(available); } catch { }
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
        private VideoServer? _videoServer;

        public ServerRun(MicServer owner, int port)
        {
            _owner = owner;
            _port = port;
        }

        public bool Listening => _listening;

        public ClientInfo? CurrentClient => Volatile.Read(ref _session)?.ClientInfo;

        private ClientSession? ActiveSession => Volatile.Read(ref _session);

        private bool AudioSessionActive => Volatile.Read(ref _session)?.Established ?? false;

        private int? VideoPort => ProtocolFeatures.ComputeVideoPort(_port);

        private void StartVideoServer()
        {
            int? videoPort = VideoPort;
            if (!videoPort.HasValue)
            {
                AppLog.Warn($"Видеосервер недоступен: порт {_port}+1 выходит за диапазон 65535");
                return;
            }
            var server = new VideoServer(videoPort.Value, () => AudioSessionActive);
            server.ActiveChanged += active => _owner.RaiseVideoActive(active);
            server.PublisherAvailableChanged += available => _owner.RaiseVideoPublisherAvailable(available);
            _videoServer = server;
            server.Start();
        }

        private async Task StopVideoServerAsync()
        {
            var server = Interlocked.Exchange(ref _videoServer, null);
            if (server == null)
                return;
            try { await server.DisposeAsync().ConfigureAwait(false); }
            catch (Exception ex) { AppLog.Warn($"Ошибка остановки видеосервера: {ex.Message}"); }
        }

        private void NotifyAudioSessionEnded()
        {
            _videoServer?.CloseActiveSession("аудиосессия завершена");
        }

        internal Task RequestPcAudioAsync(bool enabled)
        {
            var session = Volatile.Read(ref _session);
            return session == null ? Task.CompletedTask : session.RequestPcAudioFromPanelAsync(enabled);
        }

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
            StartVideoServer();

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
            await StopVideoServerAsync().ConfigureAwait(false);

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

                    var negotiated = ProtocolFeatures.Negotiate(hello.Features).ToList();
                    int? videoPort = null;
                    if (ProtocolFeatures.ContainsVideo(negotiated))
                    {
                        videoPort = ProtocolFeatures.ComputeVideoPort(_port);
                        if (!videoPort.HasValue)
                            negotiated.Remove(ProtocolFeatures.Video);
                    }
                    var session = new ClientSession(this, stream, hello, remoteAddr, remotePort, negotiated);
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

                        // features в ACK: пересечение запрошенных и поддерживаемых; старый клиент без features получает ACK без features
                        IReadOnlyList<string>? ackFeatures = hello.FeaturesSpecified ? negotiated : null;
                        await session.SendHelloAckAsync(backend.DisplayName, ackFeatures, videoPort, RunToken).ConfigureAwait(false);
                        session.MarkEstablished();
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
            private readonly bool _pcAudioNegotiated;
            private readonly SemaphoreSlim _writeLock = new(1, 1);
            private readonly byte[] _txBuffer = new byte[ProtocolConstants.HeaderSize + ProtocolConstants.MaxPayloadLength];
            private readonly object _seqGate = new();
            private uint _nextServerSeq;
            private volatile bool _micActive;
            private float _smoothedLevel;
            private long _lastLevelTick;

            // pcAudio: захват системного звука и насос PC_AUDIO (20 мс)
            private readonly SemaphoreSlim _pcAudioLock = new(1, 1);
            private readonly object _pumpGate = new();
            private readonly byte[] _pcFrameBytes = new byte[ProtocolConstants.PcAudioPayloadLength];
            private PcAudioCapture? _pcCapture;
            private CancellationTokenSource? _pumpCts;
            private Task? _pumpTask;
            private bool _timerPeriodRaised;
            private volatile bool _pcAudioRunning;
            private string? _pcAudioError;
            private CancellationToken _sessionToken;

            [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
            private static extern uint TimeBeginPeriod(uint uPeriod);

            [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
            private static extern uint TimeEndPeriod(uint uPeriod);

            public ClientInfo ClientInfo { get; }
            private volatile bool _established;
            public bool Established => _established;
            public void MarkEstablished() => _established = true;

            public ClientSession(ServerRun run, NetworkStream stream, HelloInfo hello, string remoteAddress, int remotePort, IReadOnlyList<string> negotiatedFeatures)
            {
                _run = run;
                _stream = stream;
                _hello = hello;
                _remoteAddress = remoteAddress;
                _remotePort = remotePort;
                _pcAudioNegotiated = ProtocolFeatures.ContainsPcAudio(negotiatedFeatures);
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

            /// <summary>Отправка кадра со следующим номером из единого серверного счётчика (номер берётся под write-lock → порядок Seq совпадает с порядком в сокете).</summary>
            private async Task SendNextAsync(FrameType type, ReadOnlyMemory<byte> payload, CancellationToken ct)
            {
                await _writeLock.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    uint seq = NextServerSeq();
                    int length = FrameCodec.Encode(_txBuffer, type, seq, payload.Span);
                    await _stream.WriteAsync(_txBuffer.AsMemory(0, length), ct).ConfigureAwait(false);
                }
                finally
                {
                    _writeLock.Release();
                }
            }

            public Task SendHelloAckAsync(string virtualMic, IReadOnlyList<string>? features, int? videoPort, CancellationToken ct)
            {
                byte[] payload = ProtocolMessages.HelloAckOk(virtualMic, features: features, videoPort: videoPort);
                return SendAsync(FrameType.HelloAck, 0, payload, ct);
            }

            private async Task TrySendErrorAsync(string error, string message, CancellationToken ct)
            {
                try
                {
                    using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    sendCts.CancelAfter(SendTimeoutMs);
                    await SendNextAsync(FrameType.Error, ProtocolMessages.Error(error, message), sendCts.Token).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Не удалось отправить ERROR «{error}» клиенту {_remoteAddress}:{_remotePort}: {ex.Message}");
                }
            }

            private async Task SendSpeakerStatusAsync(bool enabled, string? error, string? message, CancellationToken ct)
            {
                byte[] payload = ProtocolMessages.SpeakerStatus(enabled, error, message);
                using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                sendCts.CancelAfter(SendTimeoutMs);
                await SendNextAsync(FrameType.SpeakerStatus, payload, sendCts.Token).ConfigureAwait(false);
            }

            public async Task RunAsync(IVirtualMicBackend backend, CancellationToken runToken)
            {
                string reason = "клиент отключился";
                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(runToken);
                _sessionToken = sessionCts.Token;
                Task? pingTask = null;

                try
                {
                    backend.ClearBuffer();
                    _micActive = false;
                    AppLog.Info($"Клиент подключён: «{ClientInfo.DisplayName}» ({_remoteAddress}:{_remotePort}), приложение {_hello.App} {_hello.Version}" +
                                (_pcAudioNegotiated ? ", pcAudio согласован" : string.Empty));
                    _run._owner.RaiseClient(ClientInfo);
                    _run._owner.RaisePcAudio(new PcAudioState(_pcAudioNegotiated, false, null));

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
                    _established = false;
                    _run.NotifyAudioSessionEnded();
                    try { sessionCts.Cancel(); } catch { }
                    // останавливаем захват звука ПК и насос PC_AUDIO (после отмены сессии)
                    try { await StopPumpAndCaptureAsync().ConfigureAwait(false); } catch { }
                    _pcAudioRunning = false;
                    _pcAudioError = null;
                    if (pingTask != null)
                    {
                        try { await Task.WhenAny(pingTask, Task.Delay(1000)).ConfigureAwait(false); } catch { }
                    }
                    ForceClose();
                    try { backend.ClearBuffer(); } catch { }
                    if (_micActive)
                        AppLog.Info($"Микрофон телефона выключен (клиент «{ClientInfo.DisplayName}», сессия завершена)");
                    _micActive = false;
                    _run._owner.RaiseClient(null);
                    _run._owner.RaiseMicActive(false);
                    _run._owner.RaiseLevel(0f);
                    _run._owner.RaisePcAudio(new PcAudioState(false, false, null));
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
                        await SendNextAsync(FrameType.Ping, ReadOnlyMemory<byte>.Empty, ct).ConfigureAwait(false);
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
                            if (changed)
                            {
                                AppLog.Info(active
                                    ? $"Микрофон телефона включён (клиент «{ClientInfo.DisplayName}»)"
                                    : $"Микрофон телефона выключен (клиент «{ClientInfo.DisplayName}»)");
                            }
                            if (changed || !active)
                                _run._owner.RaiseMicActive(active);
                            break;

                        case FrameType.Speaker:
                            if (!_pcAudioNegotiated)
                            {
                                string unsupported = Loc.T(L.ServerUnsupportedFeature);
                                AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: SPEAKER без согласованного pcAudio — {unsupported}");
                                await TrySendErrorAsync("unsupported_feature", unsupported, ct).ConfigureAwait(false);
                                return "ошибка протокола: " + unsupported;
                            }
                            if (!SpeakerCommand.TryParse(payload, out bool speakerEnabled))
                            {
                                string badSpeaker = Loc.T(L.ServerBadSpeaker);
                                AppLog.Warn($"Клиент {_remoteAddress}:{_remotePort}: {badSpeaker} (payload {payload.Length} байт)");
                                await TrySendErrorAsync("protocol_error", badSpeaker, ct).ConfigureAwait(false);
                                return "ошибка протокола: " + badSpeaker;
                            }
                            AppLog.Info($"SPEAKER {(speakerEnabled ? 1 : 0)} от клиента «{ClientInfo.DisplayName}»");
                            await ApplyPcAudioAsync(speakerEnabled, ct, fromPanel: false).ConfigureAwait(false);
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

            // ------------------------------------------------------------------ pcAudio (Звук на телефон)

            public async Task RequestPcAudioFromPanelAsync(bool enabled)
            {
                if (!_pcAudioNegotiated)
                    return;
                var token = _sessionToken;
                if (token.IsCancellationRequested)
                    return;
                try
                {
                    await ApplyPcAudioAsync(enabled, token, fromPanel: true).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    AppLog.Warn($"Звук на телефон: ошибка переключения из панели ({_remoteAddress}:{_remotePort}): {ex.Message}");
                }
            }

            private async Task ApplyPcAudioAsync(bool enabled, CancellationToken ct, bool fromPanel)
            {
                await _pcAudioLock.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    if (!_pcAudioNegotiated)
                        return;
                    string source = fromPanel ? "панель" : "телефон";

                    if (enabled)
                    {
                        if (_pcAudioRunning)
                        {
                            // идемпотентно: повторный запрос того же состояния — снова STATUS
                            _pcAudioError = null;
                            await SendSpeakerStatusAsync(true, null, null, ct).ConfigureAwait(false);
                            _run._owner.RaisePcAudio(new PcAudioState(true, true, null));
                            return;
                        }

                        PcAudioCapture capture;
                        try
                        {
                            capture = PcAudioCapture.Open();
                        }
                        catch (Exception ex)
                        {
                            AppLog.Warn($"Звук на телефон: захват недоступен ({source}, «{ClientInfo.DisplayName}»): {ex.Message}");
                            await FailPcAudioStartAsync(ct).ConfigureAwait(false);
                            return;
                        }

                        if (!capture.IsRunning)
                        {
                            try { capture.Dispose(); } catch { }
                            AppLog.Warn($"Звук на телефон: захват сразу остановился ({source}, «{ClientInfo.DisplayName}»)");
                            await FailPcAudioStartAsync(ct).ConfigureAwait(false);
                            return;
                        }

                        _pcCapture = capture;
                        _pcAudioRunning = true;
                        _pcAudioError = null;
                        AppLog.Info($"Звук на телефон включён (клиент «{ClientInfo.DisplayName}», {source})");
                        try
                        {
                            // Порядок при включении: сначала SPEAKER_STATUS {"enabled":true}, затем PC_AUDIO
                            await SendSpeakerStatusAsync(true, null, null, ct).ConfigureAwait(false);
                        }
                        catch
                        {
                            await StopPumpAndCaptureAsync().ConfigureAwait(false);
                            _pcAudioRunning = false;
                            throw;
                        }

                        StartPump(capture);
                        _run._owner.RaisePcAudio(new PcAudioState(true, true, null));
                    }
                    else
                    {
                        bool wasRunning = _pcAudioRunning;
                        // Порядок при выключении: прекратить PC_AUDIO → остановить захват → SPEAKER_STATUS {"enabled":false}
                        await StopPumpAndCaptureAsync().ConfigureAwait(false);
                        _pcAudioRunning = false;
                        _pcAudioError = null;
                        if (wasRunning)
                            AppLog.Info($"Звук на телефон выключен (клиент «{ClientInfo.DisplayName}», {source})");
                        await SendSpeakerStatusAsync(false, null, null, ct).ConfigureAwait(false);
                        _run._owner.RaisePcAudio(new PcAudioState(true, false, null));
                    }
                }
                finally
                {
                    _pcAudioLock.Release();
                }
            }

            private async Task FailPcAudioStartAsync(CancellationToken ct)
            {
                string error = Loc.T(L.PcAudioUnavailableMessage);
                _pcAudioRunning = false;
                _pcAudioError = error;
                _run._owner.RaisePcAudio(new PcAudioState(true, false, error));
                await SendSpeakerStatusAsync(false, "pc_audio_unavailable", error, ct).ConfigureAwait(false);
            }

            private void StartPump(PcAudioCapture capture)
            {
                lock (_pumpGate)
                {
                    _pumpCts?.Dispose();
                    _pumpCts = CancellationTokenSource.CreateLinkedTokenSource(_sessionToken);
                    if (!_timerPeriodRaised)
                    {
                        try { TimeBeginPeriod(1); _timerPeriodRaised = true; } catch { }
                    }
                    _pumpTask = Task.Run(() => PcAudioPumpAsync(capture, _pumpCts.Token), CancellationToken.None);
                }
            }

            /// <summary>Останавливает насос PC_AUDIO (ждёт завершения) и освобождает захват. Идемпотентно.</summary>
            private async Task StopPumpAndCaptureAsync()
            {
                CancellationTokenSource? cts;
                Task? pump;
                PcAudioCapture? capture;
                bool releaseTimer = false;
                lock (_pumpGate)
                {
                    cts = _pumpCts;
                    _pumpCts = null;
                    pump = _pumpTask;
                    _pumpTask = null;
                    capture = _pcCapture;
                    _pcCapture = null;
                    if (_timerPeriodRaised)
                    {
                        _timerPeriodRaised = false;
                        releaseTimer = true;
                    }
                }

                if (cts != null)
                {
                    try { cts.Cancel(); } catch { }
                }
                if (pump != null)
                {
                    try { await Task.WhenAny(pump, Task.Delay(1000)).ConfigureAwait(false); } catch { }
                }
                cts?.Dispose();
                if (capture != null)
                {
                    try { capture.Dispose(); } catch { }
                }
                if (releaseTimer)
                {
                    try { TimeEndPeriod(1); } catch { }
                }
            }

            private async Task PcAudioPumpAsync(PcAudioCapture capture, CancellationToken ct)
            {
                var clock = Stopwatch.StartNew();
                double nextDueMs = 0;
                bool faultedOrStopped = false;

                try
                {
                    while (!ct.IsCancellationRequested)
                    {
                        double now = clock.Elapsed.TotalMilliseconds;
                        if (nextDueMs > now)
                        {
                            double remaining = nextDueMs - now;
                            if (remaining > 1.5)
                                await Task.Delay((int)(remaining - 1.0), ct).ConfigureAwait(false);
                            while (!ct.IsCancellationRequested && clock.Elapsed.TotalMilliseconds < nextDueMs)
                                Thread.SpinWait(120);
                        }
                        if (ct.IsCancellationRequested)
                            break;

                        if (!capture.TryReadFrame(_pcFrameBytes))
                        {
                            faultedOrStopped = true;
                            break;
                        }

                        await SendNextAsync(FrameType.PcAudio, _pcFrameBytes, ct).ConfigureAwait(false);

                        nextDueMs += 20.0;
                        double after = clock.Elapsed.TotalMilliseconds;
                        if (after - nextDueMs > 100.0)
                            nextDueMs = after; // после сильной задержки не копим долг
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                    {
                        faultedOrStopped = true;
                        AppLog.Warn($"Звук на телефон: отправка PC_AUDIO остановлена ({_remoteAddress}:{_remotePort}): {ex.Message}");
                    }
                }

                if (faultedOrStopped && !ct.IsCancellationRequested)
                    _ = Task.Run(HandlePcAudioFaultAsync);
            }

            /// <summary>Самопроизвольная остановка/ошибка захвата во время активности: выключить режим и уведомить телефон и панель.</summary>
            private async Task HandlePcAudioFaultAsync()
            {
                await _pcAudioLock.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (!_pcAudioRunning || !_pcAudioNegotiated)
                        return;

                    await StopPumpAndCaptureAsync().ConfigureAwait(false);
                    _pcAudioRunning = false;
                    string error = Loc.T(L.PcAudioUnavailableMessage);
                    _pcAudioError = error;
                    AppLog.Warn($"Звук на телефон остановлен из-за ошибки захвата (клиент «{ClientInfo.DisplayName}»)");
                    _run._owner.RaisePcAudio(new PcAudioState(true, false, error));
                    try
                    {
                        using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(_sessionToken);
                        await SendSpeakerStatusAsync(false, "pc_audio_unavailable", error, sendCts.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        AppLog.Warn($"Не удалось отправить SPEAKER_STATUS с ошибкой ({_remoteAddress}:{_remotePort}): {ex.Message}");
                    }
                }
                finally
                {
                    _pcAudioLock.Release();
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
