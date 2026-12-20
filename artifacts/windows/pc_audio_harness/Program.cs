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

namespace MicBridge.PcAudioHarness;

/// <summary>
/// Независимый E2E-harness для расширения pcAudio (протокол MicBridge v1, версия приложения 1.3.0):
///   --mode main (по умолчанию): HELLO с features, SPEAKER/SPEAKER_STATUS, поток PC_AUDIO при тоне 440 Гц
///       в устройство «Steam Streaming Speakers» (сервер запущен с MICBRIDGE_PC_AUDIO_DEVICE=Steam Streaming Speakers);
///       проверяет амплитуду/частоту/RMS/непрерывность/тишину, PING→PONG, повторный SPEAKER 1, выключение,
///       повторное включение, старых клиентов без features, неизвестные features, невалидные features/SPEAKER.
///   --mode error: сервер запущен с MICBRIDGE_PC_AUDIO_DEVICE=__nonexistent__ → STATUS pc_audio_unavailable.
///   --mode panelClient: клиент для UI-сценария переключения тумблера в панели; пишет журнал событий.
/// </summary>
internal static class Program
{
    private const byte T_HELLO = 1, T_HELLO_ACK = 2, T_AUDIO = 3, T_STATE = 4, T_PING = 5, T_PONG = 6, T_ERROR = 7, T_BYE = 8,
        T_SPEAKER = 9, T_PC_AUDIO = 10, T_SPEAKER_STATUS = 11;

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] private static extern uint TimeBeginPeriod(uint period);
    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")] private static extern uint TimeEndPeriod(uint period);

    private static string _outDir = ".";
    private static string _logPath = "pc_audio_log.txt";
    private static readonly List<CheckResult> Checks = new();

    private static async Task<int> Main(string[] args)
    {
        _outDir = Arg(args, "--out", Directory.GetCurrentDirectory());
        Directory.CreateDirectory(_outDir);
        TimeBeginPeriod(1);
        try
        {
            string mode = Arg(args, "--mode", "main");
            return mode switch
            {
                "main" => await RunMainAsync(args),
                "error" => await RunErrorAsync(args),
                "panelClient" => await RunPanelClientAsync(args),
                "probe" => await RunProbeAsync(args),
                "noFeedback" => await RunNoFeedbackAsync(args),
                "setDefault" => RunSetDefault(args),
                "getDefault" => RunGetDefault(),
                _ => UnknownMode(mode),
            };
        }
        finally
        {
            TimeEndPeriod(1);
        }
    }

    private static int UnknownMode(string mode)
    {
        Console.Error.WriteLine("Неизвестный режим: " + mode);
        return 2;
    }

    private static string Arg(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
                return args[i + 1];
        }
        return fallback;
    }

    private static void InitLog(string fileName)
    {
        _logPath = Path.Combine(_outDir, fileName);
        File.WriteAllText(_logPath, string.Empty, new UTF8Encoding(false));
    }

    private static void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        Console.WriteLine(line);
        File.AppendAllText(_logPath, line + Environment.NewLine, new UTF8Encoding(false));
    }

    private static void Check(string name, bool passed, string details)
    {
        Checks.Add(new CheckResult(name, passed, details));
        Log($"{(passed ? "PASS" : "FAIL")}  {name}: {details}");
    }

    private static void WriteResult(string fileName, object result)
    {
        string json = JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        });
        File.WriteAllText(Path.Combine(_outDir, fileName), json, new UTF8Encoding(false));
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
            return string.Empty;
        return prop.ValueKind == JsonValueKind.String ? prop.GetString() ?? string.Empty : prop.ToString();
    }

    private static bool? Bool(JsonElement? json, string name)
    {
        if (json == null || !json.Value.TryGetProperty(name, out var prop))
            return null;
        return prop.ValueKind == JsonValueKind.True ? true : (prop.ValueKind == JsonValueKind.False ? false : null);
    }

    private static List<string> StringArray(JsonElement? json, string name, out bool present)
    {
        present = false;
        var list = new List<string>();
        if (json == null || !json.Value.TryGetProperty(name, out var prop))
            return list;
        present = true;
        if (prop.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var item in prop.EnumerateArray())
            list.Add(item.ValueKind == JsonValueKind.String ? item.GetString() ?? string.Empty : "?");
        return list;
    }

    // ============================================================================================ main

    private static async Task<int> RunMainAsync(string[] args)
    {
        InitLog("pc_audio_log.txt");
        string host = Arg(args, "--host", "127.0.0.1");
        int port = int.Parse(Arg(args, "--port", "47800"), CultureInfo.InvariantCulture);
        string playbackDevice = Arg(args, "--device", "Steam Streaming Speakers");
        Checks.Clear();

        Log($"PcAudio harness (main): сервер {host}:{port}, воспроизведение тона в «{playbackDevice}»");

        var collector = new SessionCollector();
        using (var client = new TestClient(host, port, autoPong: true))
        {
            await client.SendHelloAsync("PC-Audio-Harness", featuresJson: "[\"pcAudio\",\"futureFeature\"]");
            var ack = await collector.DrainUntilAsync(client, f => f.Type == T_HELLO_ACK, 3000);
            var ackJson = ack != null ? ParseJson(ack.Payload) : null;
            var ackFeatures = StringArray(ackJson, "features", out bool ackFeaturesPresent);
            bool ackOk = ackJson != null && Bool(ackJson, "ok") == true;
            string version = Str(ackJson, "version");
            string virtualMic = Str(ackJson, "virtualMic");
            Check("hello_features_negotiated",
                ack != null && ack.Seq == 0 && ackOk && version == "1.3.0" &&
                ackFeaturesPresent && ackFeatures.SequenceEqual(new[] { "pcAudio" }),
                $"ok={ackOk}, version={version}, features_present={ackFeaturesPresent}, features=[{string.Join(",", ackFeatures)}], virtualMic={virtualMic}, seq={ack?.Seq}");
            if (!ackOk)
            {
                WriteResult("pc_audio_result.json", new { allPassed = false, checks = Checks });
                return 1;
            }

            // ---- включение SPEAKER 1 ----
            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
            var statusOn = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 3000);
            var onJson = statusOn != null ? ParseJson(statusOn.Payload) : null;
            int statusOnIndex = collector.All.Count - 1;
            bool statusOnOk = onJson != null && Bool(onJson, "enabled") == true && !onJson.Value.TryGetProperty("error", out _);
            Check("speaker_on_status", statusOnOk, statusOn == null ? "нет SPEAKER_STATUS" : $"json={Encoding.UTF8.GetString(statusOn.Payload)}");
            bool noAudioBeforeStatus = !collector.All.Take(Math.Max(0, statusOnIndex)).Any(f => f.Type == T_PC_AUDIO);
            Check("status_before_pc_audio", statusOnOk && noAudioBeforeStatus,
                $"PC_AUDIO до STATUS: {!noAudioBeforeStatus}; порядок кадров соблюдён={statusOnOk && noAudioBeforeStatus}");

            // ---- тишина до тона (0.8 с) ----
            await collector.DrainForAsync(client, 800);
            var preToneFrames = collector.PcAudio.ToList();
            bool preToneZeros = preToneFrames.Count >= 20 && preToneFrames.All(f => IsSilent(f.Payload));
            Check("pc_audio_zeros_before_tone", preToneZeros,
                $"кадров={preToneFrames.Count}, все нулевые={preToneFrames.All(f => IsSilent(f.Payload))}, макс. пик={preToneFrames.Select(f => Peak(f.Payload)).DefaultIfEmpty(0).Max():F6}");

            // ---- тон 440 Гц, амплитуда 0.5, 2.0 с в Steam Streaming Speakers ----
            int toneStartIndex = collector.PcAudio.Count;
            double playbackScalar = 1.0;
            double playbackGain = 1.0;
            try
            {
                var toneInfo = TonePlayer.PlayTone(playbackDevice, 440.0, 0.5, 2000);
                playbackScalar = toneInfo.Scalar;
                playbackGain = toneInfo.GainLinear;
            }
            catch (Exception ex)
            {
                Check("tone_playback", false, "не удалось воспроизвести тон: " + ex.Message);
                WriteResult("pc_audio_result.json", new { allPassed = false, checks = Checks });
                return 1;
            }
            await collector.DrainForAsync(client, 1300);
            int toneEndIndex = collector.PcAudio.Count;

            // ---- повторный SPEAKER 1 (идемпотентность) ----
            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
            var statusRepeat = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 2500);
            var repeatJson = statusRepeat != null ? ParseJson(statusRepeat.Payload) : null;
            bool repeatOk = repeatJson != null && Bool(repeatJson, "enabled") == true;
            Check("speaker_repeat_on_status", repeatOk,
                statusRepeat == null ? "нет STATUS" : $"json={Encoding.UTF8.GetString(statusRepeat.Payload)}");
            int frameCountBeforeContinue = collector.PcAudio.Count;
            await collector.DrainForAsync(client, 450);
            int continueFrames = collector.PcAudio.Count - frameCountBeforeContinue;
            Check("pc_audio_continues_after_repeat", continueFrames >= 12,
                $"после повторного SPEAKER 1 получено {continueFrames} кадров PC_AUDIO за 0.45 с");

            // ---- выключение SPEAKER 0 ----
            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 0 });
            var statusOff = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 2500);
            var offJson = statusOff != null ? ParseJson(statusOff.Payload) : null;
            int statusOffIndex = collector.All.Count - 1;
            int pcCountAtOff = collector.PcAudio.Count;
            bool offOk = offJson != null && Bool(offJson, "enabled") == false && !offJson.Value.TryGetProperty("error", out _);
            Check("speaker_off_status", offOk, statusOff == null ? "нет STATUS" : $"json={Encoding.UTF8.GetString(statusOff.Payload)}");
            await collector.DrainForAsync(client, 1000);
            bool audioAfterOff = collector.All.Skip(statusOffIndex + 1).Any(f => f.Type == T_PC_AUDIO);
            Check("no_pc_audio_after_off_status", offOk && !audioAfterOff,
                $"PC_AUDIO после STATUS false: {audioAfterOff}; кадров после выключения: {collector.All.Skip(statusOffIndex + 1).Count(f => f.Type == T_PC_AUDIO)}");

            // ---- повторное включение и выключение ----
            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
            var statusOn2 = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 3000);
            var on2Json = statusOn2 != null ? ParseJson(statusOn2.Payload) : null;
            bool on2Ok = on2Json != null && Bool(on2Json, "enabled") == true;
            int on2Index = collector.All.Count - 1;
            int pcCountAtOn2 = collector.PcAudio.Count;
            await collector.DrainForAsync(client, 700);
            int framesOn2 = collector.All.Skip(on2Index + 1).Count(f => f.Type == T_PC_AUDIO);
            Check("speaker_re_enable", on2Ok && framesOn2 >= 20,
                $"STATUS={(statusOn2 != null ? Encoding.UTF8.GetString(statusOn2.Payload) : "нет")}, PC_AUDIO за 0.7 с={framesOn2}");

            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 0 });
            var statusOff2 = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 2500);
            var off2Json = statusOff2 != null ? ParseJson(statusOff2.Payload) : null;
            int off2Index = collector.All.Count - 1;
            await collector.DrainForAsync(client, 700);
            bool off2Ok = off2Json != null && Bool(off2Json, "enabled") == false && !collector.All.Skip(off2Index + 1).Any(f => f.Type == T_PC_AUDIO);
            Check("speaker_off_again", off2Ok,
                statusOff2 == null ? "нет STATUS" : $"json={Encoding.UTF8.GetString(statusOff2.Payload)}, PC_AUDIO после={collector.All.Skip(off2Index + 1).Count(f => f.Type == T_PC_AUDIO)}");

            bool aliveBeforeBye = !client.Closed;
            await client.SendByeAsync();
            bool closedBye = await client.WaitForCloseAsync(2000);
            Check("session_alive_over_6s_and_bye", aliveBeforeBye && closedBye,
                $"сессия жива перед BYE={aliveBeforeBye} (PING/PONG работали > 6 с), закрыта после BYE={closedBye}");

            // ---------- анализ PC_AUDIO ----------
            var pcFrames = collector.PcAudio;
            var peaks = pcFrames.Select(f => Peak(f.Payload)).ToList();
            int toneFirst = peaks.FindIndex(p => p > 0.05);
            int toneLast = peaks.FindLastIndex(p => p > 0.05);
            int toneFrames = toneFirst >= 0 && toneLast >= toneFirst ? toneLast - toneFirst + 1 : 0;
            int steadyFrom = toneFirst >= 0 ? toneFirst + 12 : 0;
            int steadyTo = toneLast >= 0 ? toneLast - 12 : -1;
            var dropoutIndices = new List<int>();
            var startupDropouts = new List<int>();
            if (toneFrames > 0)
            {
                for (int i = toneFirst; i <= toneLast; i++)
                {
                    if (peaks[i] <= 0.01)
                    {
                        if (i < steadyFrom)
                            startupDropouts.Add(i);
                        else if (i <= steadyTo)
                            dropoutIndices.Add(i);
                    }
                }
            }
            int dropouts = dropoutIndices.Count;
            SegmentStats steady = steadyFrom <= steadyTo
                ? AnalyzePcm(pcFrames, steadyFrom, steadyTo, 48000)
                : new SegmentStats(0, 0, 0, 0, 0, 0, 0);

            // Loopback захватывает звук с учётом громкости render-endpoint (линейное усиление = 10^(dB/20)):
            // ожидаемая амплитуда = отправленная (0.5) × усиление устройства.
            double expectedPeak = 0.5 * playbackGain;
            double expectedRms = 0.353553 * playbackGain;
            double normalizedPeak = playbackGain > 0.01 ? steady.Peak / playbackGain : 0;
            double normalizedRms = playbackGain > 0.01 ? steady.Rms / playbackGain : 0;

            int pcBeforeToneFrames = toneFirst;
            bool beforeSilent = pcBeforeToneFrames >= 15 && peaks.Take(Math.Max(0, toneFirst - 2)).All(p => p < 0.002);
            int afterSilentStart = toneLast + 40;
            int afterSilentEnd = Math.Min(pcFrames.Count - 1, pcCountAtOff - 1);
            int afterCount = Math.Max(0, afterSilentEnd - afterSilentStart + 1);
            bool afterSilent = afterCount >= 15 && Enumerable.Range(afterSilentStart, afterCount).All(i => peaks[i] < 0.002);

            // непрерывность/темп 20 мс (интервалы только внутри фаз активной передачи, без паузы между выключением и повторным включением)
            var intervals = new List<double>();
            void AddIntervals(int from, int to)
            {
                for (int i = from + 1; i <= to && i < pcFrames.Count; i++)
                    intervals.Add(pcFrames[i].Tick - pcFrames[i - 1].Tick);
            }
            AddIntervals(0, pcCountAtOff - 1);
            AddIntervals(pcCountAtOn2, pcFrames.Count - 1);
            double avgInterval = intervals.Count > 0 ? intervals.Average() : 0;
            double maxInterval = intervals.Count > 0 ? intervals.Max() : 0;
            int bigGaps = intervals.Count(v => v > 0.05);
            double duration = intervals.Sum();
            double measuredRate = duration > 0 ? intervals.Count / duration : 0;
            bool allFrames1920 = pcFrames.All(f => f.Payload.Length == 1920);
            bool cadenceOk = intervals.Count > 100 && avgInterval >= 0.0185 && avgInterval <= 0.0215 && maxInterval <= 0.12 && bigGaps <= 3;

            foreach (var gap in collector.PcAudioGaps.Take(12))
                Log("PC_AUDIO gap: " + JsonSerializer.Serialize(gap));
            if (dropoutIndices.Count > 0)
                Log("Tone dropout frames: " + string.Join(",", dropoutIndices));

            Check("pc_audio_frames_1920", pcFrames.Count > 100 && allFrames1920, $"кадров={pcFrames.Count}, все по 1920 байт={allFrames1920}");
            Check("tone_440_detected", toneFrames >= 70 && toneFrames <= 135 && dropouts <= 1,
                $"кадров тона={toneFrames} (ожидается ~100), выпадений в устойчивой части тона={dropouts}, стартовых переходных кадров={startupDropouts.Count}, первый={toneFirst}, последний={toneLast}");
            Check("tone_440_amplitude_rms_freq",
                steady.Count > 0 &&
                Math.Abs(steady.Rms - expectedRms) <= expectedRms * 0.15 && Math.Abs(steady.Peak - expectedPeak) <= expectedPeak * 0.15 &&
                normalizedRms >= 0.30 && normalizedRms <= 0.42 && normalizedPeak >= 0.42 && normalizedPeak <= 0.60 &&
                Math.Abs(steady.Freq - 440.0) <= 8.0 && steady.AmpExpected >= 0.35 * playbackGain && steady.AmpOff1 < 0.05 && steady.AmpOff2 < 0.05,
                $"громкость устройства: scalar={playbackScalar:F3}, усиление={playbackGain:F3}; RMS={steady.Rms:F4} (ожидается ~{expectedRms:F4}), пик={steady.Peak:F4} (ожидается ~{expectedPeak:F4}), нормализовано: RMS={normalizedRms:F4}, пик={normalizedPeak:F4}; частота={steady.Freq:F1} Гц, Гёрцель 440={steady.AmpExpected:F4}, 660={steady.AmpOff1:F4}, 1000={steady.AmpOff2:F4}, отсчётов={steady.Count}");
            Check("silence_before_tone", beforeSilent, $"кадров до тона={pcBeforeToneFrames}, все нулевые={beforeSilent}");
            Check("silence_after_tone", afterSilent, $"окно тишины={afterCount} кадров [{afterSilentStart}..{afterSilentEnd}], макс. пик={Enumerable.Range(Math.Max(0, afterSilentStart), Math.Max(0, afterCount)).Where(i => i < peaks.Count).Select(i => peaks[i]).DefaultIfEmpty(0).Max():F6}");
            Check("pc_audio_cadence_20ms", cadenceOk, $"средний интервал={avgInterval * 1000:F2} мс, частота={measuredRate:F2} кадр/с, макс. интервал={maxInterval * 1000:F1} мс, пауз >50 мс={bigGaps}");

            // ---- PING/PONG во время активного PC_AUDIO ----
            var pingTicks = collector.PingTicks;
            var pingGaps = new List<double>();
            for (int i = 1; i < pingTicks.Count; i++)
                pingGaps.Add(pingTicks[i] - pingTicks[i - 1]);
            bool pingsOk = pingTicks.Count >= 2 && pingGaps.All(g => g >= 1.6 && g <= 2.6);
            bool audioAfterPing = pingTicks.Count > 0 && pcFrames.Any(f => f.Tick > pingTicks[0] + 0.1);
            bool audioBeforeFirstPing = pingTicks.Count > 0 && pcFrames.Any(f => f.Tick < pingTicks[0] - 0.1);
            Check("ping_pong_during_pc_audio", pingsOk && audioAfterPing && audioBeforeFirstPing,
                $"PING получено {pingTicks.Count}, интервалы=[{string.Join(", ", pingGaps.Select(g => g.ToString("F2", CultureInfo.InvariantCulture)))}] с, PC_AUDIO до/после первого PING={audioBeforeFirstPing}/{audioAfterPing}");

            // ---- монотонный Seq сервера (PING/PC_AUDIO/SPEAKER_STATUS) ----
            var serverFrames = collector.All.SkipWhile(f => f.Type == T_HELLO_ACK).ToList();
            bool seqOk = serverFrames.Count > 10;
            uint expectedSeq = 0;
            foreach (var f in serverFrames)
            {
                if (f.Seq != expectedSeq)
                {
                    seqOk = false;
                    break;
                }
                expectedSeq++;
            }
            Check("server_seq_unified", seqOk, $"кадров после HELLO_ACK={serverFrames.Count}, ожидался Seq 0..{serverFrames.Count - 1} по порядку; ок={seqOk}");

            SaveWav(Path.Combine(_outDir, "pc_audio_received.wav"), pcFrames.SelectMany(f => f.Payload).ToArray(), 48000);

            // ---- старый клиент без features ----
            using (var legacy = new TestClient(host, port, autoPong: true))
            {
                await legacy.SendHelloAsync("Legacy-Phone", featuresJson: null);
                var (legacyAck, legacyBefore) = await WaitForTypeAsync(legacy, T_HELLO_ACK, 3000);
                var legacyJson = legacyAck != null ? ParseJson(legacyAck.Payload) : null;
                bool legacyAckOk = legacyJson != null && Bool(legacyJson, "ok") == true && Str(legacyJson, "version") == "1.3.0" &&
                                   !legacyJson.Value.TryGetProperty("features", out _);
                Check("legacy_client_ack_without_features", legacyAckOk,
                    legacyAck == null ? "нет ACK" : $"json={Encoding.UTF8.GetString(legacyAck.Payload)}");

                var legacyFrames = new List<ReceivedFrame>();
                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 2300)
                {
                    var f = await legacy.ReadAsync((int)(2300 - sw.ElapsedMilliseconds));
                    if (f == null) break;
                    legacyFrames.Add(f);
                }
                bool noNewFrames = legacyFrames.All(f => f.Type != T_PC_AUDIO && f.Type != T_SPEAKER_STATUS);
                bool gotPing = legacyFrames.Any(f => f.Type == T_PING);
                Check("legacy_client_no_pc_audio_frames", noNewFrames && gotPing,
                    $"типы полученных кадров=[{string.Join(",", legacyFrames.Select(f => f.Type).Distinct())}], PING={gotPing}");

                await legacy.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
                var (legacyErr, _) = await WaitForTypeAsync(legacy, T_ERROR, 2500);
                var legacyErrJson = legacyErr != null ? ParseJson(legacyErr.Payload) : null;
                bool legacyClosed = await legacy.WaitForCloseAsync(2000);
                bool legacyRejected = legacyErrJson != null && Str(legacyErrJson, "error") == "unsupported_feature" && !string.IsNullOrEmpty(Str(legacyErrJson, "message")) && legacyClosed;
                Check("legacy_client_speaker_rejected", legacyRejected,
                    legacyErr == null ? "нет ERROR" : $"error={Str(legacyErrJson, "error")}, message={Str(legacyErrJson, "message")}, closed={legacyClosed}");
            }

            // ---- features без pcAudio (неизвестная возможность) ----
            using (var other = new TestClient(host, port, autoPong: true))
            {
                await other.SendHelloAsync("Other-Features", featuresJson: "[\"futureFeature\"]");
                var (oack, _) = await WaitForTypeAsync(other, T_HELLO_ACK, 3000);
                var ojson = oack != null ? ParseJson(oack.Payload) : null;
                var ofeatures = StringArray(ojson, "features", out bool opresent);
                bool oackOk = ojson != null && Bool(ojson, "ok") == true && opresent && ofeatures.Count == 0;
                await other.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
                var (oerr, _) = await WaitForTypeAsync(other, T_ERROR, 2500);
                var oerrJson = oerr != null ? ParseJson(oerr.Payload) : null;
                bool oclosed = await other.WaitForCloseAsync(2000);
                Check("unknown_features_no_pc_audio_and_speaker_rejected",
                    oackOk && oerrJson != null && Str(oerrJson, "error") == "unsupported_feature" && oclosed,
                    $"ACK features present={opresent} [{string.Join(",", ofeatures)}], ERROR={Str(oerrJson, "error")}, closed={oclosed}");
            }

            // ---- features неверного типа → bad_hello ----
            using (var bad = new TestClient(host, port, autoPong: true))
            {
                await bad.SendHelloAsync("Bad-Features", featuresJson: "\"pcAudio\"");
                var (berr, _) = await WaitForTypeAsync(bad, T_ERROR, 3000);
                var berrJson = berr != null ? ParseJson(berr.Payload) : null;
                bool bclosed = await bad.WaitForCloseAsync(2000);
                Check("invalid_features_type_bad_hello",
                    berrJson != null && Str(berrJson, "error") == "bad_hello" && bclosed,
                    berr == null ? "нет ERROR" : $"error={Str(berrJson, "error")}, message={Str(berrJson, "message")}, closed={bclosed}");
            }

            // ---- SPEAKER с неверным payload при согласованном pcAudio → protocol_error ----
            using (var bad2 = new TestClient(host, port, autoPong: true))
            {
                await bad2.SendHelloAsync("Bad-Speaker", featuresJson: "[\"pcAudio\"]");
                var (a2, _) = await WaitForTypeAsync(bad2, T_HELLO_ACK, 3000);
                var a2Json = a2 != null ? ParseJson(a2.Payload) : null;
                bool a2Ok = a2Json != null && Bool(a2Json, "ok") == true;
                await bad2.SendSequencedAsync(T_SPEAKER, new byte[] { 0, 1 }); // 2 байта вместо 1
                var (e2, _) = await WaitForTypeAsync(bad2, T_ERROR, 2500);
                var e2Json = e2 != null ? ParseJson(e2.Payload) : null;
                bool c2 = await bad2.WaitForCloseAsync(2000);
                Check("bad_speaker_payload_protocol_error",
                    a2Ok && e2Json != null && Str(e2Json, "error") == "protocol_error" && c2,
                    e2 == null ? "нет ERROR" : $"error={Str(e2Json, "error")}, message={Str(e2Json, "message")}, closed={c2}");
            }

            bool allPassed = Checks.All(c => c.Passed);
            Log($"=== ИТОГ: проверок {Checks.Count}, не пройдено {Checks.Count(c => !c.Passed)} ===");
            WriteResult("pc_audio_result.json", new
            {
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                mode = "pcAudio",
                playbackDevice,
                allPassed,
                checks = Checks,
                measurements = new
                {
                    pcAudioFrames = pcFrames.Count,
                    playbackDeviceVolumeScalar = playbackScalar,
                    playbackDeviceGainLinear = playbackGain,
                    toneFrames,
                    toneFirst,
                    toneLast,
                    dropoutIndices,
                    startupDropouts,
                    pcAudioGaps = collector.PcAudioGaps,
                    steadyTone = steady,
                    normalizedRms,
                    normalizedPeak,
                    avgIntervalMs = avgInterval * 1000,
                    maxIntervalMs = maxInterval * 1000,
                    measuredFramesPerSecond = measuredRate,
                    bigGapsOver50ms = bigGaps,
                    pingCount = pingTicks.Count,
                    pingIntervals = pingGaps,
                    pingTicks,
                    statusOnSeq = statusOn?.Seq,
                    statusOffSeq = statusOff?.Seq,
                },
            });
            return allPassed ? 0 : 1;
        }
    }

    // ============================================================================================ probe

    private static async Task<int> RunProbeAsync(string[] args)
    {
        string wanted = Arg(args, "--device", "Steam Streaming Speakers");
        using var enumerator = new MMDeviceEnumerator();
        MMDevice? target = null;
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        foreach (var d in devices)
        {
            string name = "";
            try { name = d.FriendlyName; } catch { }
            string vol = "";
            try
            {
                var v = d.AudioEndpointVolume;
                vol = $"scalar={v.MasterVolumeLevelScalar:F3}, dB={v.MasterVolumeLevel:F2}, mute={v.Mute}";
            }
            catch (Exception ex) { vol = "vol err " + ex.Message; }
            Console.WriteLine($"RENDER: '{name}' {vol}");
            if (target == null && name.Contains(wanted, StringComparison.OrdinalIgnoreCase))
                target = d;
            else
                try { d.Dispose(); } catch { }
        }
        if (target == null)
        {
            Console.WriteLine("target not found");
            return 1;
        }

        // 1) сырой loopback-захват во время проигрывания тона 440 Гц амплитуды 0.5
        float peakAll = 0f, peakL = 0f, peakR = 0f;
        int totalSamples = 0;
        var capture = new WasapiLoopbackCapture(target);
        Console.WriteLine($"loopback format: {capture.WaveFormat}");
        capture.DataAvailable += (_, e) =>
        {
            for (int off = 0; off + 8 <= e.BytesRecorded; off += 8)
            {
                float l = BinaryPrimitives.ReadSingleLittleEndian(e.Buffer.AsSpan(off, 4));
                float r = BinaryPrimitives.ReadSingleLittleEndian(e.Buffer.AsSpan(off + 4, 4));
                if (Math.Abs(l) > peakL) peakL = Math.Abs(l);
                if (Math.Abs(r) > peakR) peakR = Math.Abs(r);
                if (Math.Abs(l) > peakAll) peakAll = Math.Abs(l);
                totalSamples++;
            }
        };
        capture.StartRecording();
        await Task.Delay(300);
        var toneTask = Task.Run(() => TonePlayer.PlayTone(wanted, 440.0, 0.5, 2000));
        await Task.Delay(1500);
        peakL = peakR = peakAll = 0;
        await toneTask;
        await Task.Delay(200);
        try { capture.StopRecording(); } catch { }
        Console.WriteLine($"RAW loopback: peakAll={peakAll:F4}, peakL={peakL:F4}, peakR={peakR:F4}, samples={totalSamples}");
        try { capture.Dispose(); } catch { }
        try { target.Dispose(); } catch { }
        return 0;
    }

    // ============================================================================================ error

    private static async Task<int> RunErrorAsync(string[] args)
    {
        InitLog("pc_audio_error_log.txt");
        string host = Arg(args, "--host", "127.0.0.1");
        int port = int.Parse(Arg(args, "--port", "47800"), CultureInfo.InvariantCulture);
        Checks.Clear();
        Log($"PcAudio harness (error): сервер {host}:{port}, ожидается pc_audio_unavailable");

        using var client = new TestClient(host, port, autoPong: true);
        await client.SendHelloAsync("PC-Audio-Error", featuresJson: "[\"pcAudio\"]");
        var (ack, _) = await WaitForTypeAsync(client, T_HELLO_ACK, 3000);
        var ackJson = ack != null ? ParseJson(ack.Payload) : null;
        var features = StringArray(ackJson, "features", out bool featuresPresent);
        Check("error_mode_hello_ack", ackJson != null && Bool(ackJson, "ok") == true && featuresPresent && features.SequenceEqual(new[] { "pcAudio" }),
            ack == null ? "нет ACK" : $"json={Encoding.UTF8.GetString(ack.Payload)}");

        await client.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
        var (status, before) = await WaitForTypeAsync(client, T_SPEAKER_STATUS, 4000);
        var json = status != null ? ParseJson(status.Payload) : null;
        bool statusErrOk = json != null && Bool(json, "enabled") == false && Str(json, "error") == "pc_audio_unavailable" && !string.IsNullOrEmpty(Str(json, "message"));
        bool noAudio = !before.Any(f => f.Type == T_PC_AUDIO);
        Check("pc_audio_unavailable_status", statusErrOk && noAudio,
            status == null ? "нет SPEAKER_STATUS" : $"json={Encoding.UTF8.GetString(status.Payload)}, PC_AUDIO до STATUS={!noAudio}, size={status.Payload.Length}");

        var extra = new List<ReceivedFrame>();
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 700)
        {
            var f = await client.ReadAsync((int)(700 - sw.ElapsedMilliseconds));
            if (f == null) break;
            extra.Add(f);
        }
        Check("no_pc_audio_on_error", extra.All(f => f.Type != T_PC_AUDIO),
            $"кадров PC_AUDIO после ошибки={extra.Count(f => f.Type == T_PC_AUDIO)}");

        // повторный запрос — снова STATUS с ошибкой (не падать, не начинать поток)
        await client.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
        var (status2, _) = await WaitForTypeAsync(client, T_SPEAKER_STATUS, 3000);
        var json2 = status2 != null ? ParseJson(status2.Payload) : null;
        Check("pc_audio_unavailable_retry",
            json2 != null && Bool(json2, "enabled") == false && Str(json2, "error") == "pc_audio_unavailable",
            status2 == null ? "нет STATUS" : $"json={Encoding.UTF8.GetString(status2.Payload)}");

        // SPEAKER 0 после ошибки → STATUS enabled:false (без error)
        await client.SendSequencedAsync(T_SPEAKER, new byte[] { 0 });
        var (status3, _) = await WaitForTypeAsync(client, T_SPEAKER_STATUS, 3000);
        var json3 = status3 != null ? ParseJson(status3.Payload) : null;
        Check("speaker_off_after_error",
            json3 != null && Bool(json3, "enabled") == false && !json3.Value.TryGetProperty("error", out _),
            status3 == null ? "нет STATUS" : $"json={Encoding.UTF8.GetString(status3.Payload)}");

        await client.SendByeAsync();
        bool closed = await client.WaitForCloseAsync(2000);
        Check("session_closed_by_bye", closed, $"closed={closed}");

        bool allPassed = Checks.All(c => c.Passed);
        Log($"=== ИТОГ: проверок {Checks.Count}, не пройдено {Checks.Count(c => !c.Passed)} ===");
        WriteResult("pc_audio_error_result.json", new
        {
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            mode = "pcAudioError",
            allPassed,
            checks = Checks,
        });
        return allPassed ? 0 : 1;
    }

    // ============================================================================================ panelClient

    private static async Task<int> RunPanelClientAsync(string[] args)
    {
        string host = Arg(args, "--host", "127.0.0.1");
        int port = int.Parse(Arg(args, "--port", "47800"), CultureInfo.InvariantCulture);
        double holdSeconds = double.Parse(Arg(args, "--hold", "20"), CultureInfo.InvariantCulture);
        string sendSpec = Arg(args, "--send", "");
        string label = Arg(args, "--label", "panel");
        bool legacy = args.Contains("--legacy");
        string resultFile = Arg(args, "--result", "pc_audio_panel_client.json");
        string logFile = Arg(args, "--log", "pc_audio_panel_client.log");
        string outDir = Arg(args, "--out", _outDir);
        Directory.CreateDirectory(outDir);

        var schedule = new List<(double Time, bool Value)>();
        foreach (string part in sendSpec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] kv = part.Split(':');
            schedule.Add((double.Parse(kv[0], CultureInfo.InvariantCulture), kv[1] == "1"));
        }
        schedule.Sort((a, b) => a.Time.CompareTo(b.Time));

        var logPath = Path.Combine(outDir, logFile);
        File.WriteAllText(logPath, string.Empty, new UTF8Encoding(false));
        void Live(string line)
        {
            string text = $"{DateTime.Now:HH:mm:ss.fff} {line}";
            File.AppendAllText(logPath, text + Environment.NewLine, new UTF8Encoding(false));
            Console.WriteLine(text);
        }

        using var client = new TestClient(host, port, autoPong: true);
        await client.SendHelloAsync(legacy ? "Legacy-Panel" : "Panel-Client", featuresJson: legacy ? null : "[\"pcAudio\"]");
        var (ack, _) = await WaitForTypeAsync(client, T_HELLO_ACK, 3000);
        var ackJson = ack != null ? ParseJson(ack.Payload) : null;
        var features = StringArray(ackJson, "features", out bool featuresPresent);
        bool ackOk = legacy
            ? (ackJson != null && Bool(ackJson, "ok") == true && !featuresPresent)
            : (ackJson != null && Bool(ackJson, "ok") == true && featuresPresent && features.Contains("pcAudio"));
        Live($"HELLO_ACK ok={ackOk} legacy={legacy} features=[{string.Join(",", features)}]");
        if (!ackOk)
        {
            File.WriteAllText(Path.Combine(outDir, resultFile), JsonSerializer.Serialize(new { ok = false, error = "no pcAudio" }), new UTF8Encoding(false));
            return 1;
        }

        var statuses = new List<object>();
        var sends = new List<object>();
        int pcAudioCount = 0;
        int pingCount = 0;
        double lastPcAudioTick = 0;
        int nextSend = 0;
        var clock = Stopwatch.StartNew();
        Live($"START hold={holdSeconds} schedule={sendSpec}");

        while (clock.Elapsed.TotalSeconds < holdSeconds)
        {
            while (nextSend < schedule.Count && clock.Elapsed.TotalSeconds >= schedule[nextSend].Time)
            {
                bool value = schedule[nextSend].Value;
                await client.SendSequencedAsync(T_SPEAKER, new[] { value ? (byte)1 : (byte)0 });
                sends.Add(new { tick = clock.Elapsed.TotalSeconds, value });
                Live($"SENT SPEAKER {(value ? 1 : 0)} tick={clock.Elapsed.TotalSeconds:F2} pcAudioBefore={pcAudioCount}");
                nextSend++;
            }

            int waitMs = 40;
            if (nextSend < schedule.Count)
            {
                double remain = schedule[nextSend].Time - clock.Elapsed.TotalSeconds;
                waitMs = (int)Math.Clamp(remain * 1000, 5, 40);
            }
            var frame = await client.ReadAsync(waitMs);
            if (frame == null)
            {
                if (client.Closed)
                    break;
                continue;
            }
            switch (frame.Type)
            {
                case T_PC_AUDIO:
                    pcAudioCount++;
                    lastPcAudioTick = frame.Tick;
                    break;
                case T_PING:
                    pingCount++;
                    break;
                case T_SPEAKER_STATUS:
                    var json = ParseJson(frame.Payload);
                    bool? enabled = Bool(json, "enabled");
                    string err = Str(json, "error");
                    statuses.Add(new { tick = frame.Tick, enabled, error = string.IsNullOrEmpty(err) ? null : err, pcAudioCount, seq = frame.Seq });
                    Live($"STATUS enabled={enabled?.ToString() ?? "?"} error={(string.IsNullOrEmpty(err) ? "-" : err)} pcAudioCount={pcAudioCount} seq={frame.Seq} tick={frame.Tick:F2}");
                    break;
            }
        }

        bool aliveAtEnd = !client.Closed;
        await client.SendByeAsync();
        bool closedAfterBye = await client.WaitForCloseAsync(2000);
        Live($"END pcAudioCount={pcAudioCount} pings={pingCount} alive={aliveAtEnd} closedBye={closedAfterBye}");

        var result = new
        {
            label,
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            statuses,
            sends,
            pcAudioTotal = pcAudioCount,
            pingCount,
            lastPcAudioTick,
            aliveAtEnd,
            closedAfterBye,
        };
        File.WriteAllText(Path.Combine(outDir, resultFile),
            JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
            new UTF8Encoding(false));
        return aliveAtEnd && closedAfterBye ? 0 : 1;
    }

    // ============================================================================================ noFeedback

    private static async Task<int> RunNoFeedbackAsync(string[] args)
    {
        string host = Arg(args, "--host", "127.0.0.1");
        int port = int.Parse(Arg(args, "--port", "47800"), CultureInfo.InvariantCulture);
        string resultFile = Arg(args, "--result", "pc_audio_no_feedback_result.json");
        string wavFile = Arg(args, "--wav", "pc_audio_no_feedback_received.wav");
        _logPath = Path.Combine(_outDir, Arg(args, "--log", "pc_audio_no_feedback_log.txt"));
        File.WriteAllText(_logPath, string.Empty, new UTF8Encoding(false));
        Checks.Clear();

        string forceDefault = Arg(args, "--force-default-before-speaker", string.Empty);
        int toneDurationMs = int.Parse(Arg(args, "--duration-ms", "2500"), CultureInfo.InvariantCulture);
        try
        {
            string defaultInitial = DefaultPlayback.GetName();
            Log($"No-feedback harness: сервер {host}:{port}, default playback до теста «{defaultInitial}», forceDefaultBeforeSpeaker='{forceDefault}'");
            if (forceDefault.Length > 0)
            {
                bool setOk = DefaultPlayback.SetByMatch(forceDefault, out string afterForce, out string setError);
                Log($"Принудительно установлен default playback по '{forceDefault}': ok={setOk}, сейчас «{afterForce}»{(setError.Length > 0 ? ", ошибка=" + setError : string.Empty)}");
                Check("forced_default_set", setOk && DefaultPlayback.IsVirtualMicName(afterForce), $"default=«{afterForce}»");
            }
            else
            {
                Check("default_before_is_physical", !DefaultPlayback.IsVirtualMicName(defaultInitial), $"default=«{defaultInitial}»");
            }

            var collector = new SessionCollector();
            using var client = new TestClient(host, port, autoPong: true);
            await client.SendHelloAsync("NoFeedback-Harness", featuresJson: "[\"pcAudio\"]");
            var ack = await collector.DrainUntilAsync(client, f => f.Type == T_HELLO_ACK, 3000);
            var ackJson = ack != null ? ParseJson(ack.Payload) : null;
            bool ackOk = ackJson != null && Bool(ackJson, "ok") == true;
            var ackFeatures = StringArray(ackJson, "features", out bool featuresPresent);
            Check("hello_ack_pc_audio", ackOk && featuresPresent && ackFeatures.SequenceEqual(new[] { "pcAudio" }),
                $"ok={ackOk}, features_present={featuresPresent}, features=[{string.Join(",", ackFeatures)}], version={Str(ackJson, "version")}");
            if (!ackOk)
            {
                WriteResult(resultFile, new { allPassed = false, checks = Checks });
                return 1;
            }

            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 1 });
            var statusOn = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 3000);
            bool statusOnOk = statusOn != null && Bool(ParseJson(statusOn.Payload), "enabled") == true;
            Check("speaker_enabled_status", statusOnOk, statusOn == null ? "нет SPEAKER_STATUS" : $"json={Encoding.UTF8.GetString(statusOn.Payload)}");
            await collector.DrainForAsync(client, 300);
            string defaultAfterEnable = DefaultPlayback.GetName();
            Check("default_after_pc_audio_enable_is_physical", !DefaultPlayback.IsVirtualMicName(defaultAfterEnable), $"default=«{defaultAfterEnable}»");

            await client.SendSequencedAsync(T_STATE, new byte[] { 1 });
            int toneFrames = Math.Max(1, (int)Math.Round(toneDurationMs / 20.0));
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < toneFrames; i++)
            {
                await client.SendSequencedAsync(T_AUDIO, GenerateToneFrame(440.0, 0.5, i));
                int wait = (int)((i + 1) * 20) - (int)sw.ElapsedMilliseconds;
                if (wait > 0)
                    await Task.Delay(wait);
            }
            await client.SendSequencedAsync(T_STATE, new byte[] { 0 });
            await collector.DrainForAsync(client, 800);

            int pcFrames = collector.PcAudio.Count;
            int expectedMin = Math.Max(20, (int)(toneDurationMs / 20.0 * 0.7));
            Check("pc_audio_stream_received", pcFrames >= expectedMin, $"кадров PC_AUDIO={pcFrames} (ожидается >= {expectedMin})");

            float maxPeak = 0;
            foreach (var f in collector.PcAudio)
            {
                float p = Peak(f.Payload);
                if (p > maxPeak) maxPeak = p;
            }
            var stats = AnalyzePcm(collector.PcAudio, 0, collector.PcAudio.Count - 1, 48000);
            Check("no_440_feedback_tone", maxPeak <= 0.002f && stats.AmpExpected <= 0.002 && stats.Rms <= 0.001,
                $"peak={maxPeak:F6}, RMS={stats.Rms:F6}, Гёрцель 440={stats.AmpExpected:F6}, 660={stats.AmpOff1:F6}, 1000={stats.AmpOff2:F6}, отсчётов={stats.Count}");

            using (var ms = new MemoryStream())
            {
                foreach (var f in collector.PcAudio)
                    ms.Write(f.Payload, 0, f.Payload.Length);
                SaveWav(Path.Combine(_outDir, wavFile), ms.ToArray(), 48000);
            }

            await client.SendSequencedAsync(T_SPEAKER, new byte[] { 0 });
            var statusOff = await collector.DrainUntilAsync(client, f => f.Type == T_SPEAKER_STATUS, 2500);
            bool offOk = statusOff != null && Bool(ParseJson(statusOff.Payload), "enabled") == false;
            Check("speaker_disabled_status", offOk, statusOff == null ? "нет SPEAKER_STATUS" : $"json={Encoding.UTF8.GetString(statusOff.Payload)}");
            await client.SendByeAsync();
            await client.WaitForCloseAsync(1500);

            string defaultAfterTest = DefaultPlayback.GetName();
            Check("default_after_test_is_physical", !DefaultPlayback.IsVirtualMicName(defaultAfterTest), $"default=«{defaultAfterTest}»");

            bool allPassed = Checks.All(c => c.Passed);
            Log($"=== ИТОГ: проверок {Checks.Count}, пройдено {Checks.Count(c => c.Passed)}, allPassed={allPassed} ===");
            var result = new
            {
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                server = $"{host}:{port}",
                forceDefaultBeforeSpeaker = forceDefault,
                defaultBefore = defaultInitial,
                defaultAfterEnable,
                defaultAfterTest,
                toneFramesSent = toneFrames,
                toneDurationMs,
                pcAudioFrames = pcFrames,
                measurements = new { maxPeak, stats },
                checks = Checks,
                allPassed,
            };
            WriteResult(resultFile, result);
            return allPassed ? 0 : 1;
        }
        catch (Exception ex)
        {
            Log("ИСКЛЮЧЕНИЕ: " + ex);
            WriteResult(resultFile, new { allPassed = false, exception = ex.ToString(), checks = Checks });
            return 2;
        }
    }

    private static int RunSetDefault(string[] args)
    {
        string match = Arg(args, "--match", "Unitra Virtual Audio Cable");
        string before = DefaultPlayback.GetName();
        bool ok = DefaultPlayback.SetByMatch(match, out string after, out string error);
        Console.WriteLine($"default before: {before}");
        Console.WriteLine($"default after set '{match}': {after} (ok={ok}{(error.Length > 0 ? ", error=" + error : string.Empty)})");
        return ok ? 0 : 1;
    }

    private static int RunGetDefault()
    {
        Console.WriteLine("default playback: " + DefaultPlayback.GetName());
        return 0;
    }

    private static byte[] GenerateToneFrame(double frequency, double amplitude, int frameIndex)
    {
        const int sampleRate = 48000;
        const int frameSamples = 960;
        var frame = new byte[frameSamples * 2];
        double twoPi = 2.0 * Math.PI * frequency / sampleRate;
        for (int i = 0; i < frameSamples; i++)
        {
            long n = (long)frameIndex * frameSamples + i;
            short sample = (short)Math.Round(amplitude * short.MaxValue * Math.Sin(twoPi * n));
            BinaryPrimitives.WriteInt16LittleEndian(frame.AsSpan(i * 2, 2), sample);
        }
        return frame;
    }

    // ============================================================================================ helpers

    private static async Task<(ReceivedFrame? Frame, List<ReceivedFrame> Skipped)> WaitForTypeAsync(TestClient client, byte type, int timeoutMs)
    {
        var skipped = new List<ReceivedFrame>();
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            int remaining = (int)Math.Max(1, timeoutMs - sw.ElapsedMilliseconds);
            var frame = await client.ReadAsync(remaining);
            if (frame == null)
                return (null, skipped);
            if (frame.Type == type)
                return (frame, skipped);
            skipped.Add(frame);
        }
        return (null, skipped);
    }

    private static bool IsSilent(byte[] pcm)
    {
        for (int i = 0; i + 1 < pcm.Length; i += 2)
            if (pcm[i] != 0 || pcm[i + 1] != 0)
                return false;
        return true;
    }

    private static float Peak(byte[] pcm)
    {
        int peak = 0;
        for (int i = 0; i + 1 < pcm.Length; i += 2)
        {
            int s = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i, 2));
            int a = Math.Abs((int)s);
            if (a > peak) peak = a;
        }
        return peak / 32768f;
    }

    private static SegmentStats AnalyzePcm(List<PcAudioFrame> frames, int fromIndex, int toIndex, int sampleRate)
    {
        if (fromIndex < 0 || toIndex >= frames.Count || toIndex < fromIndex)
            return new SegmentStats(0, 0, 0, 0, 0, 0, 0);

        int count = 0;
        double sumSq = 0;
        float peak = 0;
        int rising = 0;
        bool prevNeg = false;
        bool hasPrev = false;
        double re440 = 0, im440 = 0, re660 = 0, im660 = 0, re1000 = 0, im1000 = 0;
        double w440 = 2 * Math.PI * 440.0 / sampleRate;
        double w660 = 2 * Math.PI * 660.0 / sampleRate;
        double w1000 = 2 * Math.PI * 1000.0 / sampleRate;

        for (int fi = fromIndex; fi <= toIndex; fi++)
        {
            byte[] pcm = frames[fi].Payload;
            for (int i = 0; i + 1 < pcm.Length; i += 2)
            {
                float x = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i, 2)) / 32768f;
                float a = Math.Abs(x);
                if (a > peak) peak = a;
                sumSq += (double)x * x;
                if (x < 0f)
                {
                    prevNeg = true;
                    hasPrev = true;
                }
                else if (x > 0f)
                {
                    if (hasPrev && prevNeg)
                        rising++;
                    prevNeg = false;
                    hasPrev = true;
                }
                else
                {
                    hasPrev = true; // ноль не сбрасывает знак предыдущего сэмпла
                }

                re440 += x * Math.Cos(w440 * count);
                im440 += x * Math.Sin(w440 * count);
                re660 += x * Math.Cos(w660 * count);
                im660 += x * Math.Sin(w660 * count);
                re1000 += x * Math.Cos(w1000 * count);
                im1000 += x * Math.Sin(w1000 * count);
                count++;
            }
        }

        if (count == 0)
            return new SegmentStats(0, 0, 0, 0, 0, 0, 0);
        double rms = Math.Sqrt(sumSq / count);
        double freq = rising * (double)sampleRate / count;
        double amp440 = 2.0 * Math.Sqrt(re440 * re440 + im440 * im440) / count;
        double amp660 = 2.0 * Math.Sqrt(re660 * re660 + im660 * im660) / count;
        double amp1000 = 2.0 * Math.Sqrt(re1000 * re1000 + im1000 * im1000) / count;
        return new SegmentStats(rms, peak, freq, amp440, amp660, amp1000, count);
    }

    private static void SaveWav(string path, byte[] pcm16leMono, int sampleRate)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + pcm16leMono.Length);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(pcm16leMono.Length);
        bw.Write(pcm16leMono);
    }

    private sealed record PcAudioFrame(byte[] Payload, double Tick);

    private sealed record CheckResult(string Name, bool Passed, string Details);

    private sealed record SegmentStats(double Rms, float Peak, double Freq, double AmpExpected, double AmpOff1, double AmpOff2, int Count);

    // ============================================================================================ collector

    private sealed class SessionCollector
    {
        public List<ReceivedFrame> All { get; } = new();
        public List<PcAudioFrame> PcAudio { get; } = new();
        public List<double> PingTicks { get; } = new();
        public List<object> PcAudioGaps { get; } = new();
        private double _lastPcAudioTick;

        private void Record(ReceivedFrame f)
        {
            All.Add(f);
            switch (f.Type)
            {
                case T_PC_AUDIO:
                    if (_lastPcAudioTick > 0 && f.Tick - _lastPcAudioTick > 0.04)
                        PcAudioGaps.Add(new { index = PcAudio.Count, tick = f.Tick, gapMs = (f.Tick - _lastPcAudioTick) * 1000.0 });
                    _lastPcAudioTick = f.Tick;
                    PcAudio.Add(new PcAudioFrame(f.Payload, f.Tick));
                    break;
                case T_PING:
                    PingTicks.Add(f.Tick);
                    break;
            }
        }

        public async Task<ReceivedFrame?> DrainUntilAsync(TestClient client, Func<ReceivedFrame, bool> stop, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                int remaining = (int)Math.Max(1, timeoutMs - sw.ElapsedMilliseconds);
                var f = await client.ReadAsync(remaining);
                if (f == null)
                    return null;
                Record(f);
                if (stop(f))
                    return f;
            }
            return null;
        }

        public async Task DrainForAsync(TestClient client, int durationMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < durationMs)
            {
                int remaining = (int)Math.Max(1, durationMs - sw.ElapsedMilliseconds);
                var f = await client.ReadAsync(remaining);
                if (f == null)
                    return;
                Record(f);
            }
        }
    }

    // ============================================================================================ tone player

    private static class TonePlayer
    {
        public static (double Scalar, double GainLinear) PlayTone(string deviceSubstring, double frequency, double amplitude, int durationMs)
        {
            MMDeviceEnumerator? enumerator = null;
            MMDevice? device = null;
            try
            {
                enumerator = new MMDeviceEnumerator();
                var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                try
                {
                    foreach (var d in devices)
                    {
                        string name = string.Empty;
                        try { name = d.FriendlyName ?? string.Empty; } catch { }
                        if (device == null && name.Contains(deviceSubstring, StringComparison.OrdinalIgnoreCase))
                            device = d;
                        else
                            try { d.Dispose(); } catch { }
                    }
                }
                finally
                {
                    (devices as IDisposable)?.Dispose();
                }
                if (device == null)
                    throw new InvalidOperationException($"Устройство воспроизведения «{deviceSubstring}» не найдено");
                string deviceName = device.FriendlyName;
                double volumeScalar = 1.0;
                double gainLinear = 1.0;
                try
                {
                    var epv = device.AudioEndpointVolume;
                    volumeScalar = epv.MasterVolumeLevelScalar;
                    gainLinear = Math.Pow(10.0, epv.MasterVolumeLevel / 20.0);
                }
                catch { }

                var format = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
                var buffered = new BufferedWaveProvider(format)
                {
                    BufferDuration = TimeSpan.FromMilliseconds(500),
                    ReadFully = true,
                    DiscardOnBufferOverflow = true,
                };
                using var output = new WasapiOut(device, AudioClientShareMode.Shared, false, 100);
                output.Init(buffered);
                output.Play();

                int totalFrames = durationMs * 48; // 48 frames per ms at 48 kHz
                const int chunkFrames = 960;       // 20 ms
                var chunkBytes = new byte[chunkFrames * 2 * 4];
                var clock = Stopwatch.StartNew();
                int emitted = 0;
                double nextDueMs = 0;
                while (emitted < totalFrames)
                {
                    int n = Math.Min(chunkFrames, totalFrames - emitted);
                    for (int i = 0; i < n; i++)
                    {
                        double t = (emitted + i) / 48000.0;
                        float v = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * t));
                        BinaryPrimitives.WriteSingleLittleEndian(chunkBytes.AsSpan((i * 2) * 4, 4), v);
                        BinaryPrimitives.WriteSingleLittleEndian(chunkBytes.AsSpan((i * 2 + 1) * 4, 4), v);
                    }
                    buffered.AddSamples(chunkBytes, 0, n * 2 * 4);
                    emitted += n;
                    nextDueMs += n / 48.0;
                    while (clock.Elapsed.TotalMilliseconds < nextDueMs)
                        Thread.Sleep(0);
                }

                // даём буферу доиграть, чтобы loopback получил весь тон, затем тишину
                Thread.Sleep(450);
                try { output.Stop(); } catch { }
                _ = deviceName;
                return (volumeScalar, gainLinear);
            }
            finally
            {
                try { device?.Dispose(); } catch { }
                try { enumerator?.Dispose(); } catch { }
            }
        }
    }

    // ============================================================================================ test client

    private sealed record ReceivedFrame(byte Type, uint Seq, byte[] Payload, double Tick);

    private sealed class TestClient : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly CancellationTokenSource _cts = new();
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private readonly Channel<ReceivedFrame> _frames = Channel.CreateUnbounded<ReceivedFrame>();
        private readonly Task _readerTask;
        private readonly bool _autoPong;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private uint _txSeq = 1;
        private int _closed;

        public bool Closed => Volatile.Read(ref _closed) == 1;

        public TestClient(string host, int port, bool autoPong)
        {
            _autoPong = autoPong;
            _tcp = new TcpClient { NoDelay = true };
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

        private async Task WriteFrameAsync(byte type, uint seq, byte[] payload)
        {
            byte[] bytes = BuildFrame(type, seq, payload);
            await _writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await _stream.WriteAsync(bytes).ConfigureAwait(false);
                await _stream.FlushAsync().ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        public Task SendHelloAsync(string device, string? featuresJson)
        {
            string featuresPart = featuresJson == null ? string.Empty : $",\"features\":{featuresJson}";
            string json = $"{{\"app\":\"MicBridgeHarness\",\"version\":\"1.3.0\",\"device\":\"{device}\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960{featuresPart}}}";
            _txSeq = 1;
            return WriteFrameAsync(T_HELLO, 0, Encoding.UTF8.GetBytes(json));
        }

        public Task SendSequencedAsync(byte type, byte[] payload)
        {
            uint seq = _txSeq++;
            return WriteFrameAsync(type, seq, payload);
        }

        public Task SendByeAsync() => SendSequencedAsync(T_BYE, Array.Empty<byte>());

        private async Task ReaderLoopAsync()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    byte[] header = new byte[12];
                    if (!await ReadExactAsync(header, 12).ConfigureAwait(false))
                        break;
                    if (header[0] != 0x4D || header[1] != 0x42 || header[2] != 1)
                        break;
                    byte type = header[3];
                    uint seq = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4, 4));
                    uint length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8, 4));
                    if (length > 16384)
                        break;
                    byte[] payload = new byte[length];
                    if (length > 0 && !await ReadExactAsync(payload, (int)length).ConfigureAwait(false))
                        break;
                    var frame = new ReceivedFrame(type, seq, payload, _clock.Elapsed.TotalSeconds);
                    _frames.Writer.TryWrite(frame);
                    if (type == T_PING && _autoPong)
                        await WriteFrameAsync(T_PONG, seq, Array.Empty<byte>()).ConfigureAwait(false);
                }
            }
            catch
            {
                // соединение закрыто/ошибка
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
                int n = await _stream.ReadAsync(buffer.AsMemory(offset, count - offset), _cts.Token).ConfigureAwait(false);
                if (n <= 0)
                    return false;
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
                if (await _frames.Reader.WaitToReadAsync(cts.Token).ConfigureAwait(false))
                {
                    if (_frames.Reader.TryRead(out var frame))
                        return frame;
                }
            }
            catch (OperationCanceledException) { }
            return null;
        }

        public async Task<bool> WaitForCloseAsync(int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (Closed)
                    return true;
                await Task.Delay(15).ConfigureAwait(false);
            }
            return Closed;
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { }
            try { _tcp.Close(); } catch { }
            try { _readerTask.Wait(500); } catch { }
            _cts.Dispose();
        }
    }

    private static class DefaultPlayback
    {
        public static string GetName()
        {
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return device.FriendlyName ?? string.Empty;
            }
            catch (Exception ex)
            {
                return "<error: " + ex.Message + ">";
            }
        }

        public static bool IsVirtualMicName(string? name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            string[] tokens = { "Unitra Virtual Audio Cable", "Unitra Speaker", "MicBridge Virtual Speaker", "Steam Streaming Microphone", "CABLE Input" };
            foreach (string token in tokens)
                if (name.Contains(token, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool SetByMatch(string substring, out string resultName, out string error)
        {
            error = string.Empty;
            resultName = string.Empty;
            try
            {
                string? targetId = null;
                string? targetName = null;
                using (var enumerator = new MMDeviceEnumerator())
                {
                    var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                    try
                    {
                        foreach (var d in devices)
                        {
                            try
                            {
                                string name = d.FriendlyName ?? string.Empty;
                                if (targetId == null && name.Contains(substring, StringComparison.OrdinalIgnoreCase))
                                {
                                    targetId = d.ID;
                                    targetName = name;
                                }
                            }
                            finally
                            {
                                try { d.Dispose(); } catch { }
                            }
                        }
                    }
                    finally
                    {
                        (devices as IDisposable)?.Dispose();
                    }
                }
                if (targetId == null)
                {
                    resultName = GetName();
                    error = "render device containing '" + substring + "' not found";
                    return false;
                }
                var policy = (IPolicyConfig)new PolicyConfigClient();
                bool ok = true;
                try
                {
                    for (int role = 0; role <= 2; role++)
                    {
                        int hr = policy.SetDefaultEndpoint(targetId, role);
                        if (hr != 0)
                            ok = false;
                    }
                }
                finally
                {
                    try { Marshal.FinalReleaseComObject(policy); } catch { }
                }
                Thread.Sleep(300);
                resultName = GetName();
                if (!string.Equals(resultName, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    error = "default playback did not change to '" + targetName + "'";
                    return false;
                }
                return ok;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                resultName = GetName();
                return false;
            }
        }

        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        private class PolicyConfigClient
        {
        }

        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string p, out IntPtr f);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, out IntPtr f);
            [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p, IntPtr a, IntPtr b);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, out long a, out long c);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string p, ref long a);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string p, out IntPtr m);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string p, IntPtr m);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, IntPtr k, out IntPtr v);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, IntPtr k, IntPtr v);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string p, int r);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool v);
        }
    }
}
