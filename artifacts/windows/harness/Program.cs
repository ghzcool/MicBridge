using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MicBridge.AudioHarness;

/// <summary>
/// Сквозной тестовый клиент MicBridge v1 + запись с виртуального микрофона.
/// Проверяет протокол (HELLO/HELLO_ACK/AUDIO/STATE/PING/PONG/ERROR/BYE, busy, таймауты)
/// и фактическое прохождение тона 440/660 Гц в «Microphone (Steam Streaming Microphone)».
/// Реализация протокола в harness независима от MicBridge.Windows.
/// </summary>
internal static class Program
{
    private const byte Magic0 = 0x4D, Magic1 = 0x42;
    private const int HeaderSize = 12;
    private const int MaxPayload = 16384;
    private const int FrameSamples = 960;
    private const int SampleRate = 48000;

    private const byte T_HELLO = 1, T_HELLO_ACK = 2, T_AUDIO = 3, T_STATE = 4, T_PING = 5, T_PONG = 6, T_ERROR = 7, T_BYE = 8;

    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint period);

    private static readonly List<CheckResult> Checks = new();
    private static readonly StringBuilder LogBuilder = new();
    private static string _outDir = ".";
    private static string _logPath = "e2e_log.txt";

    private static async Task<int> Main(string[] args)
    {
        string host = ArgValue(args, "--host", "127.0.0.1");
        int port = int.Parse(ArgValue(args, "--port", "47801"), CultureInfo.InvariantCulture);
        _outDir = ArgValue(args, "--out", Directory.GetCurrentDirectory());
        string captureName = ArgValue(args, "--capture", "Microphone (Steam Streaming Microphone)");
        string tag = ArgValue(args, "--tag", "");
        string resultName = tag.Length == 0 ? "e2e_result.json" : $"e2e_{tag}_result.json";
        string wavName = tag.Length == 0 ? "audio_capture.wav" : $"e2e_{tag}_capture.wav";
        Directory.CreateDirectory(_outDir);
        _logPath = Path.Combine(_outDir, tag.Length == 0 ? "e2e_log.txt" : $"e2e_{tag}_log.txt");
        File.WriteAllText(_logPath, string.Empty, new UTF8Encoding(false));
        timeBeginPeriod(1);

        try
        {
            Log($"Harness запущен: сервер {host}:{port}, capture «{captureName}»");
            Log($"Время: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            // Режим удержания сессии (для скриншотов панели в состоянии «подключён / микрофон включён»)
            double holdSeconds = double.Parse(ArgValue(args, "--hold", "0"), CultureInfo.InvariantCulture);
            if (holdSeconds > 0)
            {
                string device = ArgValue(args, "--device", "Hold-Phone");
                using var holder = new TestClient(host, port, autoPong: true);
                await holder.SendHelloAsync(device: device);
                var holdAck = await holder.WaitForAsync(T_HELLO_ACK, 3000);
                Log("HOLD HELLO_ACK: " + (holdAck != null ? Encoding.UTF8.GetString(holdAck.Payload) : "нет ответа"));
                await holder.SendStateAsync(true);
                var holdClock = Stopwatch.StartNew();
                for (int i = 0; holdClock.Elapsed.TotalSeconds < holdSeconds; i++)
                {
                    await holder.SendAudioAsync(GenerateToneFrame(440.0, 0.5, i));
                    await Task.Delay(20);
                }
                await holder.SendStateAsync(false);
                await Task.Delay(500);
                await holder.SendByeAsync();
                await holder.WaitForCloseAsync(1500);
                Log("HOLD завершён");
                return 0;
            }

            // ---------- Подготовка захвата виртуального микрофона ----------
            using var capture = new MicCapture(captureName);
            Log($"Capture-устройство: «{capture.DeviceFriendlyName}», формат {capture.Format}");
            Log($"Состояние capture до старта: {capture.VolumeState}");
            capture.Start();
            await Task.Delay(300);

            // =====================================================================
            // 1. Протокольные проверки на коротких соединениях
            // =====================================================================
            Log("--- T1: HELLO с неподдерживаемым аудио (sampleRate=44100) ---");
            {
                using var c = new TestClient(host, port);
                await c.SendHelloAsync(sampleRate: 44100);
                var ack = await c.WaitForAsync(T_HELLO_ACK, 3000);
                bool closed = await c.WaitForCloseAsync(2000);
                var json = ack != null ? ParseJson(ack.Payload) : null;
                bool ok = json != null && json.Value.GetProperty("ok").GetBoolean() == false &&
                          json.Value.GetProperty("error").GetString() == "unsupported_audio" && closed;
                AddCheck("unsupported_audio", ok, ack == null ? "нет HELLO_ACK" : $"error={Str(json, "error")}, closed={closed}");
            }

            Log("--- T2: HELLO с некорректным JSON ---");
            {
                using var c = new TestClient(host, port);
                await c.SendAsync(T_HELLO, 0, Encoding.UTF8.GetBytes("{not valid json"));
                var err = await c.WaitForAsync(T_ERROR, 3000);
                var json = err != null ? ParseJson(err.Payload) : null;
                bool closed = await c.WaitForCloseAsync(2000);
                bool ok = json != null && json.Value.GetProperty("error").GetString() == "bad_hello" && closed;
                AddCheck("bad_hello", ok, err == null ? "нет ERROR" : $"error={Str(json, "error")}, closed={closed}");
            }

            Log("--- T3: кадр с неверным magic ---");
            {
                using var c = new TestClient(host, port);
                var garbage = new byte[HeaderSize];
                garbage[0] = (byte)'X';
                garbage[1] = (byte)'Y';
                garbage[2] = 1;
                garbage[3] = T_HELLO;
                await c.SendRawAsync(garbage);
                var err = await c.WaitForAsync(T_ERROR, 3000);
                var json = err != null ? ParseJson(err.Payload) : null;
                bool closed = await c.WaitForCloseAsync(2000);
                bool ok = json != null && json.Value.GetProperty("error").GetString() == "protocol_error" && closed;
                AddCheck("protocol_error_bad_magic", ok, err == null ? "нет ERROR" : $"error={Str(json, "error")}, closed={closed}");
            }

            Log("--- T4: соединение без HELLO закрывается через ~3 с ---");
            {
                var sw = Stopwatch.StartNew();
                using var c = new TestClient(host, port, autoPong: false);
                bool closed = await c.WaitForCloseAsync(6000);
                double elapsed = sw.Elapsed.TotalSeconds;
                bool ok = closed && elapsed >= 2.6 && elapsed <= 4.5;
                AddCheck("hello_timeout_3s", ok, $"closed={closed}, elapsed={elapsed:F2} c");
            }

            Log("--- T5: W7 heartbeat — PING каждые ~2 с, без PONG сессия закрывается через ~6 с (ERROR timeout) ---");
            {
                using var c = new TestClient(host, port, autoPong: false);
                await c.SendHelloAsync();
                var ack = await c.WaitForAsync(T_HELLO_ACK, 3000);
                bool ackOk = ack != null && ParseJson(ack.Payload)!.Value.GetProperty("ok").GetBoolean();
                var sw = Stopwatch.StartNew();
                var pingTimes = new List<double>();
                var errorJson = (JsonElement?)null;
                bool closed = false;
                while (sw.Elapsed.TotalSeconds < 10)
                {
                    var frame = await c.ReadAsync(10000);
                    if (frame == null) { closed = true; break; }
                    if (frame.Type == T_PING) pingTimes.Add(sw.Elapsed.TotalSeconds);
                    if (frame.Type == T_ERROR) errorJson = ParseJson(frame.Payload);
                }
                double elapsed = sw.Elapsed.TotalSeconds;
                var intervals = new List<double>();
                for (int i = 1; i < pingTimes.Count; i++) intervals.Add(pingTimes[i] - pingTimes[i - 1]);
                bool pingOk = pingTimes.Count >= 2 && pingTimes[0] >= 1.8 && pingTimes[0] <= 2.6 && intervals.All(v => v >= 1.7 && v <= 2.5);
                bool timeoutOk = closed && elapsed >= 5.5 && elapsed <= 7.5 && errorJson != null && errorJson.Value.GetProperty("error").GetString() == "timeout";
                AddCheck("heartbeat_ping_2s", ackOk && pingOk, $"ack={ackOk}, pings=[{string.Join(", ", pingTimes.Select(t => t.ToString("F2", CultureInfo.InvariantCulture)))}] c");
                AddCheck("inactivity_timeout_6s", timeoutOk, $"closed={closed}, elapsed={elapsed:F2} c, error={Str(errorJson, "error")}");
            }

            // =====================================================================
            // 2. Основная аудиосессия W5 + W6 (busy) + W9 (обрыв) + W8 (повтор)
            // =====================================================================
            Log("--- W5/W6/W9/W8: основная сессия с тоном 440 Гц ---");
            int idxTone1Start, idxTone1End, idxState0A, idxSilence1End;
            int idxClose = 0, idxSilence2End = 0;
            int idxTone2Start = 0, idxTone2End = 0, idxState0B = 0, idxSilence3End = 0;
            bool busyOk, ack1Ok, pingOkMain = false, reconnectOk = false;
            int pingCountMain = 0;
            var pingGapsMain = new List<double>();
            string virtualMic = "";
            string serverName = "";

            using (var client = new TestClient(host, port, autoPong: true))
            {
                await client.SendHelloAsync(device: "Harness-PC");
                var ack = await client.WaitForAsync(T_HELLO_ACK, 3000);
                var ackJson = ack != null ? ParseJson(ack.Payload) : null;
                ack1Ok = ackJson != null && ackJson.Value.GetProperty("ok").GetBoolean();
                if (ackJson != null)
                {
                    virtualMic = ackJson.Value.TryGetProperty("virtualMic", out var vm) ? vm.GetString() ?? "" : "";
                    serverName = ackJson.Value.TryGetProperty("name", out var nm) ? nm.GetString() ?? "" : "";
                }
                Log($"HELLO_ACK: ok={ack1Ok}, virtualMic={virtualMic}, name={serverName}, payload={Encoding.UTF8.GetString(ack?.Payload ?? Array.Empty<byte>())}");
                AddCheck("hello_ack_ok", ack1Ok && virtualMic.Length > 0, $"ok={ack1Ok}, virtualMic={virtualMic}, name={serverName}");

                // --- W6: второй клиент получает busy ---
                using (var c2 = new TestClient(host, port, autoPong: false))
                {
                    await c2.SendHelloAsync(device: "Second-Phone");
                    var ack2 = await c2.WaitForAsync(T_HELLO_ACK, 3000);
                    var json2 = ack2 != null ? ParseJson(ack2.Payload) : null;
                    bool closed2 = await c2.WaitForCloseAsync(2000);
                    busyOk = json2 != null && json2.Value.GetProperty("ok").GetBoolean() == false &&
                             json2.Value.GetProperty("error").GetString() == "busy" && closed2;
                    AddCheck("w6_busy_second_client", busyOk, ack2 == null ? "нет ответа" : $"ok={json2?.GetProperty("ok").GetBoolean()}, error={Str(json2, "error")}, message={Str(json2, "message")}, closed={closed2}");
                }

                // --- W5: STATE 1 → 2.5 с тона 440 Гц (0.5 амплитуда) ---
                var statsBeforeTone = capture.CollectGarbageStats(); // no-op для читаемости
                idxTone1Start = capture.SampleCount;
                long t1 = Environment.TickCount64;
                await client.SendStateAsync(true);
                const int toneFrames = 125;
                var scheduler = Stopwatch.StartNew();
                for (int i = 0; i < toneFrames; i++)
                {
                    byte[] frame = GenerateToneFrame(440.0, 0.5, i);
                    await client.SendAudioAsync(frame);
                    long targetMs = (long)Math.Round((i + 1) * 19.0);
                    while (scheduler.ElapsedMilliseconds < targetMs)
                        Thread.Sleep(0);
                }
                long toneSendMs = Environment.TickCount64 - t1;
                idxTone1End = capture.SampleCount;
                await client.SendStateAsync(false);
                idxState0A = capture.SampleCount;
                Log($"Тон 440 Гц отправлен: {toneFrames} кадров за {toneSendMs} мс; захват: начало {idxTone1Start}, конец {idxTone1End}, STATE 0 на {idxState0A}");

                // Кадры AUDIO в выключенном состоянии (mute) должны отбрасываться сервером
                for (int i = 0; i < 25; i++)
                {
                    await client.SendAudioAsync(GenerateToneFrame(880.0, 0.5, i));
                    await Task.Delay(19);
                }
                await Task.Delay(1100);
                idxSilence1End = capture.SampleCount;

                // --- W9: STATE 1 → тон 440 Гц 0.8 с → резкий обрыв сокета ---
                await client.SendStateAsync(true);
                for (int i = 0; i < 40; i++)
                {
                    await client.SendAudioAsync(GenerateToneFrame(440.0, 0.5, i));
                    await Task.Delay(19);
                }
                idxClose = capture.SampleCount;
                bool aliveBeforeAbort = !client.Closed;
                client.Abort(); // резкое закрытие сокета без BYE
                Log($"Сокет резко закрыт на отсчёте захвата {idxClose}");
                await Task.Delay(1600);
                idxSilence2End = capture.SampleCount;

                pingCountMain = client.PingTimes.Count;
                for (int i = 1; i < client.PingTimes.Count; i++)
                    pingGapsMain.Add(client.PingTimes[i] - client.PingTimes[i - 1]);
                pingOkMain = pingCountMain >= 2 && pingGapsMain.All(g => g >= 1.7 && g <= 2.5) && aliveBeforeAbort;
                AddCheck("heartbeat_with_pong_alive", pingOkMain, $"PING получено {pingCountMain}, интервалы=[{string.Join(", ", pingGapsMain.Select(v => v.ToString("F2", CultureInfo.InvariantCulture)))}] c, сессия жива до обрыва={aliveBeforeAbort}");
            }

            // --- W8: повторное подключение после обрыва ---
            using (var client = new TestClient(host, port, autoPong: true))
            {
                await Task.Delay(150);
                await client.SendHelloAsync(device: "Harness-PC-2");
                var ack = await client.WaitForAsync(T_HELLO_ACK, 3000);
                var ackJson = ack != null ? ParseJson(ack.Payload) : null;
                bool ackOk = ackJson != null && ackJson.Value.GetProperty("ok").GetBoolean();
                if (ackOk)
                {
                    idxTone2Start = capture.SampleCount;
                    await client.SendStateAsync(true);
                    for (int i = 0; i < 60; i++)
                    {
                        // равномерная подача без пауз: кадр каждые 19 мс (чуть быстрее реального времени, без underrun)
                        await client.SendAudioAsync(GenerateToneFrame(660.0, 0.5, i));
                        var target = Stopwatch.StartNew();
                        while (target.ElapsedMilliseconds < 19)
                            Thread.Sleep(0);
                    }
                    idxTone2End = capture.SampleCount;
                    await client.SendStateAsync(false);
                    idxState0B = capture.SampleCount;
                    await Task.Delay(1200);
                    idxSilence3End = capture.SampleCount;
                    await client.SendByeAsync();
                    bool closed = await client.WaitForCloseAsync(2000);
                    reconnectOk = ackOk && closed;
                    AddCheck("w8_reconnect_after_abort", reconnectOk, $"ack={ackOk}, closedAfterBye={closed}");
                }
                else
                {
                    AddCheck("w8_reconnect_after_abort", false, "HELLO_ACK не ok");
                }
            }

            await Task.Delay(200);
            capture.Stop();
            var samples = capture.Snapshot();
            Log($"Запись capture завершена: {samples.Length} отсчётов ({samples.Length / (double)SampleRate:F2} с)");
            SaveWav(Path.Combine(_outDir, wavName), samples, SampleRate);

            // =====================================================================
            // 3. Анализ записи виртуального микрофона
            // =====================================================================
            Log("--- Анализ записи ---");
            const int sr = SampleRate;
            var tone1 = Analyze(samples, idxTone1Start + (int)(0.8 * sr), idxTone1End - (int)(0.15 * sr), sr);
            var tone2 = Analyze(samples, idxTone2Start + (int)(0.5 * sr), idxTone2End - (int)(0.1 * sr), sr);
            var sil1 = Analyze(samples, idxState0A + (int)(0.9 * sr), idxSilence1End, sr);
            var sil2 = Analyze(samples, idxClose + (int)(0.9 * sr), idxSilence2End, sr);
            var sil3 = Analyze(samples, idxState0B + (int)(0.9 * sr), idxSilence3End, sr);
            var preTone = Analyze(samples, 0, Math.Max(0, idxTone1Start - (int)(0.1 * sr)), sr);

            Log($"Тон 440 Гц (W5): RMS={tone1.Rms:F4}, пик={tone1.Peak:F4}, частота(по переходам)={tone1.Freq:F1} Гц, Гёрцель 440={tone1.Amp440:F4}, 660={tone1.Amp660:F4}, 1000={tone1.Amp1000:F4}, отсчётов={tone1.Count}");
            Log($"Тишина до тона: RMS={preTone.Rms:F6}, пик={preTone.Peak:F6}");
            Log($"Тишина после STATE 0 (включая AUDIO в mute): RMS={sil1.Rms:F6}, пик={sil1.Peak:F6}, отсчётов={sil1.Count}");
            Log($"Тишина после обрыва сокета (W9): RMS={sil2.Rms:F6}, пик={sil2.Peak:F6}, отсчётов={sil2.Count}");
            Log($"Тон 660 Гц после повторного подключения (W8): RMS={tone2.Rms:F4}, пик={tone2.Peak:F4}, частота={tone2.Freq:F1} Гц, Гёрцель 660={tone2.Amp660:F4}, 440={tone2.Amp440:F4}, 1000={tone2.Amp1000:F4}, отсчётов={tone2.Count}");
            Log($"Тишина после STATE 0 (W8): RMS={sil3.Rms:F6}, пик={sil3.Peak:F6}, отсчётов={sil3.Count}");

            bool tone1Ok = tone1.Count > sr * 0.5 && tone1.Rms >= 0.25 && tone1.Rms <= 0.42 && tone1.Peak >= 0.40 && tone1.Peak <= 0.60 &&
                           Math.Abs(tone1.Freq - 440.0) <= 8.0 && tone1.Amp440 >= 0.35 && tone1.Amp660 < 0.05 && tone1.Amp1000 < 0.05;
            AddCheck("w5_tone_440_audio_in_virtual_mic", tone1Ok,
                $"RMS={tone1.Rms:F4} (ожидается ~0.354), пик={tone1.Peak:F4} (ожидается ~0.5), частота={tone1.Freq:F1} Гц, амплитуда 440 Гц={tone1.Amp440:F4}, 660 Гц={tone1.Amp660:F4}, 1000 Гц={tone1.Amp1000:F4}");

            bool sil1Ok = sil1.Count > sr * 0.3 && sil1.Rms < 0.001 && sil1.Peak < 0.005;
            AddCheck("w5_silence_after_state0_and_muted_audio_dropped", sil1Ok, $"RMS={sil1.Rms:F6}, пик={sil1.Peak:F6}, длительность окна={sil1.Count / (double)sr:F2} с");

            bool sil2Ok = sil2.Count > sr * 0.2 && sil2.Rms < 0.001 && sil2.Peak < 0.005;
            AddCheck("w9_silence_after_abrupt_disconnect", sil2Ok, $"RMS={sil2.Rms:F6}, пик={sil2.Peak:F6}");

            bool tone2Ok = tone2.Count > sr * 0.3 && tone2.Rms >= 0.25 && tone2.Rms <= 0.42 && tone2.Peak >= 0.40 && tone2.Peak <= 0.60 &&
                           Math.Abs(tone2.Freq - 660.0) <= 10.0 && tone2.Amp660 >= 0.35 && tone2.Amp440 < 0.05 && tone2.Amp1000 < 0.05;
            AddCheck("w8_tone_660_after_reconnect", tone2Ok,
                $"RMS={tone2.Rms:F4}, пик={tone2.Peak:F4}, частота={tone2.Freq:F1} Гц, амплитуда 660 Гц={tone2.Amp660:F4}, 440 Гц={tone2.Amp440:F4}, 1000 Гц={tone2.Amp1000:F4}");

            bool sil3Ok = sil3.Count > sr * 0.2 && sil3.Rms < 0.001 && sil3.Peak < 0.005;
            AddCheck("w8_silence_after_state0", sil3Ok, $"RMS={sil3.Rms:F6}, пик={sil3.Peak:F6}");

            Log($"Capture после теста: {capture.VolumeState}");

            // ---------- Итог ----------
            bool allPassed = Checks.All(c => c.Passed);
            var result = new
            {
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                server = $"{host}:{port}",
                captureDevice = capture.DeviceFriendlyName,
                captureFormat = capture.Format.ToString(),
                allPassed,
                checks = Checks,
                measurements = new
                {
                    tone440 = tone1,
                    tone660 = tone2,
                    silenceBeforeTone = preTone,
                    silenceAfterState0 = sil1,
                    silenceAfterAbort = sil2,
                    silenceAfterReconnectState0 = sil3,
                    pingIntervalsMainSession = pingGapsMain,
                    captureSeconds = samples.Length / (double)sr,
                },
            };
            string resultJson = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            File.WriteAllText(Path.Combine(_outDir, resultName), resultJson, new UTF8Encoding(false));

            Log("=== ИТОГ ===");
            foreach (var c in Checks)
                Log($"{(c.Passed ? "PASS" : "FAIL")}  {c.Name}: {c.Details}");
            Log(allPassed ? "ВСЕ ПРОВЕРКИ ПРОЙДЕНЫ" : "ЕСТЬ НЕПРОЙДЕННЫЕ ПРОВЕРКИ");
            return allPassed ? 0 : 1;
        }
        catch (Exception ex)
        {
            Log($"ИСКЛЮЧЕНИЕ: {ex}");
            File.WriteAllText(Path.Combine(_outDir, resultName), JsonSerializer.Serialize(new { allPassed = false, exception = ex.ToString(), checks = Checks }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            return 2;
        }
        finally
        {
            timeEndPeriod(1);
        }
    }

    // ------------------------------------------------------------------ Вспомогательные методы

    private static string ArgValue(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
                return args[i + 1];
        }
        return fallback;
    }

    private static void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        Console.WriteLine(line);
        LogBuilder.AppendLine(line);
        File.AppendAllText(_logPath, line + Environment.NewLine, new UTF8Encoding(false));
    }

    private static void AddCheck(string name, bool passed, string details)
    {
        Checks.Add(new CheckResult(name, passed, details));
        Log($"{(passed ? "PASS" : "FAIL")}  {name}: {details}");
    }

    private static JsonElement? ParseJson(byte[] payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    private static string Str(JsonElement? json, string name)
    {
        if (json == null || !json.Value.TryGetProperty(name, out var prop))
            return "";
        return prop.ValueKind == JsonValueKind.String ? prop.GetString() ?? "" : prop.ToString();
    }

    private static byte[] GenerateToneFrame(double frequency, double amplitude, int frameIndex)
    {
        var frame = new byte[FrameSamples * 2];
        double twoPi = 2.0 * Math.PI * frequency / SampleRate;
        for (int i = 0; i < FrameSamples; i++)
        {
            long n = (long)frameIndex * FrameSamples + i;
            short sample = (short)Math.Round(amplitude * short.MaxValue * Math.Sin(twoPi * n));
            BinaryPrimitives.WriteInt16LittleEndian(frame.AsSpan(i * 2, 2), sample);
        }
        return frame;
    }

    private static SegmentStats Analyze(float[] data, int start, int end, int sampleRate)
    {
        start = Math.Clamp(start, 0, data.Length);
        end = Math.Clamp(end, start, data.Length);
        int count = end - start;
        if (count == 0)
            return new SegmentStats(0, 0, 0, 0, 0, 0, 0, 0);

        double sumSq = 0;
        float peak = 0;
        int risingCrossings = 0;
        double re440 = 0, im440 = 0, re660 = 0, im660 = 0, re1000 = 0, im1000 = 0;
        double w440 = 2 * Math.PI * 440.0 / sampleRate;
        double w660 = 2 * Math.PI * 660.0 / sampleRate;
        double w1000 = 2 * Math.PI * 1000.0 / sampleRate;
        for (int i = 0; i < count; i++)
        {
            float x = data[start + i];
            sumSq += (double)x * x;
            float a = Math.Abs(x);
            if (a > peak) peak = a;
            if (i > 0 && data[start + i - 1] < 0 && x >= 0)
                risingCrossings++;
            re440 += x * Math.Cos(w440 * i);
            im440 += x * Math.Sin(w440 * i);
            re660 += x * Math.Cos(w660 * i);
            im660 += x * Math.Sin(w660 * i);
            re1000 += x * Math.Cos(w1000 * i);
            im1000 += x * Math.Sin(w1000 * i);
        }
        double rms = Math.Sqrt(sumSq / count);
        double freq = risingCrossings * (double)sampleRate / count;
        double amp440 = 2.0 * Math.Sqrt(re440 * re440 + im440 * im440) / count;
        double amp660 = 2.0 * Math.Sqrt(re660 * re660 + im660 * im660) / count;
        double amp1000 = 2.0 * Math.Sqrt(re1000 * re1000 + im1000 * im1000) / count;
        return new SegmentStats(rms, peak, freq, amp440, amp660, amp1000, count, count / (double)sampleRate);
    }

    private static void SaveWav(string path, float[] samples, int sampleRate)
    {
        // WAV PCM16 моно из float-записи (для прослушивания/анализа)
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        int dataBytes = samples.Length * 2;
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        foreach (float s in samples)
        {
            short v = (short)Math.Clamp(Math.Round(s * 32768f), short.MinValue, short.MaxValue);
            bw.Write(v);
        }
    }

    private sealed record CheckResult(string Name, bool Passed, string Details);

    private sealed record SegmentStats(double Rms, float Peak, double Freq, double Amp440, double Amp660, double Amp1000, int Count, double Seconds);
}

/// <summary>Независимый TCP-клиент протокола MicBridge v1 для harness.</summary>
internal sealed class TestClient : IDisposable
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly Channel<ReceivedFrame> _frames = Channel.CreateUnbounded<ReceivedFrame>();
    private readonly Task _readerTask;
    private readonly bool _autoPong;
    private uint _txSeq;
    private int _closed;
    private readonly List<double> _pingTicks = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public List<double> PingTimes { get; } = new();
    public bool Closed => Volatile.Read(ref _closed) == 1;

    public TestClient(string host, int port, bool autoPong = true)
    {
        _autoPong = autoPong;
        _tcp = new TcpClient();
        _tcp.NoDelay = true;
        _tcp.Connect(host, port);
        _stream = _tcp.GetStream();
        _readerTask = Task.Run(ReaderLoopAsync);
    }

    private static byte[] BuildFrame(byte type, uint seq, ReadOnlySpan<byte> payload)
    {
        var buf = new byte[12 + payload.Length];
        buf[0] = 0x4D;
        buf[1] = 0x42;
        buf[2] = 1;
        buf[3] = type;
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), seq);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8, 4), (uint)payload.Length);
        payload.CopyTo(buf.AsSpan(12));
        return buf;
    }

    public async Task SendRawAsync(byte[] bytes)
    {
        await _writeLock.WaitAsync();
        try { await _stream.WriteAsync(bytes); await _stream.FlushAsync(); }
        finally { _writeLock.Release(); }
    }

    public Task SendAsync(byte type, uint seq, ReadOnlySpan<byte> payload) => SendRawAsync(BuildFrame(type, seq, payload));

    public Task SendHelloAsync(string device = "Harness", int sampleRate = 48000)
    {
        string json = $"{{\"app\":\"MicBridgeHarness\",\"version\":\"1.0.0\",\"device\":\"{device}\",\"sampleRate\":{sampleRate},\"channels\":1,\"bits\":16,\"frameSamples\":960}}";
        _txSeq = 1;
        return SendAsync(1, 0, Encoding.UTF8.GetBytes(json));
    }

    public Task SendStateAsync(bool active)
    {
        uint seq = _txSeq++;
        return SendAsync(4, seq, new[] { active ? (byte)1 : (byte)0 });
    }

    public Task SendAudioAsync(byte[] pcm1920)
    {
        uint seq = _txSeq++;
        return SendAsync(3, seq, pcm1920);
    }

    public Task SendPongAsync(uint pingSeq) => SendAsync(6, pingSeq, ReadOnlySpan<byte>.Empty);

    public Task SendByeAsync()
    {
        uint seq = _txSeq++;
        return SendAsync(8, seq, ReadOnlySpan<byte>.Empty);
    }

    private async Task ReaderLoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                byte[] header = new byte[12];
                if (!await ReadExactAsync(header, 12))
                {
                    Interlocked.Exchange(ref _closed, 1);
                    break;
                }
                if (header[0] != 0x4D || header[1] != 0x42 || header[2] != 1)
                {
                    Interlocked.Exchange(ref _closed, 1);
                    break;
                }
                byte type = header[3];
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4, 4));
                uint length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8, 4));
                if (length > 16384)
                {
                    Interlocked.Exchange(ref _closed, 1);
                    break;
                }
                byte[] payload = new byte[length];
                if (length > 0 && !await ReadExactAsync(payload, (int)length))
                {
                    Interlocked.Exchange(ref _closed, 1);
                    break;
                }
                var frame = new ReceivedFrame(type, seq, payload, _clock.Elapsed.TotalSeconds);
                if (type == 5)
                {
                    lock (PingTimes)
                        PingTimes.Add(frame.Tick);
                    if (_autoPong)
                        await SendPongAsync(seq);
                }
                _frames.Writer.TryWrite(frame);
            }
        }
        catch
        {
            Interlocked.Exchange(ref _closed, 1);
        }
        finally
        {
            Interlocked.Exchange(ref _closed, 1);
            _frames.Writer.TryComplete();
        }
    }

    private async Task<bool> ReadExactAsync(byte[] buffer, int count)
    {
        int offset = 0;
        while (offset < count)
        {
            int n = await _stream.ReadAsync(buffer.AsMemory(offset, count - offset), _cts.Token);
            if (n <= 0) return false;
            offset += n;
        }
        return true;
    }

    public async Task<ReceivedFrame?> ReadAsync(int timeoutMs)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        cts.CancelAfter(timeoutMs);
        try
        {
            if (await _frames.Reader.WaitToReadAsync(cts.Token))
            {
                if (_frames.Reader.TryRead(out var frame))
                    return frame;
            }
        }
        catch (OperationCanceledException) { }
        return null;
    }

    public async Task<ReceivedFrame?> TryReadAsync(int timeoutMs) => await ReadAsync(timeoutMs);

    public async Task<ReceivedFrame?> WaitForAsync(byte type, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            int remaining = (int)Math.Max(1, timeoutMs - sw.ElapsedMilliseconds);
            var frame = await ReadAsync(remaining);
            if (frame == null) return null;
            if (frame.Type == type) return frame;
        }
        return null;
    }

    public async Task<bool> WaitForCloseAsync(int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (Closed) return true;
            await Task.Delay(15);
        }
        return Closed;
    }

    public void Abort()
    {
        // Резкое закрытие сокета без BYE (RST)
        try { _tcp.Client.LingerState = new System.Net.Sockets.LingerOption(true, 0); } catch { }
        try { _tcp.Client.Close(); } catch { }
        try { _cts.Cancel(); } catch { }
    }

    public void Dispose()
    {
        try { _cts.Cancel(); } catch { }
        try { _tcp.Close(); } catch { }
        try { _readerTask.Wait(500); } catch { }
        _cts.Dispose();
    }
}

internal sealed record ReceivedFrame(byte Type, uint Seq, byte[] Payload, double Tick);

/// <summary>Захват с виртуального микрофона (WASAPI shared) в моно float 48 кГц.</summary>
internal sealed class MicCapture : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator;
    private readonly MMDevice? _device;
    private readonly WasapiCapture? _capture;
    private readonly WaveFormat? _format;
    private readonly object _lock = new();
    private readonly List<float> _samples = new();
    private readonly int _channels;
    private readonly int _bytesPerSample;
    private readonly bool _isFloat;
    private bool _stopped;

    public string DeviceFriendlyName { get; }
    public WaveFormat Format => _format ?? throw new InvalidOperationException("Устройство захвата не найдено");
    public string VolumeState { get; }

    public MicCapture(string friendlyName)
    {
        _enumerator = new MMDeviceEnumerator();
        var devices = _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
        foreach (var d in devices)
        {
            if (d.FriendlyName.Contains(friendlyName, StringComparison.OrdinalIgnoreCase))
            {
                _device = d;
                break;
            }
        }
        if (_device == null)
            throw new InvalidOperationException($"Capture-устройство «{friendlyName}» не найдено");

        DeviceFriendlyName = _device.FriendlyName;
        try
        {
            var vol = _device.AudioEndpointVolume;
            VolumeState = $"Mute={vol.Mute}, MasterVolumeLevel={vol.MasterVolumeLevel:F2} дБ, Scalar={vol.MasterVolumeLevelScalar:F3}";
        }
        catch (Exception ex)
        {
            VolumeState = "объём недоступен: " + ex.Message;
        }

        _capture = new WasapiCapture(_device);
        _format = _capture.WaveFormat;
        _channels = Math.Max(1, _format.Channels);
        _bytesPerSample = _format.BitsPerSample / 8;
        _isFloat = _format.Encoding == WaveFormatEncoding.IeeeFloat;
        if (_format is WaveFormatExtensible ext)
            _isFloat = ext.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71"); // KSDATAFORMAT_SUBTYPE_IEEE_FLOAT
        _capture.DataAvailable += OnDataAvailable;
    }

    public void Start() => _capture!.StartRecording();

    public void Stop()
    {
        if (_stopped) return;
        _stopped = true;
        try { _capture!.StopRecording(); } catch { }
        Thread.Sleep(150);
    }

    public int SampleCount
    {
        get { lock (_lock) return _samples.Count; }
    }

    public float[] Snapshot()
    {
        lock (_lock) return _samples.ToArray();
    }

    public int CollectGarbageStats() => 0;

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        try
        {
            if (_format == null || e.BytesRecorded <= 0)
                return;
            int frameBytes = _bytesPerSample * _channels;
            int frames = e.BytesRecorded / frameBytes;
            if (frames <= 0)
                return;
            var mono = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                double sum = 0;
                for (int ch = 0; ch < _channels; ch++)
                {
                    int off = f * frameBytes + ch * _bytesPerSample;
                    double v;
                    if (_isFloat && _bytesPerSample == 4)
                        v = BinaryPrimitives.ReadSingleLittleEndian(e.Buffer.AsSpan(off, 4));
                    else if (_isFloat && _bytesPerSample == 8)
                        v = BinaryPrimitives.ReadDoubleLittleEndian(e.Buffer.AsSpan(off, 8));
                    else if (_bytesPerSample == 2)
                        v = BinaryPrimitives.ReadInt16LittleEndian(e.Buffer.AsSpan(off, 2)) / 32768.0;
                    else if (_bytesPerSample == 4)
                        v = BinaryPrimitives.ReadInt32LittleEndian(e.Buffer.AsSpan(off, 4)) / 2147483648.0;
                    else
                        v = 0;
                    sum += v;
                }
                mono[f] = (float)(sum / _channels);
            }
            lock (_lock)
                _samples.AddRange(mono);
        }
        catch
        {
            // не роняем захват из-за единичного сбоя
        }
    }

    public void Dispose()
    {
        try { Stop(); } catch { }
        try { if (_capture != null) { _capture.DataAvailable -= OnDataAvailable; _capture.Dispose(); } } catch { }
        try { _device?.Dispose(); } catch { }
        try { _enumerator.Dispose(); } catch { }
    }
}
