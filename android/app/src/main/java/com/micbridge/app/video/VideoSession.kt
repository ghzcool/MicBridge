package com.micbridge.app.video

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
import java.util.concurrent.atomic.AtomicBoolean

/**
 * One MBV1 video connection to the Windows video port: TCP connect, HELLO/ACK handshake,
 * reader thread (PING -> PONG, ERROR/BYE/EOF/timeout) and writer thread that sends the latest
 * JPEG frame (pending frames are replaced, never queued).
 * All Listener callbacks are invoked from background threads.
 */
class VideoSession(
    private val host: String,
    private val port: Int,
    private val deviceName: String,
    private val listener: Listener
) {
    interface Listener {
        fun onReady()
        fun onFailed(error: VideoError)
    }

    private val running = AtomicBoolean(false)
    private val teardownStarted = AtomicBoolean(false)
    private val writeLock = Any()
    private val frameLock = Object()

    @Volatile
    private var socket: Socket? = null

    @Volatile
    private var output: OutputStream? = null

    @Volatile
    private var ready = false

    @Volatile
    private var streaming = false

    /** Outgoing frame sequence; HELLO uses Seq 0, FRAME/BYE/ERROR start at 1. */
    private var txSeq = 1L

    private var pendingFrame: PendingFrame? = null

    private var connectThread: Thread? = null
    private var readerThread: Thread? = null
    private var writerThread: Thread? = null

    fun start() {
        if (connectThread != null) return
        connectThread = Thread({ connectLoop() }, "mb-video-connect").apply {
            isDaemon = true
            start()
        }
    }

    /** User-initiated stop: sends BYE when the session was ready, closes the socket and threads. */
    fun stop() {
        if (!teardownStarted.compareAndSet(false, true)) return
        running.set(false)
        streaming = false
        val wasReady = ready
        val t = Thread({
            if (wasReady) {
                try {
                    sendWithNewSeq(VideoProtocol.TYPE_BYE, EMPTY, 0)
                } catch (_: Exception) {
                }
            }
            closeSocketAndWake()
        }, "mb-video-stop")
        t.isDaemon = true
        t.start()
    }

    /** Offers the latest JPEG frame; replaces any pending frame not yet taken by the writer. */
    fun sendJpeg(ptsMs: Long, width: Int, height: Int, jpeg: ByteArray) {
        if (!streaming || teardownStarted.get()) return
        if (ptsMs < 0) return
        if (width !in VideoProtocol.MIN_DIMENSION..VideoProtocol.MAX_DIMENSION) return
        if (height !in VideoProtocol.MIN_DIMENSION..VideoProtocol.MAX_DIMENSION) return
        if (jpeg.size !in VideoProtocol.MIN_JPEG_SIZE..VideoProtocol.MAX_JPEG_SIZE) return
        synchronized(frameLock) {
            if (!streaming || teardownStarted.get()) return
            pendingFrame = PendingFrame(ptsMs, width, height, jpeg)
            frameLock.notifyAll()
        }
    }

    // ---------------------------------------------------------------- connection

    private fun connectLoop() {
        val s = Socket()
        socket = s
        try {
            s.tcpNoDelay = true
            s.connect(InetSocketAddress(host, port), VideoProtocol.CONNECT_TIMEOUT_MS)
            s.soTimeout = VideoProtocol.ACK_TIMEOUT_MS
        } catch (e: Exception) {
            failAndClose(mapConnectError(e))
            return
        }
        if (teardownStarted.get()) {
            closeSocketQuietly(s)
            return
        }
        try {
            val out = s.getOutputStream()
            output = out
            writeFrame(
                VideoProtocol.TYPE_HELLO,
                0L,
                VideoProtocol.buildHelloJson(deviceName).toByteArray(Charsets.UTF_8),
                VideoProtocol.FLAG_CAMERA_ACTIVE
            )
            val input = DataInputStream(s.getInputStream())
            val ackFrame = readFrame(input)
            when (ackFrame.type) {
                VideoProtocol.TYPE_ACK -> {
                    when (val ack = VideoProtocol.parseAck(String(ackFrame.payload, Charsets.UTF_8))) {
                        is VideoAck.Ok -> {
                            // Handshake accepted; start streaming below.
                        }
                        is VideoAck.Rejected -> {
                            val error = when {
                                ack.error != null -> VideoError.ServerCode(ack.error)
                                ack.message != null -> VideoError.ServerMessage(ack.message)
                                else -> VideoError.Unknown
                            }
                            failAndClose(error)
                            return
                        }
                        VideoAck.Invalid -> {
                            sendProtocolErrorSafe(VideoProtocolErrorKind.BAD_FRAME_HEADER.wire)
                            failAndClose(VideoError.Protocol)
                            return
                        }
                    }
                }
                VideoProtocol.TYPE_ERROR -> {
                    failAndClose(mapServerError(ackFrame.payload))
                    return
                }
                VideoProtocol.TYPE_BYE -> {
                    failAndClose(VideoError.ServerClosed)
                    return
                }
                else -> {
                    sendProtocolErrorSafe(VideoProtocolErrorKind.UNKNOWN_TYPE.wire)
                    failAndClose(VideoError.Protocol)
                    return
                }
            }
            if (teardownStarted.get()) return
            ready = true
            streaming = true
            running.set(true)
            s.soTimeout = VideoProtocol.READ_TIMEOUT_MS
            writerThread = Thread({ writerLoop() }, "mb-video-writer").apply {
                isDaemon = true
                start()
            }
            readerThread = Thread({ readLoop(input) }, "mb-video-reader").apply {
                isDaemon = true
                start()
            }
            if (teardownStarted.get()) return
            try {
                listener.onReady()
            } catch (_: Exception) {
            }
        } catch (e: VideoProtocolException) {
            sendProtocolErrorSafe(e.kind.wire)
            failAndClose(VideoError.Protocol)
        } catch (_: SocketTimeoutException) {
            failAndClose(VideoError.HandshakeTimeout)
        } catch (_: EOFException) {
            failAndClose(VideoError.ConnectionLost)
        } catch (e: IOException) {
            if (!teardownStarted.get()) failAndClose(VideoError.ConnectionLost)
        } catch (_: Exception) {
            if (!teardownStarted.get()) failAndClose(VideoError.Unknown)
        }
    }

    private fun mapConnectError(e: Exception): VideoError = when (e) {
        is SocketTimeoutException -> VideoError.ConnectTimeout
        is ConnectException -> VideoError.ConnectFailed
        is NoRouteToHostException -> VideoError.ConnectFailed
        is UnknownHostException -> VideoError.ConnectFailed
        is SocketException -> VideoError.ConnectFailed
        else -> VideoError.ConnectFailed
    }

    // ---------------------------------------------------------------- reading

    private fun readLoop(input: DataInputStream) {
        try {
            while (running.get() && !teardownStarted.get()) {
                val frame = readFrame(input)
                when (frame.type) {
                    VideoProtocol.TYPE_PING -> {
                        try {
                            writeFrame(VideoProtocol.TYPE_PONG, frame.seq, EMPTY, 0)
                        } catch (_: Exception) {
                            failAndClose(VideoError.SendFailed)
                            return
                        }
                    }
                    VideoProtocol.TYPE_ERROR -> {
                        failAndClose(mapServerError(frame.payload))
                        return
                    }
                    VideoProtocol.TYPE_BYE -> {
                        failAndClose(VideoError.ServerClosed)
                        return
                    }
                    else -> {
                        // ACK/PONG/FRAME from the server are not used by the phone.
                    }
                }
            }
        } catch (e: VideoProtocolException) {
            sendProtocolErrorSafe(e.kind.wire)
            failAndClose(VideoError.Protocol)
        } catch (_: SocketTimeoutException) {
            if (!teardownStarted.get()) failAndClose(VideoError.ReadTimeout)
        } catch (_: EOFException) {
            if (!teardownStarted.get()) failAndClose(VideoError.ConnectionLost)
        } catch (_: IOException) {
            if (!teardownStarted.get()) failAndClose(VideoError.ConnectionLost)
        } catch (_: Exception) {
            if (!teardownStarted.get()) failAndClose(VideoError.Unknown)
        }
    }

    private fun readFrame(input: DataInputStream): VideoFrame {
        val headerBytes = ByteArray(VideoProtocol.HEADER_SIZE)
        input.readFully(headerBytes)
        val header = VideoProtocol.parseHeader(headerBytes)
        val payload = ByteArray(header.length)
        if (header.length > 0) input.readFully(payload)
        return VideoFrame(header.type, header.flags, header.seq, payload)
    }

    // ---------------------------------------------------------------- writing

    private fun writerLoop() {
        while (true) {
            val frame = synchronized(frameLock) {
                while (running.get() && !teardownStarted.get() && pendingFrame == null) {
                    try {
                        frameLock.wait(500)
                    } catch (_: InterruptedException) {
                        return
                    }
                }
                if (!running.get() || teardownStarted.get()) return
                val next = pendingFrame
                pendingFrame = null
                next
            } ?: continue
            try {
                val payload = VideoProtocol.buildFramePayload(frame.ptsMs, frame.width, frame.height, frame.jpeg)
                sendWithNewSeq(VideoProtocol.TYPE_FRAME, payload, VideoProtocol.FLAG_CAMERA_ACTIVE)
            } catch (_: VideoProtocolException) {
                // Invalid frame dropped; the stream continues with the next frame.
            } catch (_: Exception) {
                if (!teardownStarted.get()) failAndClose(VideoError.SendFailed)
                return
            }
        }
    }

    private fun writeFrame(type: Int, seq: Long, payload: ByteArray, flags: Int) {
        val bytes = VideoProtocol.encodeFrame(type, seq, payload, flags)
        synchronized(writeLock) {
            val out = output ?: throw IOException("socket closed")
            out.write(bytes)
            out.flush()
        }
    }

    private fun sendWithNewSeq(type: Int, payload: ByteArray, flags: Int) {
        synchronized(writeLock) {
            val out = output ?: throw IOException("socket closed")
            val seq = txSeq
            txSeq = VideoProtocol.nextSeq(txSeq)
            out.write(VideoProtocol.encodeFrame(type, seq, payload, flags))
            out.flush()
        }
    }

    private fun sendProtocolErrorSafe(wireMessage: String) {
        if (output == null) return
        try {
            val json = "{\"error\":\"protocol_error\",\"message\":\"$wireMessage\"}"
            sendWithNewSeq(VideoProtocol.TYPE_ERROR, json.toByteArray(Charsets.UTF_8), 0)
        } catch (_: Exception) {
        }
    }

    // ---------------------------------------------------------------- termination

    private fun failAndClose(error: VideoError) {
        if (!teardownStarted.compareAndSet(false, true)) return
        running.set(false)
        streaming = false
        closeSocketAndWake()
        try {
            listener.onFailed(error)
        } catch (_: Exception) {
        }
    }

    private fun closeSocketAndWake() {
        try {
            socket?.close()
        } catch (_: Exception) {
        }
        output = null
        synchronized(frameLock) {
            pendingFrame = null
            frameLock.notifyAll()
        }
    }

    private fun closeSocketQuietly(s: Socket) {
        try {
            s.close()
        } catch (_: Exception) {
        }
    }

    private fun mapServerError(payload: ByteArray): VideoError {
        val parsed = VideoProtocol.parseServerError(String(payload, Charsets.UTF_8))
            ?: return VideoError.Protocol
        return when {
            parsed.error != null -> VideoError.ServerCode(parsed.error)
            parsed.message != null -> VideoError.ServerMessage(parsed.message)
            else -> VideoError.Protocol
        }
    }

    private data class PendingFrame(
        val ptsMs: Long,
        val width: Int,
        val height: Int,
        val jpeg: ByteArray
    )

    private companion object {
        val EMPTY = ByteArray(0)
    }
}
