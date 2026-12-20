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
    const val TYPE_SPEAKER = 9
    const val TYPE_PC_AUDIO = 10
    const val TYPE_SPEAKER_STATUS = 11

    const val MIN_TYPE = 1
    const val MAX_TYPE = 11

    const val SAMPLE_RATE = 48000
    const val CHANNELS = 1
    const val BITS = 16
    const val FRAME_SAMPLES = 960
    const val AUDIO_FRAME_BYTES = FRAME_SAMPLES * 2 // 1920 bytes = 20 ms
    const val PC_AUDIO_FRAME_BYTES = AUDIO_FRAME_BYTES
    const val MAX_SPEAKER_STATUS_PAYLOAD = 1024

    const val DEFAULT_PORT = 47800

    const val CONNECT_TIMEOUT_MS = 5000
    const val READ_TIMEOUT_MS = 6000
    const val SPEAKER_STATUS_TIMEOUT_MS = 3000L

    const val APP_NAME = "MicBridge"
    const val APP_VERSION = "2.0.0"

    /** Feature negotiated in HELLO/HELLO_ACK for PC -> phone audio. */
    const val FEATURE_PC_AUDIO = "pcAudio"

    /** Feature negotiated in HELLO/HELLO_ACK for phone -> PC video (camera). */
    const val FEATURE_VIDEO = "video"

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

    /** SPEAKER (type 9): payload is exactly one byte, 0x01 = enable, 0x00 = disable. */
    fun encodeSpeakerFrame(seq: Long, enabled: Boolean): ByteArray =
        encodeFrame(TYPE_SPEAKER, seq, byteArrayOf(if (enabled) 1 else 0))

    /** Validates a SPEAKER payload and returns the requested state. */
    fun validateSpeakerPayload(payload: ByteArray): Boolean {
        if (payload.size != 1) {
            throw ProtocolException(ProtocolErrorKind.BAD_SPEAKER_SIZE, payload.size.toLong())
        }
        val value = payload[0].toInt() and 0xFF
        if (value != 0 && value != 1) {
            throw ProtocolException(ProtocolErrorKind.BAD_SPEAKER_SIZE, value.toLong())
        }
        return value == 1
    }

    /** Validates PC_AUDIO (type 10): exactly 1920 bytes of PCM16LE mono 48 kHz. */
    fun validatePcAudioPayload(payload: ByteArray) {
        if (payload.size != PC_AUDIO_FRAME_BYTES) {
            throw ProtocolException(
                ProtocolErrorKind.BAD_PC_AUDIO_SIZE,
                PC_AUDIO_FRAME_BYTES.toLong(),
                payload.size.toLong()
            )
        }
    }

    /** Validates SPEAKER_STATUS (type 11): non-empty JSON payload up to 1024 bytes. */
    fun validateSpeakerStatusPayload(payload: ByteArray) {
        if (payload.isEmpty() || payload.size > MAX_SPEAKER_STATUS_PAYLOAD) {
            throw ProtocolException(ProtocolErrorKind.BAD_SPEAKER_STATUS, payload.size.toLong())
        }
    }

    /**
     * Extracts the optional top-level "features" array from a HELLO_ACK JSON text.
     * Missing field, non-array value, non-string elements or malformed JSON yield an empty list
     * (never throws), per docs/protocol.md sections 4.2 and 4.4.
     */
    fun parseAckFeatures(ackJson: String): List<String> {
        val raw = findTopLevelFieldValue(ackJson, "features") ?: return emptyList()
        return parseStringArray(raw) ?: emptyList()
    }

    fun supportsPcAudio(ackJson: String): Boolean = FEATURE_PC_AUDIO in parseAckFeatures(ackJson)

    /**
     * Extracts HELLO_ACK.videoPort (1..65535). Missing field, non-integer, 0 or out-of-range
     * values mean video is unavailable and yield 0. Never throws.
     */
    fun parseAckVideoPort(ackJson: String): Int {
        val raw = findTopLevelFieldValue(ackJson, "videoPort") ?: return 0
        val value = raw.trim().toIntOrNull() ?: return 0
        return if (value in 1..65535) value else 0
    }

    /** Video is available only when HELLO_ACK has both "video" in features and a valid videoPort. */
    fun videoPortFromAck(ackJson: String): Int {
        if (FEATURE_VIDEO !in parseAckFeatures(ackJson)) return 0
        return parseAckVideoPort(ackJson)
    }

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

    /** HELLO request JSON (pure Kotlin, manual string escaping); always advertises ["pcAudio","video"]. */
    fun buildHelloJson(deviceName: String, version: String = APP_VERSION): String {
        val device = escapeJson(deviceName)
        val ver = escapeJson(version)
        return "{\"app\":\"$APP_NAME\",\"version\":\"$ver\",\"device\":\"$device\"," +
            "\"sampleRate\":$SAMPLE_RATE,\"channels\":$CHANNELS,\"bits\":$BITS," +
            "\"frameSamples\":$FRAME_SAMPLES,\"features\":[\"$FEATURE_PC_AUDIO\",\"$FEATURE_VIDEO\"]}"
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

    // ---------------------------------------------------------------- minimal JSON helpers (features)

    private fun skipWs(s: String, start: Int): Int {
        var i = start
        while (i < s.length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++
        return i
    }

    private fun findTopLevelFieldValue(json: String, field: String): String? {
        var i = skipWs(json, 0)
        if (i >= json.length || json[i] != '{') return null
        i++
        while (i < json.length) {
            i = skipWs(json, i)
            if (i < json.length && json[i] == '}') return null
            if (i >= json.length || json[i] != '"') return null
            val key = parseJsonString(json, i) ?: return null
            i = skipWs(json, key.second)
            if (i >= json.length || json[i] != ':') return null
            i = skipWs(json, i + 1)
            val valueEnd = skipJsonValue(json, i) ?: return null
            if (key.first == field) return json.substring(i, valueEnd).trim()
            i = skipWs(json, valueEnd)
            if (i < json.length && json[i] == ',') {
                i++
                continue
            }
            return null
        }
        return null
    }

    private fun skipJsonValue(json: String, start: Int): Int? {
        if (start >= json.length) return null
        val first = json[start]
        if (first == '"') return parseJsonString(json, start)?.second
        if (first == '{' || first == '[') {
            var depth = 0
            var i = start
            while (i < json.length) {
                val ch = json[i]
                when {
                    ch == '"' -> {
                        val res = parseJsonString(json, i) ?: return null
                        i = res.second
                        continue
                    }
                    ch == '{' || ch == '[' -> depth++
                    ch == '}' || ch == ']' -> {
                        depth--
                        if (depth == 0) return i + 1
                    }
                }
                i++
            }
            return null
        }
        var i = start
        while (i < json.length) {
            val ch = json[i]
            if (ch == ',' || ch == '}' || ch == ']' || ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r') break
            i++
        }
        return if (i > start) i else null
    }

    /** Parses a JSON string literal starting at [start] (must be a double quote). Returns value and next index. */
    private fun parseJsonString(json: String, start: Int): Pair<String, Int>? {
        if (start >= json.length || json[start] != '"') return null
        val sb = StringBuilder()
        var i = start + 1
        while (i < json.length) {
            val ch = json[i]
            when (ch) {
                '"' -> return Pair(sb.toString(), i + 1)
                '\\' -> {
                    i++
                    if (i >= json.length) return null
                    when (val esc = json[i]) {
                        '"', '\\', '/' -> sb.append(esc)
                        'b' -> sb.append('\b')
                        'f' -> sb.append('\u000C')
                        'n' -> sb.append('\n')
                        'r' -> sb.append('\r')
                        't' -> sb.append('\t')
                        'u' -> {
                            if (i + 4 >= json.length) return null
                            val hex = json.substring(i + 1, i + 5)
                            val code = hex.toIntOrNull(16) ?: return null
                            sb.append(code.toChar())
                            i += 4
                        }
                        else -> return null
                    }
                }
                else -> {
                    if (ch < ' ') return null
                    sb.append(ch)
                }
            }
            i++
        }
        return null
    }

    private fun parseStringArray(raw: String): List<String>? {
        var i = skipWs(raw, 0)
        if (i >= raw.length || raw[i] != '[') return null
        i++
        val out = ArrayList<String>()
        i = skipWs(raw, i)
        if (i < raw.length && raw[i] == ']') {
            i = skipWs(raw, i + 1)
            return if (i == raw.length) out else null
        }
        while (i < raw.length) {
            i = skipWs(raw, i)
            if (i >= raw.length || raw[i] != '"') return null
            val item = parseJsonString(raw, i) ?: return null
            out.add(item.first)
            i = skipWs(raw, item.second)
            if (i >= raw.length) return null
            when (raw[i]) {
                ',' -> {
                    i++
                    continue
                }
                ']' -> {
                    i = skipWs(raw, i + 1)
                    return if (i == raw.length) out else null
                }
                else -> return null
            }
        }
        return null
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
