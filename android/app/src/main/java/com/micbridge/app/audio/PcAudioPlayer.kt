package com.micbridge.app.audio

import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import com.micbridge.app.protocol.Protocol
import java.util.concurrent.LinkedBlockingQueue

enum class PcAudioError { INIT_FAILED, PLAYBACK_FAILED }

/**
 * Plays PC_AUDIO frames (PCM16LE, mono, 48 kHz, 20 ms) through AudioTrack in streaming mode.
 *
 * All AudioTrack calls happen on a single daemon worker thread. The network reader thread only
 * calls [enqueueFrame], which is non-blocking and keeps at most [MAX_QUEUED_FRAMES] frames
 * (oldest frames are dropped on overflow so latency stays bounded). While playback is active and
 * the queue is empty the worker writes silence frames, so the stream never stalls between packets.
 * On stop the queue is cleared and AudioTrack is stopped, flushed and released; a later start
 * creates a fresh AudioTrack.
 */
class PcAudioPlayer(private val onError: (PcAudioError) -> Unit) {

    private enum class Command { START, STOP }

    private val lock = Any()
    private var playing = false
    private var released = false
    private val frameQueue = ArrayDeque<ByteArray>()
    private val commands = LinkedBlockingQueue<Command>()
    private var worker: Thread? = null

    val isPlaying: Boolean
        get() = synchronized(lock) { playing }

    /** Enables playback (idempotent). AudioTrack is created on the worker thread. */
    fun start() {
        synchronized(lock) {
            if (released || playing) return
            playing = true
            frameQueue.clear()
            if (worker == null) {
                val t = Thread({ workerLoop() }, "mb-pc-audio")
                t.isDaemon = true
                worker = t
                t.start()
            }
            commands.offer(Command.START)
        }
    }

    /** Disables playback immediately for producers, clears queued frames, stops/releases the track. */
    fun stop() {
        synchronized(lock) {
            playing = false
            frameQueue.clear()
            if (worker != null) commands.offer(Command.STOP)
        }
    }

    /** Called from the network reader thread; never blocks on audio I/O. */
    fun enqueueFrame(frame: ByteArray) {
        if (frame.size != Protocol.PC_AUDIO_FRAME_BYTES) return
        synchronized(lock) {
            if (!playing) return
            while (frameQueue.size >= MAX_QUEUED_FRAMES) frameQueue.removeFirst()
            frameQueue.addLast(frame)
        }
    }

    /** Stops playback and terminates the worker thread (used when the ViewModel is cleared). */
    fun release() {
        val w: Thread?
        synchronized(lock) {
            if (released) return
            released = true
            playing = false
            frameQueue.clear()
            w = worker
            if (w != null) commands.offer(Command.STOP)
        }
        try {
            w?.join(RELEASE_JOIN_MS)
        } catch (_: InterruptedException) {
            Thread.currentThread().interrupt()
        }
    }

    private fun workerLoop() {
        val silence = ByteArray(Protocol.AUDIO_FRAME_BYTES)
        var track: AudioTrack? = null
        try {
            while (true) {
                if (track == null) {
                    val cmd = commands.take()
                    if (cmd == Command.STOP) {
                        if (isReleased()) break
                        continue
                    }
                    // START
                    if (!isPlayingIntent()) continue
                    val created = createTrack()
                    if (created == null) {
                        synchronized(lock) {
                            playing = false
                            frameQueue.clear()
                        }
                        notifyError(PcAudioError.INIT_FAILED)
                        if (isReleased()) break
                        continue
                    }
                    track = created
                    continue
                }

                // Active track: handle pending control commands without blocking.
                when (commands.poll()) {
                    Command.STOP -> {
                        releaseTrack(track)
                        track = null
                        synchronized(lock) { frameQueue.clear() }
                        if (isReleased()) break
                        continue
                    }
                    Command.START -> {
                        if (!isPlayingIntent()) {
                            releaseTrack(track)
                            track = null
                            continue
                        }
                    }
                    null -> Unit
                }
                if (!isPlayingIntent()) {
                    releaseTrack(track)
                    track = null
                    continue
                }

                val frame = synchronized(lock) {
                    if (frameQueue.isEmpty()) null else frameQueue.removeFirst()
                } ?: silence
                val written = try {
                    track.write(frame, 0, frame.size, AudioTrack.WRITE_BLOCKING)
                } catch (_: Exception) {
                    AudioTrack.ERROR
                }
                if (written < 0) {
                    releaseTrack(track)
                    track = null
                    synchronized(lock) {
                        playing = false
                        frameQueue.clear()
                    }
                    notifyError(PcAudioError.PLAYBACK_FAILED)
                    if (isReleased()) break
                }
            }
        } catch (_: InterruptedException) {
            // Worker terminates on release().
        } finally {
            track?.let { releaseTrack(it) }
            synchronized(lock) {
                playing = false
                frameQueue.clear()
            }
        }
    }

    private fun isPlayingIntent(): Boolean = synchronized(lock) { playing }

    private fun isReleased(): Boolean = synchronized(lock) { released }

    private fun createTrack(): AudioTrack? {
        return try {
            val minBuffer = AudioTrack.getMinBufferSize(
                Protocol.SAMPLE_RATE,
                AudioFormat.CHANNEL_OUT_MONO,
                AudioFormat.ENCODING_PCM_16BIT
            )
            if (minBuffer <= 0) return null
            val bufferSize = maxOf(minBuffer, TARGET_BUFFER_BYTES)
            val attributes = AudioAttributes.Builder()
                .setUsage(AudioAttributes.USAGE_MEDIA)
                .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC)
                .build()
            val format = AudioFormat.Builder()
                .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                .setSampleRate(Protocol.SAMPLE_RATE)
                .setChannelMask(AudioFormat.CHANNEL_OUT_MONO)
                .build()
            val track = AudioTrack.Builder()
                .setAudioAttributes(attributes)
                .setAudioFormat(format)
                .setBufferSizeInBytes(bufferSize)
                .setTransferMode(AudioTrack.MODE_STREAM)
                .build()
            if (track.state != AudioTrack.STATE_INITIALIZED) {
                try {
                    track.release()
                } catch (_: Exception) {
                }
                return null
            }
            track.play()
            if (track.playState != AudioTrack.PLAYSTATE_PLAYING) {
                releaseTrack(track)
                return null
            }
            track
        } catch (_: Exception) {
            null
        }
    }

    private fun releaseTrack(track: AudioTrack) {
        try {
            if (track.playState == AudioTrack.PLAYSTATE_PLAYING) track.stop()
        } catch (_: Exception) {
        }
        try {
            track.flush()
        } catch (_: Exception) {
        }
        try {
            track.release()
        } catch (_: Exception) {
        }
    }

    private fun notifyError(error: PcAudioError) {
        try {
            onError(error)
        } catch (_: Exception) {
        }
    }

    private companion object {
        /** About 160 ms of buffered frames; oldest frames are dropped on overflow. */
        const val MAX_QUEUED_FRAMES = 8

        /** AudioTrack buffer target: 12 frames = 240 ms. */
        val TARGET_BUFFER_BYTES = Protocol.AUDIO_FRAME_BYTES * 12

        const val RELEASE_JOIN_MS = 400L
    }
}
