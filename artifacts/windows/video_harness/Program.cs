using System.Buffers.Binary;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Drawing.Imaging;
using System.IO.MemoryMappedFiles;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MicBridge.VideoHarness;

internal static class Program
{
    private const uint VcamMagic = 0x3143564D;
    private const int VcamHeaderSize = 4096;
    private const uint VcamSlotCount = 3;
    private const uint VcamWidth = 1280;
    private const uint VcamHeight = 720;
    private const int VcamFrameBytes = 1280 * 720 * 4;
    private const int VcamSlotBytes = 3690496;

    private const byte T_HELLO = 1, T_ACK = 2, T_FRAME = 3, T_PING = 5, T_PONG = 6, T_ERROR = 7, T_BYE = 8;
    private static readonly byte[] VideoMagic = Encoding.ASCII.GetBytes("MBV1");
    private static readonly byte[] AudioMagic = Encoding.ASCII.GetBytes("MB");
    private static string _outDir = ".";
    private static string _logPath = "video_server_log.txt";
    private static readonly List<Check> Checks = new();

    private sealed record Check(string Name, bool Passed, string Details);

    private static async Task<int> Main(string[] args)
    {
        _outDir = Arg(args, "--out", Directory.GetCurrentDirectory());
        Directory.CreateDirectory(_outDir);
        _logPath = Path.Combine(_outDir, Arg(args, "--log", "video_server_log.txt"));
        File.WriteAllText(_logPath, string.Empty, new UTF8Encoding(false));
        string resultName = Arg(args, "--result", "video_server_result.json");
        string host = Arg(args, "--host", "127.0.0.1");
        int audioPort = int.Parse(Arg(args, "--audio-port", "47810"), CultureInfo.InvariantCulture);
        int videoPort = int.Parse(Arg(args, "--video-port", (audioPort + 1).ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
        string sectionName = Arg(args, "--section", "Local\\MicBridge.VCAM.Test." + Environment.ProcessId);
        int holdAfterFrameMs = int.Parse(Arg(args, "--hold-after-frame", "0"), CultureInfo.InvariantCulture);
        string jpegPath = Path.Combine(_outDir, Arg(args, "--jpeg", "video_test_frame.jpg"));
        string publishedPng = Path.Combine(_outDir, Arg(args, "--published-png", "video_server_published.png"));
        Checks.Clear();

        try
        {
            byte[] jpeg = CreateTestJpeg(jpegPath);
            Log($"JPEG сгенерирован: {jpeg.Length} байт ({jpegPath})");
            int totalBytes = VcamHeaderSize + VcamSlotBytes * (int)VcamSlotCount;
            using var section = MemoryMappedFile.CreateNew(sectionName, totalBytes);
            using var accessor = section.CreateViewAccessor(0, totalBytes, MemoryMappedFileAccess.ReadWrite);
            InitializeSectionHeader(accessor);
            Log($"Секция shared memory создана: {sectionName} ({totalBytes} байт)");

            // 0. HELLO с неподдерживаемым кодеком → ACK unsupported_video.
            using (var unsupported = new VideoChannel(host, videoPort))
            {
                unsupported.Send(T_HELLO, 0, 0, BuildHelloJson("VideoHarness", 1280, 720, 15, "h264"));
                var ack = await unsupported.ReadAsync(VideoPortTimeoutMs);
                string ackText = ack == null ? "<none>" : Encoding.UTF8.GetString(ack.Payload);
                bool unsupportedOk = ack != null && ack.Type == T_ACK && IsAckError(ack.Payload, "unsupported_video");
                CheckResult("video_unsupported_codec", unsupportedOk, $"ACK={ackText}");
            }

            // 1. Видео без активной аудиосессии → ACK not_connected.
            using (var probe = new VideoChannel(host, videoPort))
            {
                byte[] hello = BuildHelloJson("VideoHarness", 1280, 720, 15);
                probe.Send(T_HELLO, 0, 0, hello);
                var ack = await probe.ReadAsync(VideoPortTimeoutMs);
                string ackText = ack == null ? "<none>" : Encoding.UTF8.GetString(ack.Payload);
                bool notConnected = ack != null && ack.Type == T_ACK && IsAckError(ack.Payload, "not_connected");
                CheckResult("video_without_audio_not_connected", notConnected, $"ACK={ackText}");
            }

            // 2. Аудиосессия с features pcAudio+video.
            using var audio = new AudioChannel(host, audioPort);
            string audioHello = "{\"app\":\"MicBridge\",\"version\":\"2.0.0\",\"device\":\"VideoHarness\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960,\"features\":[\"pcAudio\",\"video\"]}";
            audio.Send(T_HELLO, 0, Encoding.UTF8.GetBytes(audioHello));
            var audioAck = await audio.ReadAsync(3000);
            string audioAckText = audioAck == null ? "<none>" : Encoding.UTF8.GetString(audioAck.Payload);
            bool audioAckOk = audioAck != null && audioAck.Type == T_ACK && BytesOf(audioAck.Payload).GetProperty("ok").GetBoolean();
            var features = audioAckOk ? BytesOf(audioAck.Payload).GetProperty("features").EnumerateArray().Select(e => e.GetString() ?? "").ToArray() : Array.Empty<string>();
            int? negotiatedVideoPort = null;
            if (audioAckOk && BytesOf(audioAck.Payload).TryGetProperty("videoPort", out var vp) && vp.ValueKind == JsonValueKind.Number)
                negotiatedVideoPort = vp.GetInt32();
            CheckResult("audio_ack_video_and_port", audioAckOk && features.Contains("video") && negotiatedVideoPort == videoPort,
                $"ACK={audioAckText}");
            audio.StartKeepAlive();

            // 3. Видео-подключение и ACK ok.
            using var video = new VideoChannel(host, videoPort);
            video.Send(T_HELLO, 0, 0, BuildHelloJson("VideoHarness", 1280, 720, 15));
            var videoAck = await video.ReadAsync(3000);
            string videoAckText = videoAck == null ? "<none>" : Encoding.UTF8.GetString(videoAck.Payload);
            bool videoAckOk = videoAck != null && videoAck.Type == T_ACK && BytesOf(videoAck.Payload).GetProperty("ok").GetBoolean()
                && BytesOf(videoAck.Payload).GetProperty("codec").GetString() == "mjpeg";
            CheckResult("video_hello_ack_ok", videoAckOk, $"ACK={videoAckText}");

            // 4. Второй видео-клиент → busy.
            using (var second = new VideoChannel(host, videoPort))
            {
                second.Send(T_HELLO, 0, 0, BuildHelloJson("SecondVideo", 1280, 720, 15));
                var busyAck = await second.ReadAsync(3000);
                string busyText = busyAck == null ? "<none>" : Encoding.UTF8.GetString(busyAck.Payload);
                bool busy = busyAck != null && busyAck.Type == T_ACK && IsAckError(busyAck.Payload, "busy");
                CheckResult("second_video_busy", busy, $"ACK={busyText}");
            }

            // 5. FRAME (JPEG 1280×720) → PING → PONG.
            byte[] framePayload = BuildFramePayload(1234, 1280, 720, jpeg);
            video.Send(T_FRAME, 1, 1, framePayload);
            var ping = await video.ReadAsync(3500);
            bool pingOk = ping != null && ping.Type == T_PING;
            if (pingOk)
                video.Send(T_PONG, ping!.Seq, 0, Array.Empty<byte>());
            CheckResult("ping_received_after_frame", pingOk, ping == null ? "нет PING за 3.5 с" : $"PING seq={ping.Seq}");

            // 6. Публикация в shared memory.
            long deadline = Environment.TickCount64 + 4000;
            int activeSlot = -1;
            long sequence = 0;
            while (Environment.TickCount64 < deadline)
            {
                int slot = accessor.ReadInt32(56);
                long seq = accessor.ReadInt64(40);
                long hb = accessor.ReadInt64(48);
                if (slot >= 0 && slot < (int)VcamSlotCount && hb > 0 && (seq & 1) == 0)
                {
                    activeSlot = slot;
                    sequence = seq;
                    break;
                }
                await Task.Delay(50);
            }
            bool published = activeSlot >= 0;
            byte[] publishedBytes = new byte[VcamFrameBytes];
            if (published)
            {
                long slotOffset = VcamHeaderSize + (long)activeSlot * VcamSlotBytes;
                accessor.ReadArray(slotOffset, publishedBytes, 0, VcamFrameBytes);
            }
            bool headerOk = accessor.ReadInt32(0) == unchecked((int)VcamMagic) &&
                            accessor.ReadInt32(4) == 1 &&
                            accessor.ReadInt32(8) == VcamHeaderSize &&
                            accessor.ReadInt32(12) == (int)VcamSlotCount &&
                            accessor.ReadInt32(16) == (int)VcamWidth &&
                            accessor.ReadInt32(20) == (int)VcamHeight &&
                            accessor.ReadInt32(24) == 1 &&
                            accessor.ReadInt32(28) == 5120 &&
                            accessor.ReadInt32(32) == VcamFrameBytes &&
                            accessor.ReadInt32(36) == 30 &&
                            accessor.ReadInt32(60) == VcamFrameBytes;
            int alphaBad = 0;
            long nonZero = 0;
            for (int i = 0; i < VcamFrameBytes; i += 4)
            {
                if (publishedBytes[i + 3] != 255) alphaBad++;
                if (publishedBytes[i] != 0 || publishedBytes[i + 1] != 0 || publishedBytes[i + 2] != 0) nonZero++;
            }
            string sha = Convert.ToHexString(SHA256.HashData(publishedBytes)).ToLowerInvariant();
            CheckResult("shared_frame_published", published && headerOk && alphaBad == 0 && nonZero > 1000,
                $"activeSlot={activeSlot}, sequence={sequence}, heartbeat={accessor.ReadInt64(48)}, generation={accessor.ReadInt32(72)}, alphaBad={alphaBad}, nonZero={nonZero}, sha256={sha}");
            if (published)
                SavePng(publishedBytes, publishedPng);

            if (holdAfterFrameMs > 0)
            {
                Log($"Удержание видео-сессии {holdAfterFrameMs} мс для скриншота панели");
                await Task.Delay(holdAfterFrameMs);
            }

            // 7. BYE видео, аудиосессия остаётся живой.
            video.Send(T_BYE, 2, 0, Array.Empty<byte>());
            await Task.Delay(500);
            bool audioAlive = audio.IsAlive;
            CheckResult("audio_alive_after_video_bye", audioAlive, $"audioAlive={audioAlive}");

            // 8. Завершение аудиосессии закрывает активное видео-соединение.
            using (var video2 = new VideoChannel(host, videoPort))
            {
                video2.Send(T_HELLO, 0, 0, BuildHelloJson("VideoHarness2", 1280, 720, 15));
                var ack2 = await video2.ReadAsync(3000);
                bool ack2Ok = ack2 != null && ack2.Type == T_ACK && BytesOf(ack2.Payload).GetProperty("ok").GetBoolean();
                audio.Send(T_BYE, 1, Array.Empty<byte>());
                var closed = await video2.ReadAsync(1800);
                CheckResult("audio_bye_closes_video", ack2Ok && closed == null, $"ack2Ok={ack2Ok}, videoClosed={closed == null}");
            }
            audio.Dispose();
            video.Dispose();

            bool allPassed = Checks.All(c => c.Passed);
            var result = new
            {
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                audioPort,
                videoPort,
                section = sectionName,
                jpegBytes = jpeg.Length,
                jpegFile = Path.GetFileName(jpegPath),
                publishedPng = published ? Path.GetFileName(publishedPng) : null,
                header = new
                {
                    activeSlot,
                    sequence,
                    generation = accessor.ReadInt32(72),
                    heartbeatMs = accessor.ReadInt64(48),
                    frameTimestampMs = accessor.ReadInt64(64),
                    publishedSha256 = sha,
                },
                checks = Checks,
                allPassed,
            };
            WriteResult(Path.Combine(_outDir, resultName), result);
            Log($"=== ИТОГ: проверок {Checks.Count}, пройдено {Checks.Count(c => c.Passed)}, allPassed={allPassed} ===");
            return allPassed ? 0 : 1;
        }
        catch (Exception ex)
        {
            Log("ИСКЛЮЧЕНИЕ: " + ex);
            WriteResult(Path.Combine(_outDir, resultName), new { allPassed = false, exception = ex.ToString(), checks = Checks });
            return 2;
        }
    }

    private const int VideoPortTimeoutMs = 1500;

    private static string Arg(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return fallback;
    }

    private static void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        Console.WriteLine(line);
        File.AppendAllText(_logPath, line + Environment.NewLine, new UTF8Encoding(false));
    }

    private static void CheckResult(string name, bool passed, string details)
    {
        Checks.Add(new Check(name, passed, details));
        Log($"{(passed ? "PASS" : "FAIL")}  {name}: {details}");
    }

    private static void WriteResult(string path, object result)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }), new UTF8Encoding(false));
    }

    private static byte[] BuildHelloJson(string device, int width, int height, int fps, string codec = "mjpeg")
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            app = "MicBridge",
            version = "2.0.0",
            device,
            codec,
            width,
            height,
            fps,
        });
    }

    private static byte[] BuildFramePayload(ulong ptsMs, ushort width, ushort height, byte[] jpeg)
    {
        var payload = new byte[16 + jpeg.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(0, 8), ptsMs);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(8, 2), width);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(10, 2), height);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(12, 4), (uint)jpeg.Length);
        jpeg.CopyTo(payload, 16);
        return payload;
    }

    private static byte[] CreateTestJpeg(string path)
    {
        using var bitmap = new Bitmap(1280, 720, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.FromArgb(0x1E, 0x3A, 0x8A));
            using var blue = new SolidBrush(Color.FromArgb(0x2F, 0x6F, 0xD0));
            using var green = new SolidBrush(Color.FromArgb(0x22, 0xB8, 0x7A));
            using var red = new SolidBrush(Color.FromArgb(0xE0, 0x4A, 0x4A));
            using var white = new SolidBrush(Color.White);
            g.FillRectangle(red, 80, 80, 400, 250);
            g.FillRectangle(green, 700, 100, 480, 220);
            g.FillRectangle(white, 200, 420, 880, 180);
            using var font = new Font("Segoe UI", 48, FontStyle.Bold, GraphicsUnit.Pixel);
            g.DrawString("MicBridge Video Test", font, Brushes.Black, 250, 470);
        }
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Jpeg);
        byte[] jpeg = ms.ToArray();
        File.WriteAllBytes(path, jpeg);
        return jpeg;
    }

    private static void SavePng(byte[] bgra, string path)
    {
        using var bmp = new Bitmap(1280, 720, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, 1280, 720), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < 720; y++)
                Marshal.Copy(bgra, y * 5120, IntPtr.Add(data.Scan0, y * data.Stride), 5120);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        bmp.Save(path, ImageFormat.Png);
    }

    private static void InitializeSectionHeader(MemoryMappedViewAccessor accessor)
    {
        accessor.Write(0, unchecked((int)VcamMagic));
        accessor.Write(4, 1);
        accessor.Write(8, VcamHeaderSize);
        accessor.Write(12, (int)VcamSlotCount);
        accessor.Write(16, (int)VcamWidth);
        accessor.Write(20, (int)VcamHeight);
        accessor.Write(24, 1);
        accessor.Write(28, 5120);
        accessor.Write(32, VcamFrameBytes);
        accessor.Write(36, 30);
        accessor.Write(40, 0L);
        accessor.Write(48, 0L);
        accessor.Write(56, -1);
        accessor.Write(60, 0);
        accessor.Write(64, 0L);
        accessor.Write(72, 0);
        accessor.Write(76, 0);
    }

    private static JsonElement BytesOf(byte[] payload) => JsonDocument.Parse(payload).RootElement.Clone();

    private static bool IsAckError(byte[] payload, string error)
    {
        try
        {
            var root = BytesOf(payload);
            return root.GetProperty("ok").GetBoolean() == false && root.GetProperty("error").GetString() == error;
        }
        catch { return false; }
    }

    private static byte[] BuildVideoFrame(byte type, uint seq, byte flags, byte[] payload)
    {
        var frame = new byte[16 + payload.Length];
        VideoMagic.CopyTo(frame, 0);
        frame[4] = type;
        frame[5] = flags;
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8, 4), seq);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(12, 4), (uint)payload.Length);
        payload.CopyTo(frame, 16);
        return frame;
    }

    private static byte[] BuildAudioFrame(byte type, uint seq, byte[] payload)
    {
        var frame = new byte[12 + payload.Length];
        AudioMagic.CopyTo(frame, 0);
        frame[2] = 1;
        frame[3] = type;
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4, 4), seq);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8, 4), (uint)payload.Length);
        payload.CopyTo(frame, 12);
        return frame;
    }

    private sealed record VideoFrame(byte Type, uint Seq, byte Flags, byte[] Payload);

    private sealed class VideoChannel : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;

        public VideoChannel(string host, int port)
        {
            _tcp = new TcpClient();
            _tcp.Connect(host, port);
            _tcp.NoDelay = true;
            _stream = _tcp.GetStream();
        }

        public void Send(byte type, uint seq, byte flags, byte[] payload)
        {
            byte[] frame = BuildVideoFrame(type, seq, flags, payload);
            _stream.Write(frame, 0, frame.Length);
            _stream.Flush();
        }

        public async Task<VideoFrame?> ReadAsync(int timeoutMs)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            try
            {
                byte[] header = new byte[16];
                await _stream.ReadExactlyAsync(header, cts.Token);
                if (header[0] != (byte)'M' || header[1] != (byte)'B' || header[2] != (byte)'V' || header[3] != (byte)'1')
                    throw new InvalidDataException("Invalid MBV1 magic");
                byte type = header[4];
                byte flags = header[5];
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8, 4));
                int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12, 4));
                byte[] payload = new byte[len];
                if (len > 0)
                    await _stream.ReadExactlyAsync(payload, cts.Token);
                return new VideoFrame(type, seq, flags, payload);
            }
            catch (OperationCanceledException) { return null; }
            catch (EndOfStreamException) { return null; }
            catch (IOException) { return null; }
        }

        public void Dispose()
        {
            try { _stream.Dispose(); } catch { }
            try { _tcp.Dispose(); } catch { }
        }
    }

    private sealed record AudioFrame(byte Type, uint Seq, byte[] Payload);

    private sealed class AudioChannel : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly object _writeLock = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly List<byte> _buffer = new();
        private Task? _keepAliveTask;
        private volatile bool _closed;
        public bool IsAlive => !_closed && _tcp.Connected;

        public AudioChannel(string host, int port)
        {
            _tcp = new TcpClient();
            _tcp.Connect(host, port);
            _tcp.NoDelay = true;
            _stream = _tcp.GetStream();
            _stream.ReadTimeout = 250;
        }

        public void Send(byte type, uint seq, byte[] payload)
        {
            lock (_writeLock)
            {
                byte[] frame = BuildAudioFrame(type, seq, payload);
                _stream.Write(frame, 0, frame.Length);
                _stream.Flush();
            }
        }

        public async Task<AudioFrame?> ReadAsync(int timeoutMs)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            try
            {
                byte[] header = new byte[12];
                await _stream.ReadExactlyAsync(header, cts.Token);
                byte type = header[3];
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4, 4));
                int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8, 4));
                byte[] payload = new byte[len];
                if (len > 0)
                    await _stream.ReadExactlyAsync(payload, cts.Token);
                return new AudioFrame(type, seq, payload);
            }
            catch (OperationCanceledException) { return null; }
            catch (EndOfStreamException) { return null; }
            catch (IOException) { return null; }
        }

        public void StartKeepAlive()
        {
            _keepAliveTask = Task.Run(KeepAliveLoop);
        }

        private void KeepAliveLoop()
        {
            byte[] chunk = new byte[4096];
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    int n = _stream.Read(chunk, 0, chunk.Length);
                    if (n <= 0)
                        break;
                    for (int i = 0; i < n; i++)
                        _buffer.Add(chunk[i]);
                    ProcessBuffer();
                }
                catch (IOException)
                {
                    // ReadTimeout истёк — проверяем соединение и продолжаем.
                    try
                    {
                        if (_tcp.Client.Poll(0, SelectMode.SelectRead) && _tcp.Client.Available == 0)
                            break;
                    }
                    catch { break; }
                }
                catch { break; }
            }
            _closed = true;
        }

        private void ProcessBuffer()
        {
            while (_buffer.Count >= 12)
            {
                uint len = BinaryPrimitives.ReadUInt32LittleEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_buffer).Slice(8, 4));
                if (len > 16384 || _buffer.Count < 12 + (int)len)
                    return;
                byte type = _buffer[3];
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_buffer).Slice(4, 4));
                _buffer.RemoveRange(0, 12 + (int)len);
                if (type == T_PING)
                {
                    try { Send(T_PONG, seq, Array.Empty<byte>()); } catch { }
                }
            }
        }

        public void Dispose()
        {
            _closed = true;
            try { _cts.Cancel(); } catch { }
            try { _stream.Dispose(); } catch { }
            try { _tcp.Dispose(); } catch { }
            try { _keepAliveTask?.Wait(500); } catch { }
            _cts.Dispose();
        }
    }
}
