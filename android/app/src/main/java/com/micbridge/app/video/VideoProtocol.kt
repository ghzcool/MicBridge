package com.micbridge.app.video

import com.micbridge.app.protocol.Protocol

data class VideoFrameHeader(
    val type: Int,
    val flags: Int,
    val seq: Long,
    val length: Int
)

data class VideoFrame(
    val type: Int,
    val flags: Int,
    val seq: Long,
    val payload: ByteArray
) {
    override fun equals(other: Any?): Boolean {
        if (this === other) return true
        if (other !is VideoFrame) return false
        return type == other.type && flags == other.flags && seq == other.seq &&
            payload.contentEquals(other.payload)
    }

    override fun hashCode(): Int {
        var result = type
        result = 31 * result + flags
        result = 31 * result + seq.hashCode()
        result = 31 * result + payload.contentHashCode()
        return result
    }
}

enum class VideoProtocolErrorKind(val wire: String) {
    SHORT_HEADER("short_header"),
    BAD_MAGIC("bad_magic"),
    UNKNOWN_TYPE("unknown_type"),
    TOO_LARGE_LENGTH("too_large_length"),
    LENGTH_MISMATCH("length_mismatch"),
    BAD_FRAME_HEADER("bad_frame_header"),
    BAD_FRAME_SIZE("bad_frame_size"),
    BAD_JPEG_SIZE("bad_jpeg_size"),
    BAD_DIMENSIONS("bad_dimensions")
}

class VideoProtocolException(
    val kind: VideoProtocolErrorKind,
    val value: Long? = null
) : Exception(kind.wire)

enum class VideoServerErrorCode(val wire: String) {
    BUSY("busy"),
    NOT_CONNECTED("not_connected"),
    UNSUPPORTED_VIDEO("unsupported_video"),
    PROTOCOL_ERROR("protocol_error");

    companion object {
        fun fromWire(raw: String?): VideoServerErrorCode? {
            val normalized = raw?.trim()?.lowercase() ?: return null
            return entries.firstOrNull { it.wire == normalized }
        }
    }
}

sealed interface VideoAck {
    data class Ok(val codec: String, val width: Int, val height: Int, val fps: Int) : VideoAck
    data class Rejected(val error: VideoServerErrorCode?, val message: String?) : VideoAck
    data object Invalid : VideoAck
}

data class VideoServerError(val error: VideoServerErrorCode?, val message: String?)

data class VideoFramePayload(
    val ptsMs: Long,
    val width: Int,
    val height: Int,
    val jpegLength: Int
)

/**
 * Pure Kotlin codec of the MicBridge video protocol MBV1 (docs/webcam.md section 3).
 * No Android dependencies; all multi-byte integers are little-endian.
 */
object VideoProtocol {
    const val MAGIC_0 = 0x4D
    const val MAGIC_1 = 0x42
    const val MAGIC_2 = 0x56
    const val MAGIC_3 = 0x31

    const val HEADER_SIZE = 16
    const val MAX_PAYLOAD = 4_000_000

    const val TYPE_HELLO = 1
    const val TYPE_ACK = 2
    const val TYPE_FRAME = 3
    const val TYPE_PING = 5
    const val TYPE_PONG = 6
    const val TYPE_ERROR = 7
    const val TYPE_BYE = 8

    const val FLAG_CAMERA_ACTIVE = 1

    const val CODEC_MJPEG = "mjpeg"
    const val VIDEO_WIDTH = 1280
    const val VIDEO_HEIGHT = 720
    const val VIDEO_FPS = 15

    const val FRAME_HEADER_SIZE = 16
    const val MIN_DIMENSION = 16
    const val MAX_DIMENSION = 1920
    const val MIN_JPEG_SIZE = 100
    const val MAX_JPEG_SIZE = 3_000_000

    const val CONNECT_TIMEOUT_MS = 5000
    const val ACK_TIMEOUT_MS = 5000
    const val READ_TIMEOUT_MS = 6000

    private const val MASK32 = 0xFFFFFFFFL

    fun isKnownType(type: Int): Boolean = when (type) {
        TYPE_HELLO, TYPE_ACK, TYPE_FRAME, TYPE_PING, TYPE_PONG, TYPE_ERROR, TYPE_BYE -> true
        else -> false
    }

    fun nextSeq(seq: Long): Long = (seq + 1L) and MASK32

    fun encodeFrame(
        type: Int,
        seq: Long,
        payload: ByteArray = ByteArray(0),
        flags: Int = 0
    ): ByteArray {
        if (!isKnownType(type)) throw VideoProtocolException(VideoProtocolErrorKind.UNKNOWN_TYPE, type.toLong())
        if (payload.size > MAX_PAYLOAD) {
            throw VideoProtocolException(VideoProtocolErrorKind.TOO_LARGE_LENGTH, payload.size.toLong())
        }
        val out = ByteArray(HEADER_SIZE + payload.size)
        out[0] = MAGIC_0.toByte()
        out[1] = MAGIC_1.toByte()
        out[2] = MAGIC_2.toByte()
        out[3] = MAGIC_3.toByte()
        out[4] = type.toByte()
        out[5] = (flags and 0xFF).toByte()
        out[6] = 0
        out[7] = 0
        writeUInt32LE(out, 8, seq)
        writeUInt32LE(out, 12, payload.size.toLong())
        payload.copyInto(out, HEADER_SIZE)
        return out
    }

    fun parseHeader(bytes: ByteArray, offset: Int = 0): VideoFrameHeader {
        if (offset < 0 || offset + HEADER_SIZE > bytes.size) {
            throw VideoProtocolException(VideoProtocolErrorKind.SHORT_HEADER)
        }
        if ((bytes[offset].toInt() and 0xFF) != MAGIC_0 ||
            (bytes[offset + 1].toInt() and 0xFF) != MAGIC_1 ||
            (bytes[offset + 2].toInt() and 0xFF) != MAGIC_2 ||
            (bytes[offset + 3].toInt() and 0xFF) != MAGIC_3
        ) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_MAGIC)
        }
        val type = bytes[offset + 4].toInt() and 0xFF
        if (!isKnownType(type)) throw VideoProtocolException(VideoProtocolErrorKind.UNKNOWN_TYPE, type.toLong())
        val flags = bytes[offset + 5].toInt() and 0xFF
        val seq = readUInt32LE(bytes, offset + 8)
        val length = readUInt32LE(bytes, offset + 12)
        if (length > MAX_PAYLOAD) throw VideoProtocolException(VideoProtocolErrorKind.TOO_LARGE_LENGTH, length)
        return VideoFrameHeader(type, flags, seq, length.toInt())
    }

    fun decodeFrame(bytes: ByteArray): VideoFrame {
        val header = parseHeader(bytes)
        if (bytes.size != HEADER_SIZE + header.length) {
            throw VideoProtocolException(VideoProtocolErrorKind.LENGTH_MISMATCH)
        }
        val payload = bytes.copyOfRange(HEADER_SIZE, bytes.size)
        return VideoFrame(header.type, header.flags, header.seq, payload)
    }

    /** HELLO JSON for the video handshake (MBV1). */
    fun buildHelloJson(deviceName: String, version: String = Protocol.APP_VERSION): String {
        val device = escapeJson(deviceName)
        val ver = escapeJson(version)
        return "{\"app\":\"${Protocol.APP_NAME}\",\"version\":\"$ver\",\"device\":\"$device\"," +
            "\"codec\":\"$CODEC_MJPEG\",\"width\":$VIDEO_WIDTH,\"height\":$VIDEO_HEIGHT,\"fps\":$VIDEO_FPS}"
    }

    /** Parses ACK JSON; returns [VideoAck.Invalid] for malformed input or a missing/non-boolean ok field. */
    fun parseAck(json: String): VideoAck {
        val obj = parseJsonObject(json) ?: return VideoAck.Invalid
        val ok = (obj["ok"] as? JValue.Bool)?.value ?: return VideoAck.Invalid
        if (ok) {
            val codec = (obj["codec"] as? JValue.Str)?.value?.trim().orEmpty().ifEmpty { CODEC_MJPEG }
            val width = (obj["width"] as? JValue.Num)?.raw?.toIntOrNull()
                ?.takeIf { it in MIN_DIMENSION..MAX_DIMENSION } ?: VIDEO_WIDTH
            val height = (obj["height"] as? JValue.Num)?.raw?.toIntOrNull()
                ?.takeIf { it in MIN_DIMENSION..MAX_DIMENSION } ?: VIDEO_HEIGHT
            val fps = (obj["fps"] as? JValue.Num)?.raw?.toIntOrNull()
                ?.takeIf { it in 1..120 } ?: VIDEO_FPS
            return VideoAck.Ok(codec, width, height, fps)
        }
        val code = VideoServerErrorCode.fromWire((obj["error"] as? JValue.Str)?.value)
        val message = (obj["message"] as? JValue.Str)?.value?.trim()?.takeIf { it.isNotEmpty() }
        return VideoAck.Rejected(code, if (code != null) null else message)
    }

    /** Parses ERROR frame JSON `{"error":"...","message":"..."}`; null when malformed or empty. */
    fun parseServerError(json: String): VideoServerError? {
        val obj = parseJsonObject(json) ?: return null
        val code = VideoServerErrorCode.fromWire((obj["error"] as? JValue.Str)?.value)
        val message = (obj["message"] as? JValue.Str)?.value?.trim()?.takeIf { it.isNotEmpty() }
        if (code == null && message == null) return null
        return VideoServerError(code, if (code != null) null else message)
    }

    /** Builds the FRAME payload: 16-byte frame header followed by JPEG bytes. */
    fun buildFramePayload(ptsMs: Long, width: Int, height: Int, jpeg: ByteArray): ByteArray {
        if (ptsMs < 0) throw VideoProtocolException(VideoProtocolErrorKind.BAD_FRAME_HEADER, ptsMs)
        if (width !in MIN_DIMENSION..MAX_DIMENSION) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_DIMENSIONS, width.toLong())
        }
        if (height !in MIN_DIMENSION..MAX_DIMENSION) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_DIMENSIONS, height.toLong())
        }
        if (jpeg.size !in MIN_JPEG_SIZE..MAX_JPEG_SIZE) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_JPEG_SIZE, jpeg.size.toLong())
        }
        val out = ByteArray(FRAME_HEADER_SIZE + jpeg.size)
        writeUInt64LE(out, 0, ptsMs)
        writeUInt16LE(out, 8, width)
        writeUInt16LE(out, 10, height)
        writeUInt32LE(out, 12, jpeg.size.toLong())
        jpeg.copyInto(out, FRAME_HEADER_SIZE)
        return out
    }

    /** Validates and parses the FRAME payload header (16 bytes). */
    fun parseFramePayload(payload: ByteArray): VideoFramePayload {
        if (payload.size < FRAME_HEADER_SIZE) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_FRAME_HEADER, payload.size.toLong())
        }
        val ptsMs = readUInt64LE(payload, 0)
        if (ptsMs < 0) throw VideoProtocolException(VideoProtocolErrorKind.BAD_FRAME_HEADER, ptsMs)
        val width = readUInt16LE(payload, 8)
        val height = readUInt16LE(payload, 10)
        val jpegLength = readUInt32LE(payload, 12)
        if (width !in MIN_DIMENSION..MAX_DIMENSION) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_DIMENSIONS, width.toLong())
        }
        if (height !in MIN_DIMENSION..MAX_DIMENSION) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_DIMENSIONS, height.toLong())
        }
        if (jpegLength !in MIN_JPEG_SIZE.toLong()..MAX_JPEG_SIZE.toLong()) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_JPEG_SIZE, jpegLength)
        }
        if (payload.size.toLong() != FRAME_HEADER_SIZE.toLong() + jpegLength) {
            throw VideoProtocolException(VideoProtocolErrorKind.BAD_FRAME_SIZE, payload.size.toLong())
        }
        return VideoFramePayload(ptsMs, width, height, jpegLength.toInt())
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

    // ---------------------------------------------------------------- little-endian helpers

    fun writeUInt16LE(dst: ByteArray, offset: Int, value: Int) {
        dst[offset] = (value and 0xFF).toByte()
        dst[offset + 1] = ((value ushr 8) and 0xFF).toByte()
    }

    fun readUInt16LE(src: ByteArray, offset: Int): Int =
        (src[offset].toInt() and 0xFF) or ((src[offset + 1].toInt() and 0xFF) shl 8)

    fun writeUInt32LE(dst: ByteArray, offset: Int, value: Long) {
        val v = value and MASK32
        dst[offset] = (v and 0xFF).toByte()
        dst[offset + 1] = ((v ushr 8) and 0xFF).toByte()
        dst[offset + 2] = ((v ushr 16) and 0xFF).toByte()
        dst[offset + 3] = ((v ushr 24) and 0xFF).toByte()
    }

    fun readUInt32LE(src: ByteArray, offset: Int): Long =
        (src[offset].toLong() and 0xFF) or
            ((src[offset + 1].toLong() and 0xFF) shl 8) or
            ((src[offset + 2].toLong() and 0xFF) shl 16) or
            ((src[offset + 3].toLong() and 0xFF) shl 24)

    fun writeUInt64LE(dst: ByteArray, offset: Int, value: Long) {
        writeUInt32LE(dst, offset, value and MASK32)
        writeUInt32LE(dst, offset + 4, (value ushr 32) and MASK32)
    }

    fun readUInt64LE(src: ByteArray, offset: Int): Long {
        val lo = readUInt32LE(src, offset)
        val hi = readUInt32LE(src, offset + 4)
        return (hi shl 32) or lo
    }

    // ---------------------------------------------------------------- minimal JSON reader

    private sealed interface JValue {
        data class Obj(val fields: Map<String, JValue>) : JValue
        data class Arr(val items: List<JValue>) : JValue
        data class Str(val value: String) : JValue
        data class Num(val raw: String) : JValue
        data class Bool(val value: Boolean) : JValue
        data object Null : JValue
    }

    private class JsonParseException : Exception()

    private class JsonReader(private val text: String) {
        private var pos = 0

        fun readObject(): JValue.Obj {
            skipWs()
            if (pos >= text.length || text[pos] != '{') throw JsonParseException()
            pos++
            val map = LinkedHashMap<String, JValue>()
            skipWs()
            if (pos < text.length && text[pos] == '}') {
                pos++
                return JValue.Obj(map)
            }
            while (true) {
                skipWs()
                if (pos >= text.length || text[pos] != '"') throw JsonParseException()
                val key = readString()
                skipWs()
                if (pos >= text.length || text[pos] != ':') throw JsonParseException()
                pos++
                map[key] = readValue(1)
                skipWs()
                if (pos >= text.length) throw JsonParseException()
                when (text[pos]) {
                    ',' -> pos++
                    '}' -> {
                        pos++
                        return JValue.Obj(map)
                    }
                    else -> throw JsonParseException()
                }
            }
        }

        fun ensureEnd() {
            skipWs()
            if (pos != text.length) throw JsonParseException()
        }

        private fun readValue(depth: Int): JValue {
            if (depth > MAX_DEPTH) throw JsonParseException()
            skipWs()
            if (pos >= text.length) throw JsonParseException()
            return when (val ch = text[pos]) {
                '{' -> {
                    pos++
                    val map = LinkedHashMap<String, JValue>()
                    skipWs()
                    if (pos < text.length && text[pos] == '}') {
                        pos++
                        return JValue.Obj(map)
                    }
                    while (true) {
                        skipWs()
                        if (pos >= text.length || text[pos] != '"') throw JsonParseException()
                        val key = readString()
                        skipWs()
                        if (pos >= text.length || text[pos] != ':') throw JsonParseException()
                        pos++
                        map[key] = readValue(depth + 1)
                        skipWs()
                        if (pos >= text.length) throw JsonParseException()
                        when (text[pos]) {
                            ',' -> pos++
                            '}' -> {
                                pos++
                                return JValue.Obj(map)
                            }
                            else -> throw JsonParseException()
                        }
                    }
                    @Suppress("UNREACHABLE_CODE")
                    JValue.Obj(map)
                }
                '[' -> {
                    pos++
                    val items = ArrayList<JValue>()
                    skipWs()
                    if (pos < text.length && text[pos] == ']') {
                        pos++
                        return JValue.Arr(items)
                    }
                    while (true) {
                        items.add(readValue(depth + 1))
                        skipWs()
                        if (pos >= text.length) throw JsonParseException()
                        when (text[pos]) {
                            ',' -> pos++
                            ']' -> {
                                pos++
                                return JValue.Arr(items)
                            }
                            else -> throw JsonParseException()
                        }
                    }
                    @Suppress("UNREACHABLE_CODE")
                    JValue.Arr(items)
                }
                '"' -> JValue.Str(readString())
                't' -> {
                    expectLiteral("true")
                    JValue.Bool(true)
                }
                'f' -> {
                    expectLiteral("false")
                    JValue.Bool(false)
                }
                'n' -> {
                    expectLiteral("null")
                    JValue.Null
                }
                else -> if (ch == '-' || ch in '0'..'9') readNumber() else throw JsonParseException()
            }
        }

        private fun skipWs() {
            while (pos < text.length && (text[pos] == ' ' || text[pos] == '\t' || text[pos] == '\n' || text[pos] == '\r')) pos++
        }

        private fun readString(): String {
            pos++ // opening quote
            val sb = StringBuilder()
            while (pos < text.length) {
                val ch = text[pos]
                when (ch) {
                    '"' -> {
                        pos++
                        return sb.toString()
                    }
                    '\\' -> {
                        pos++
                        if (pos >= text.length) throw JsonParseException()
                        when (val esc = text[pos]) {
                            '"', '\\', '/' -> sb.append(esc)
                            'b' -> sb.append('\b')
                            'f' -> sb.append('\u000C')
                            'n' -> sb.append('\n')
                            'r' -> sb.append('\r')
                            't' -> sb.append('\t')
                            'u' -> {
                                if (pos + 4 >= text.length) throw JsonParseException()
                                val hex = text.substring(pos + 1, pos + 5)
                                val code = hex.toIntOrNull(16) ?: throw JsonParseException()
                                sb.append(code.toChar())
                                pos += 4
                            }
                            else -> throw JsonParseException()
                        }
                        pos++
                    }
                    else -> {
                        if (ch < ' ') throw JsonParseException()
                        sb.append(ch)
                        pos++
                    }
                }
            }
            throw JsonParseException()
        }

        private fun expectLiteral(literal: String) {
            if (!text.startsWith(literal, pos)) throw JsonParseException()
            pos += literal.length
        }

        private fun readNumber(): JValue.Num {
            val start = pos
            if (pos < text.length && text[pos] == '-') pos++
            if (pos >= text.length || text[pos] !in '0'..'9') throw JsonParseException()
            while (pos < text.length && text[pos] in '0'..'9') pos++
            if (pos < text.length && text[pos] == '.') {
                pos++
                if (pos >= text.length || text[pos] !in '0'..'9') throw JsonParseException()
                while (pos < text.length && text[pos] in '0'..'9') pos++
            }
            if (pos < text.length && (text[pos] == 'e' || text[pos] == 'E')) {
                pos++
                if (pos < text.length && (text[pos] == '+' || text[pos] == '-')) pos++
                if (pos >= text.length || text[pos] !in '0'..'9') throw JsonParseException()
                while (pos < text.length && text[pos] in '0'..'9') pos++
            }
            return JValue.Num(text.substring(start, pos))
        }
    }

    private fun parseJsonObject(json: String): Map<String, JValue>? = try {
        val reader = JsonReader(json.trim())
        val obj = reader.readObject()
        reader.ensureEnd()
        obj.fields
    } catch (_: Exception) {
        null
    }

    private const val MAX_DEPTH = 16
}
