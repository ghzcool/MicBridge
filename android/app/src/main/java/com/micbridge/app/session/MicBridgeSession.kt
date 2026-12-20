package com.micbridge.app.session

import android.media.AudioFormat
import android.media.AudioRecord
import android.media.MediaRecorder
import android.media.audiofx.AcousticEchoCanceler
import android.media.audiofx.NoiseSuppressor
import android.os.SystemClock
import com.micbridge.app.protocol.FrameHeader
import com.micbridge.app.protocol.Protocol
import com.micbridge.app.protocol.ProtocolErrorKind
import com.micbridge.app.protocol.ProtocolException
import com.micbridge.app.protocol.ResolvedServerError
import com.micbridge.app.protocol.ServerErrorFallback
import com.micbridge.app.protocol.ServerErrorResolver
import org.json.JSONObject
import java.io.DataInputStream
import java.io.EOFException
import java.io.IOException
import java.io.OutputStream
import java.net.ConnectException
import java.net.InetSocketAddress
import java.net.NoRouteToHostException
import java.net.Socket
import java.net.SocketException
import java.net.SocketTimeoutException
import java.net.UnknownHostException
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.log10

/**
 * One MicBridge session: TCP socket, HELLO/HELLO_ACK handshake, reader thread
 * (PING -> PONG, ERROR/BYE/EOF/timeout), AudioRecord capture and STATE/AUDIO sending.
 * All Listener callbacks are invoked from background threads of the session.
 * The session carries structured failures only; user-visible text is localized in the Android layer.
 */
class MicBridgeSession(
    private val host: String,
    private val port: Int,
    private val deviceName: String,
    private val listener: Listener
) {
    interface Listener {
        fun onEstablished(serverName: String, virtualMic: String, pcAudioSupported: Boolean, videoPort: Int)
        fun onClosed(failure: SessionFailure?, isError: Boolean)
        fun onMicStateChanged(active: Boolean)
        fun onLevelChanged(level: Float)
        fun onSpeakerStatus(status: SpeakerStatus)
        fun onPcAudio(frame: ByteArray)
    }

    private val running = AtomicBoolean(false)
    private val teardownStarted = AtomicBoolean(false)
    private val writeLock = Any()
    private val micLock = Any()

    @Volatile
    private var socket: Socket? = null

    @Volatile
    private var output: OutputStream? = null

    @Volatile
    private var handshakeDone = false

    /** Negotiated in HELLO_ACK.features; set before handshakeDone becomes true. */
    @Volatile
    private var pcAudioSupported = false

    /** Negotiated video port from HELLO_ACK (0 = video unavailable). */
    @Volatile
    private var videoPort = 0

    /** Desired microphone state (user intent); guarded by micLock. */
    @Volatile
    private var micActive = false

    /** State actually sent to the server (STATE 1/0); guarded by micLock. */
    private var stateOnWire = false

    /** True when the server may consider PC sound enabled (we sent SPEAKER 1 or status enabled:true). */
    private var speakerEngaged = false

    /** Last SPEAKER intent requested by the UI; used so teardown sends SPEAKER 0 for pending requests too. */
    private var speakerIntent = false

    /** Queue of STATE/SPEAKER commands; sending never happens on the UI thread. */
    private val controlQueue = LinkedBlockingQueue<Runnable>()
    private var controlThread: Thread? = null

    /** Outgoing frame counter; HELLO always uses Seq = 0, then it starts at 1. */
    private var txSeq: Long = 1L

    @Volatile
    private var audioRecord: AudioRecord? = null
    private var aec: AcousticEchoCanceler? = null
    private var noiseSuppressor: NoiseSuppressor? = null

    private var readerThread: Thread? = null
    private var captureThread: Thread? = null
    private var connectThread: Thread? = null

    private var serverName: String = ""
    private var virtualMic: String = ""
    private var lastLevelEmit = 0L

    fun start() {
        if (connectThread != null) return
        controlThread = Thread({ controlLoop() }, "mb-control").apply {
            isDaemon = true
            start()
        }
        connectThread = Thread({ connectLoop() }, "mb-connect").apply {
            isDaemon = true
            start()
        }
    }

    private fun controlLoop() {
        try {
            while (true) {
                val task = controlQueue.take()
                if (task === POISON) break
                try {
                    task.run()
                } catch (_: Exception) {
                }
            }
        } catch (_: InterruptedException) {
            // Thread exits during teardown.
        }
    }

    /** User disconnect (or app moved to background): STATE 0 (if needed), BYE, close socket. */
    fun disconnectByUser() {
        val t = Thread({ teardown(sendBye = true, failure = null, isError = false) }, "mb-disconnect")
        t.isDaemon = true
        t.start()
    }

    /**
     * Microphone on/off (called from the UI thread, performs no network I/O).
     * The intent is applied immediately and the STATE frame is sent by the control thread:
     * STATE 1 before the first AUDIO, STATE 0 on disable and before BYE.
     */
    fun setMicActive(active: Boolean) {
        if (!handshakeDone || !running.get() || teardownStarted.get()) return
        var changed = false
        synchronized(micLock) {
            if (!running.get() || teardownStarted.get() || micActive == active) return
            micActive = active
            changed = true
        }
        if (!changed) return
        controlQueue.offer(Runnable { sendStateOnWire(active) })
        listener.onMicStateChanged(active)
        if (!active) listener.onLevelChanged(0f)
    }

    /** Runs on the control thread: synchronizes STATE sending with AUDIO and teardown. */
    private fun sendStateOnWire(active: Boolean) {
        var failed = false
        synchronized(micLock) {
            if (!running.get() || teardownStarted.get() || !handshakeDone) return
            if (stateOnWire == active) return
            try {
                sendWithNewSeq(Protocol.TYPE_STATE, byteArrayOf(if (active) 1 else 0))
                stateOnWire = active
            } catch (_: Exception) {
                failed = true
            }
        }
        if (failed) failAsync(SessionFailure.SendStateFailed)
    }

    /**
     * Requests PC sound on/off (called from the UI thread, performs no network I/O).
     * Only allowed when the server negotiated pcAudio in HELLO_ACK; SPEAKER uses the shared txSeq
     * and is sent by the control thread so it is ordered with STATE/AUDIO and teardown/BYE.
     */
    fun requestSpeaker(enabled: Boolean) {
        if (!pcAudioSupported || !handshakeDone || !running.get() || teardownStarted.get()) return
        synchronized(micLock) {
            if (!running.get() || teardownStarted.get() || !handshakeDone || !pcAudioSupported) return
            speakerIntent = enabled
        }
        controlQueue.offer(Runnable { sendSpeakerOnWire(enabled) })
    }

    /** Runs on the control thread; shares micLock with STATE/AUDIO and teardown. */
    private fun sendSpeakerOnWire(enabled: Boolean) {
        var failed = false
        synchronized(micLock) {
            if (!running.get() || teardownStarted.get() || !handshakeDone || !pcAudioSupported) return
            try {
                sendWithNewSeq(Protocol.TYPE_SPEAKER, byteArrayOf(if (enabled) 1 else 0))
                speakerEngaged = enabled
                speakerIntent = enabled
            } catch (_: Exception) {
                failed = true
            }
        }
        if (failed) failAsync(SessionFailure.SendSpeakerFailed)
    }

    // ---------------------------------------------------------------- connection

    private fun connectLoop() {
        try {
            val s = Socket()
            socket = s
            try {
                s.tcpNoDelay = true
                s.connect(InetSocketAddress(host, port), Protocol.CONNECT_TIMEOUT_MS)
                s.soTimeout = Protocol.READ_TIMEOUT_MS
            } catch (e: Exception) {
                teardown(sendBye = false, failure = mapConnectError(e), isError = true)
                return
            }
            if (teardownStarted.get()) return

            output = s.getOutputStream()
            val hello = Protocol.buildHelloJson(deviceName).toByteArray(Charsets.UTF_8)
            sendWithSeq(Protocol.TYPE_HELLO, 0L, hello)

            val input = DataInputStream(s.getInputStream())
            val header = readHeader(input)
            val payload = readPayload(input, header.length)

            when (header.type) {
                Protocol.TYPE_HELLO_ACK -> {
                    val json = parseJson(payload)
                    if (json == null) {
                        teardown(sendBye = false, failure = SessionFailure.InvalidServerResponse, isError = true)
                        return
                    }
                    if (!json.optBoolean("ok", false)) {
                        teardown(
                            sendBye = false,
                            failure = SessionFailure.ServerRejected(
                                resolveServerError(json),
                                ServerErrorFallback.REJECTED
                            ),
                            isError = true
                        )
                        return
                    }
                    serverName = json.optString("name", "").trim().ifEmpty { host }
                    virtualMic = json.optString("virtualMic", "").trim()
                    val ackText = String(payload, Charsets.UTF_8).trim()
                    pcAudioSupported = Protocol.FEATURE_PC_AUDIO in Protocol.parseAckFeatures(ackText)
                    videoPort = Protocol.videoPortFromAck(ackText)
                }
                Protocol.TYPE_ERROR -> {
                    teardown(
                        sendBye = false,
                        failure = SessionFailure.ServerRejected(
                            resolveServerErrorFromPayload(payload),
                            ServerErrorFallback.SERVER_ERROR
                        ),
                        isError = true
                    )
                    return
                }
                Protocol.TYPE_BYE -> {
                    teardown(sendBye = false, failure = SessionFailure.ServerClosedDuringHandshake, isError = true)
                    return
                }
                else -> {
                    sendProtocolErrorSafe("unexpected_frame")
                    teardown(sendBye = false, failure = SessionFailure.UnexpectedServerResponse, isError = true)
                    return
                }
            }

            handshakeDone = true
            if (teardownStarted.get()) return

            if (!initAudio()) {
                teardown(sendBye = true, failure = SessionFailure.AudioInitFailed, isError = true)
                return
            }
            if (teardownStarted.get()) {
                releaseAudioQuietly()
                return
            }

            running.set(true)
            if (teardownStarted.get()) {
                running.set(false)
                releaseAudioQuietly()
                return
            }

            val record = audioRecord ?: run {
                teardown(sendBye = true, failure = SessionFailure.AudioInitFailed, isError = true)
                return
            }
            captureThread = Thread({ captureLoop(record) }, "mb-capture").apply {
                isDaemon = true
                start()
            }
            readerThread = Thread({ readLoop(input) }, "mb-reader").apply {
                isDaemon = true
                start()
            }
            listener.onEstablished(serverName, virtualMic, pcAudioSupported, videoPort)
        } catch (e: ProtocolException) {
            sendProtocolErrorSafe(e.kind.wire)
            teardown(
                sendBye = false,
                failure = SessionFailure.Protocol(e.kind, e.value, e.secondValue),
                isError = true
            )
        } catch (_: SocketTimeoutException) {
            teardown(sendBye = false, failure = SessionFailure.HandshakeTimeout, isError = true)
        } catch (_: EOFException) {
            teardown(sendBye = false, failure = SessionFailure.ServerClosedDuringHandshake, isError = true)
        } catch (e: IOException) {
            if (!teardownStarted.get()) {
                teardown(sendBye = false, failure = SessionFailure.NetworkError(e.message), isError = true)
            }
        } catch (e: Exception) {
            if (!teardownStarted.get()) {
                teardown(sendBye = false, failure = SessionFailure.GenericError(e.message), isError = true)
            }
        }
    }

    private fun mapConnectError(e: Exception): SessionFailure = when (e) {
        is SocketTimeoutException -> SessionFailure.ConnectTimeout
        is ConnectException -> SessionFailure.ConnectionRefused
        is NoRouteToHostException -> SessionFailure.NoRoute
        is UnknownHostException -> SessionFailure.UnknownHost(host)
        is SocketException -> SessionFailure.SocketError(e.message)
        else -> SessionFailure.ConnectFailed(e.message)
    }

    // ---------------------------------------------------------------- reading

    private fun readLoop(input: DataInputStream) {
        try {
            while (running.get() && !teardownStarted.get()) {
                val header = readHeader(input)
                val payload = readPayload(input, header.length)
                when (header.type) {
                    Protocol.TYPE_PING -> sendPong(header.seq)
                    Protocol.TYPE_ERROR -> {
                        teardown(
                            sendBye = false,
                            failure = SessionFailure.ServerRejected(
                                resolveServerErrorFromPayload(payload),
                                ServerErrorFallback.SERVER_ERROR
                            ),
                            isError = true
                        )
                        return
                    }
                    Protocol.TYPE_BYE -> {
                        teardown(sendBye = false, failure = SessionFailure.ServerClosed, isError = false)
                        return
                    }
                    Protocol.TYPE_PC_AUDIO -> {
                        // Receiving pcAudio frames without negotiated feature is a protocol error.
                        if (!pcAudioSupported) {
                            throw ProtocolException(
                                ProtocolErrorKind.FEATURE_NOT_NEGOTIATED,
                                header.type.toLong()
                            )
                        }
                        Protocol.validatePcAudioPayload(payload)
                        // The listener only enqueues the frame; PING/PONG in this thread is never blocked.
                        try {
                            listener.onPcAudio(payload)
                        } catch (_: Exception) {
                        }
                    }
                    Protocol.TYPE_SPEAKER_STATUS -> {
                        if (!pcAudioSupported) {
                            throw ProtocolException(
                                ProtocolErrorKind.FEATURE_NOT_NEGOTIATED,
                                header.type.toLong()
                            )
                        }
                        Protocol.validateSpeakerStatusPayload(payload)
                        val json = parseJson(payload)
                            ?: throw ProtocolException(ProtocolErrorKind.BAD_SPEAKER_STATUS, payload.size.toLong())
                        handleSpeakerStatus(json)
                    }
                    Protocol.TYPE_SPEAKER -> {
                        // SPEAKER is Android -> Windows only; ignore if sent by the server.
                    }
                    else -> {
                        // HELLO_ACK/AUDIO/STATE/PONG from the server are not used - ignore.
                    }
                }
            }
        } catch (e: ProtocolException) {
            sendProtocolErrorSafe(e.kind.wire)
            teardown(
                sendBye = false,
                failure = SessionFailure.Protocol(e.kind, e.value, e.secondValue),
                isError = true
            )
        } catch (_: SocketTimeoutException) {
            teardown(sendBye = false, failure = SessionFailure.ReadTimeout, isError = true)
        } catch (_: EOFException) {
            teardown(sendBye = false, failure = SessionFailure.ConnectionLost, isError = true)
        } catch (_: IOException) {
            if (!teardownStarted.get()) {
                teardown(sendBye = false, failure = SessionFailure.ConnectionLost, isError = true)
            }
        } catch (e: Exception) {
            if (!teardownStarted.get()) {
                teardown(sendBye = false, failure = SessionFailure.ConnectionError(e.message), isError = true)
            }
        }
    }

    private fun readHeader(input: DataInputStream): FrameHeader {
        val buf = ByteArray(Protocol.HEADER_SIZE)
        input.readFully(buf)
        return Protocol.parseHeader(buf)
    }

    private fun readPayload(input: DataInputStream, length: Int): ByteArray {
        val payload = ByteArray(length)
        if (length > 0) input.readFully(payload)
        return payload
    }

    private fun sendPong(pingSeq: Long) {
        if (teardownStarted.get()) return
        sendWithSeq(Protocol.TYPE_PONG, pingSeq, EMPTY)
    }

    private fun handleSpeakerStatus(json: JSONObject) {
        val errorRaw = json.optString("error", "").trim()
        val messageRaw = json.optString("message", "")
        val resolved = if (errorRaw.isNotEmpty()) ServerErrorResolver.resolve(errorRaw, messageRaw) else null
        val enabled = resolved == null && json.optBoolean("enabled", false)
        synchronized(micLock) {
            speakerEngaged = enabled
            if (!enabled) speakerIntent = false
        }
        listener.onSpeakerStatus(SpeakerStatus(enabled = enabled, error = resolved))
    }

    // ---------------------------------------------------------------- writing

    private fun sendWithSeq(type: Int, seq: Long, payload: ByteArray) {
        val frame = Protocol.encodeFrame(type, seq, payload)
        synchronized(writeLock) {
            val out = output ?: throw IOException("socket closed")
            out.write(frame)
            out.flush()
        }
    }

    private fun sendWithNewSeq(type: Int, payload: ByteArray) {
        synchronized(writeLock) {
            val out = output ?: throw IOException("socket closed")
            val seq = txSeq
            txSeq = Protocol.nextSeq(txSeq)
            out.write(Protocol.encodeFrame(type, seq, payload))
            out.flush()
        }
    }

    /** Sends a protocol-level ERROR frame; [wireMessage] is a technical ASCII code, not UI text. */
    private fun sendProtocolErrorSafe(wireMessage: String) {
        if (output == null) return
        try {
            val payload = JSONObject()
                .put("error", "protocol_error")
                .put("message", wireMessage)
                .toString()
                .toByteArray(Charsets.UTF_8)
            sendWithNewSeq(Protocol.TYPE_ERROR, payload)
        } catch (_: Exception) {
            // Connection is already unavailable.
        }
    }

    // ---------------------------------------------------------------- audio

    private fun initAudio(): Boolean {
        var record = tryCreateRecord(MediaRecorder.AudioSource.VOICE_COMMUNICATION)
        if (record == null) record = tryCreateRecord(MediaRecorder.AudioSource.MIC)
        if (record == null) return false
        try {
            record.startRecording()
        } catch (_: Exception) {
            try {
                record.release()
            } catch (_: Exception) {
            }
            return false
        }
        if (record.recordingState != AudioRecord.RECORDSTATE_RECORDING) {
            try {
                record.stop()
            } catch (_: Exception) {
            }
            try {
                record.release()
            } catch (_: Exception) {
            }
            return false
        }
        audioRecord = record
        try {
            if (AcousticEchoCanceler.isAvailable()) {
                aec = AcousticEchoCanceler.create(record.audioSessionId)?.also { it.enabled = true }
            }
        } catch (_: Exception) {
        }
        try {
            if (NoiseSuppressor.isAvailable()) {
                noiseSuppressor = NoiseSuppressor.create(record.audioSessionId)?.also { it.enabled = true }
            }
        } catch (_: Exception) {
        }
        return true
    }

    private fun tryCreateRecord(source: Int): AudioRecord? {
        val minBuffer = try {
            AudioRecord.getMinBufferSize(
                Protocol.SAMPLE_RATE,
                AudioFormat.CHANNEL_IN_MONO,
                AudioFormat.ENCODING_PCM_16BIT
            )
        } catch (_: Exception) {
            AudioRecord.ERROR
        }
        if (minBuffer <= 0) return null
        val bufferSize = maxOf(minBuffer, Protocol.AUDIO_FRAME_BYTES * 4)
        val record = try {
            AudioRecord.Builder()
                .setAudioSource(source)
                .setAudioFormat(
                    AudioFormat.Builder()
                        .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                        .setSampleRate(Protocol.SAMPLE_RATE)
                        .setChannelMask(AudioFormat.CHANNEL_IN_MONO)
                        .build()
                )
                .setBufferSizeInBytes(bufferSize)
                .build()
        } catch (_: Exception) {
            null
        } ?: return null
        if (record.state != AudioRecord.STATE_INITIALIZED) {
            try {
                record.release()
            } catch (_: Exception) {
            }
            return null
        }
        return record
    }

    private fun captureLoop(record: AudioRecord) {
        val frame = ByteArray(Protocol.AUDIO_FRAME_BYTES)
        var offset = 0
        try {
            while (running.get() && !teardownStarted.get()) {
                val need = Protocol.AUDIO_FRAME_BYTES - offset
                val read = try {
                    record.read(frame, offset, need, AudioRecord.READ_BLOCKING)
                } catch (_: Exception) {
                    if (!running.get()) break
                    failAsync(SessionFailure.MicReadFailed(null))
                    break
                }
                if (read < 0) {
                    if (running.get()) failAsync(SessionFailure.MicReadFailed(read))
                    break
                }
                offset += read
                if (offset < Protocol.AUDIO_FRAME_BYTES) continue
                offset = 0

                var active = false
                var writeFailed = false
                synchronized(micLock) {
                    // AUDIO is sent only after STATE 1 and before STATE 0.
                    if (micActive && stateOnWire && running.get() && !teardownStarted.get()) {
                        active = true
                        try {
                            sendWithNewSeq(Protocol.TYPE_AUDIO, frame)
                        } catch (_: Exception) {
                            writeFailed = true
                        }
                    }
                }
                if (writeFailed) {
                    failAsync(SessionFailure.SendAudioFailed)
                    break
                }
                if (active) {
                    val now = SystemClock.elapsedRealtime()
                    if (now - lastLevelEmit >= LEVEL_INTERVAL_MS) {
                        lastLevelEmit = now
                        listener.onLevelChanged(computeLevel(frame))
                    }
                }
            }
        } finally {
            try {
                if (record.recordingState == AudioRecord.RECORDSTATE_RECORDING) record.stop()
            } catch (_: Exception) {
            }
            try {
                record.release()
            } catch (_: Exception) {
            }
            try {
                aec?.release()
            } catch (_: Exception) {
            }
            try {
                noiseSuppressor?.release()
            } catch (_: Exception) {
            }
            aec = null
            noiseSuppressor = null
            audioRecord = null
        }
    }

    private fun computeLevel(pcm: ByteArray): Float {
        val rms = Protocol.pcm16LeRms(pcm)
        if (rms <= 0.0) return 0f
        val db = 20.0 * log10((rms / 32768.0).coerceAtLeast(1e-6))
        return ((db + 60.0) / 60.0).coerceIn(0.0, 1.0).toFloat()
    }

    private fun releaseAudioQuietly() {
        val record = audioRecord
        audioRecord = null
        try {
            if (record != null) {
                if (record.recordingState == AudioRecord.RECORDSTATE_RECORDING) record.stop()
                record.release()
            }
        } catch (_: Exception) {
        }
        try {
            aec?.release()
        } catch (_: Exception) {
        }
        try {
            noiseSuppressor?.release()
        } catch (_: Exception) {
        }
        aec = null
        noiseSuppressor = null
    }

    // ---------------------------------------------------------------- termination

    private fun failAsync(failure: SessionFailure) {
        val t = Thread({ teardown(sendBye = false, failure = failure, isError = true) }, "mb-fail")
        t.isDaemon = true
        t.start()
    }

    private fun teardown(sendBye: Boolean, failure: SessionFailure?, isError: Boolean) {
        if (!teardownStarted.compareAndSet(false, true)) return
        running.set(false)

        var micWasActive = false
        var speakerWasOn = false
        synchronized(micLock) {
            micWasActive = micActive || stateOnWire
            if (stateOnWire && handshakeDone) {
                try {
                    sendWithNewSeq(Protocol.TYPE_STATE, byteArrayOf(0))
                } catch (_: Exception) {
                }
            }
            stateOnWire = false
            micActive = false
            // User disconnect order: STATE 0 (if active), SPEAKER 0 (if enabled or pending), BYE.
            if (sendBye && handshakeDone && pcAudioSupported && (speakerEngaged || speakerIntent)) {
                speakerWasOn = true
                try {
                    sendWithNewSeq(Protocol.TYPE_SPEAKER, byteArrayOf(0))
                } catch (_: Exception) {
                }
            }
            speakerEngaged = false
            speakerIntent = false
        }
        if (sendBye && handshakeDone) {
            try {
                sendWithNewSeq(Protocol.TYPE_BYE, EMPTY)
            } catch (_: Exception) {
            }
        }

        // Interrupt the blocking AudioRecord read (never from the UI thread).
        try {
            val record = audioRecord
            if (record != null && record.recordingState == AudioRecord.RECORDSTATE_RECORDING) {
                record.stop()
            }
        } catch (_: Exception) {
        }

        try {
            socket?.close()
        } catch (_: Exception) {
        }
        output = null
        controlQueue.clear()
        controlQueue.offer(POISON)

        if (micWasActive) listener.onMicStateChanged(false)
        if (speakerWasOn) listener.onSpeakerStatus(SpeakerStatus(enabled = false, error = null))
        listener.onLevelChanged(0f)
        listener.onClosed(failure, isError)
    }

    // ---------------------------------------------------------------- JSON/errors

    private fun parseJson(payload: ByteArray): JSONObject? = try {
        JSONObject(String(payload, Charsets.UTF_8).trim())
    } catch (_: Exception) {
        null
    }

    private fun resolveServerErrorFromPayload(payload: ByteArray): ResolvedServerError {
        val json = parseJson(payload) ?: return ResolvedServerError(null, null)
        return resolveServerError(json)
    }

    private fun resolveServerError(json: JSONObject): ResolvedServerError =
        ServerErrorResolver.resolve(
            json.optString("error", ""),
            json.optString("message", "")
        )

    private companion object {
        val EMPTY = ByteArray(0)
        val POISON = Runnable { }
        const val LEVEL_INTERVAL_MS = 40L
    }
}
