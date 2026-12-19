package com.micbridge.app.protocol

/**
 * Pure Kotlin codec of the MicBridge v1 protocol (no Android dependencies).
 * All multi-byte integers are little-endian.
 */
data class FrameHeader(
    val version: Int,
    val type: Int,
    val seq: Long,
    val length: Int
)

data class Frame(
    val type: Int,
    val seq: Long,
    val payload: ByteArray
) {
    override fun equals(other: Any?): Boolean {
        if (this === other) return true
        if (other !is Frame) return false
        return type == other.type && seq == other.seq && payload.contentEquals(other.payload)
    }

    override fun hashCode(): Int {
        var result = type
        result = 31 * result + seq.hashCode()
        result = 31 * result + payload.contentHashCode()
        return result
    }
}

object Protocol {
    const val MAGIC_0 = 0x4D
    const val MAGIC_1 = 0x42
    const val VERSION = 1
    const val HEADER_SIZE = 12
    const val MAX_PAYLOAD = 16384

    const val TYPE_HELLO = 1
    const val TYPE_HELLO_ACK = 2
    const val TYPE_AUDIO = 3
    const val TYPE_STATE = 4
    const val TYPE_PING = 5
    const val TYPE_PONG = 6
    const val TYPE_ERROR = 7
    const val TYPE_BYE = 8

    const val MIN_TYPE = 1
    const val MAX_TYPE = 8

    const val SAMPLE_RATE = 48000
    const val CHANNELS = 1
    const val BITS = 16
    const val FRAME_SAMPLES = 960
    const val AUDIO_FRAME_BYTES = FRAME_SAMPLES * 2 // 1920 bytes = 20 ms

    const val DEFAULT_PORT = 47800

    const val CONNECT_TIMEOUT_MS = 5000
    const val READ_TIMEOUT_MS = 6000

    const val APP_NAME = "MicBridge"
    const val APP_VERSION = "1.0.0"

    private const val MASK32 = 0xFFFFFFFFL

    fun isKnownType(type: Int): Boolean = type in MIN_TYPE..MAX_TYPE

    /** Next frame sequence number, wrapping at 2^32. */
    fun nextSeq(seq: Long): Long = (seq + 1L) and MASK32

    fun encodeFrame(type: Int, seq: Long, payload: ByteArray = ByteArray(0)): ByteArray {
        if (!isKnownType(type)) throw ProtocolException(ProtocolErrorKind.UNKNOWN_TYPE, type.toLong())
        if (payload.size > MAX_PAYLOAD) throw ProtocolException(ProtocolErrorKind.PAYLOAD_TOO_LARGE, payload.size.toLong())
        val out = ByteArray(HEADER_SIZE + payload.size)
        out[0] = MAGIC_0.toByte()
        out[1] = MAGIC_1.toByte()
        out[2] = VERSION.toByte()
        out[3] = type.toByte()
        writeUInt32LE(out, 4, seq)
        writeUInt32LE(out, 8, payload.size.toLong())
        payload.copyInto(out, HEADER_SIZE)
        return out
    }

    fun parseHeader(bytes: ByteArray, offset: Int = 0): FrameHeader {
        if (offset < 0 || offset + HEADER_SIZE > bytes.size) {
            throw ProtocolException(ProtocolErrorKind.SHORT_HEADER)
        }
        if ((bytes[offset].toInt() and 0xFF) != MAGIC_0 || (bytes[offset + 1].toInt() and 0xFF) != MAGIC_1) {
            throw ProtocolException(ProtocolErrorKind.BAD_MAGIC)
        }
        val version = bytes[offset + 2].toInt() and 0xFF
        if (version != VERSION) throw ProtocolException(ProtocolErrorKind.UNSUPPORTED_VERSION, version.toLong())
        val type = bytes[offset + 3].toInt() and 0xFF
        if (!isKnownType(type)) throw ProtocolException(ProtocolErrorKind.UNKNOWN_TYPE, type.toLong())
        val seq = readUInt32LE(bytes, offset + 4)
        val length = readUInt32LE(bytes, offset + 8)
        if (length > MAX_PAYLOAD) throw ProtocolException(ProtocolErrorKind.TOO_LARGE_LENGTH, length)
        return FrameHeader(version, type, seq, length.toInt())
    }

    fun decodeFrame(bytes: ByteArray): Frame {
        val header = parseHeader(bytes)
        if (bytes.size != HEADER_SIZE + header.length) {
            throw ProtocolException(ProtocolErrorKind.LENGTH_MISMATCH)
        }
        val payload = bytes.copyOfRange(HEADER_SIZE, bytes.size)
        return Frame(header.type, header.seq, payload)
    }

    fun encodeAudioFrame(seq: Long, pcm16le: ByteArray): ByteArray {
        if (pcm16le.size != AUDIO_FRAME_BYTES) {
            throw ProtocolException(
                ProtocolErrorKind.BAD_AUDIO_SIZE,
                AUDIO_FRAME_BYTES.toLong(),
                pcm16le.size.toLong()
            )
        }
        return encodeFrame(TYPE_AUDIO, seq, pcm16le)
    }

    fun encodeStateFrame(seq: Long, active: Boolean): ByteArray =
        encodeFrame(TYPE_STATE, seq, byteArrayOf(if (active) 1 else 0))

    /** RMS for mono PCM16 little-endian samples. */
    fun pcm16LeRms(pcm: ByteArray): Double {
        val samples = pcm.size / 2
        if (samples == 0) return 0.0
        var sum = 0.0
        var i = 0
        while (i + 1 < pcm.size) {
            val lo = pcm[i].toInt() and 0xFF
            val hi = pcm[i + 1].toInt()
            val sample = (hi shl 8) or lo // signed short
            sum += sample.toDouble() * sample.toDouble()
            i += 2
        }
        return kotlin.math.sqrt(sum / samples)
    }

    /** HELLO request JSON (pure Kotlin, manual string escaping). */
    fun buildHelloJson(deviceName: String, version: String = APP_VERSION): String {
        val device = escapeJson(deviceName)
        val ver = escapeJson(version)
        return "{\"app\":\"$APP_NAME\",\"version\":\"$ver\",\"device\":\"$device\"," +
            "\"sampleRate\":$SAMPLE_RATE,\"channels\":$CHANNELS,\"bits\":$BITS," +
            "\"frameSamples\":$FRAME_SAMPLES}"
    }

    private fun escapeJson(value: String): String {
        val sb = StringBuilder(value.length + 8)
        for (ch in value) {
            when (ch) {
                '"' -> sb.append("\\\"")
                '\\' -> sb.append("\\\\")
                '\n' -> sb.append("\\n")
                '\r' -> sb.append("\\r")
                '\t' -> sb.append("\\t")
                '\b' -> sb.append("\\b")
                '\u000C' -> sb.append("\\f")
                else -> if (ch < ' ') sb.append("\\u").append(String.format("%04x", ch.code)) else sb.append(ch)
            }
        }
        return sb.toString()
    }

    fun writeUInt32LE(dst: ByteArray, offset: Int, value: Long) {
        val v = value and MASK32
        dst[offset] = (v and 0xFF).toByte()
        dst[offset + 1] = ((v ushr 8) and 0xFF).toByte()
        dst[offset + 2] = ((v ushr 16) and 0xFF).toByte()
        dst[offset + 3] = ((v ushr 24) and 0xFF).toByte()
    }

    fun readUInt32LE(src: ByteArray, offset: Int): Long {
        return (src[offset].toLong() and 0xFF) or
            ((src[offset + 1].toLong() and 0xFF) shl 8) or
            ((src[offset + 2].toLong() and 0xFF) shl 16) or
            ((src[offset + 3].toLong() and 0xFF) shl 24)
    }
}
