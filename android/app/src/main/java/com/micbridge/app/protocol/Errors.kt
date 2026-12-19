package com.micbridge.app.protocol

/** Machine-readable reasons for protocol codec failures (no user-visible text in pure code). */
enum class ProtocolErrorKind(val wire: String) {
    SHORT_HEADER("short_header"),
    BAD_MAGIC("bad_magic"),
    UNSUPPORTED_VERSION("unsupported_version"),
    UNKNOWN_TYPE("unknown_type"),
    PAYLOAD_TOO_LARGE("payload_too_large"),
    TOO_LARGE_LENGTH("too_large_length"),
    LENGTH_MISMATCH("length_mismatch"),
    BAD_AUDIO_SIZE("bad_audio_size"),
    BAD_SPEAKER_SIZE("bad_speaker_size"),
    BAD_PC_AUDIO_SIZE("bad_pc_audio_size"),
    BAD_SPEAKER_STATUS("bad_speaker_status"),
    FEATURE_NOT_NEGOTIATED("feature_not_negotiated")
}

class ProtocolException(
    val kind: ProtocolErrorKind,
    val value: Long? = null,
    val secondValue: Long? = null
) : Exception(kind.wire)

/** Known server error codes from docs/protocol.md. */
enum class ServerErrorCode(val wire: String) {
    BUSY("busy"),
    UNSUPPORTED_AUDIO("unsupported_audio"),
    VIRTUAL_MIC_UNAVAILABLE("virtual_mic_unavailable"),
    BAD_HELLO("bad_hello"),
    PROTOCOL_ERROR("protocol_error"),
    TIMEOUT("timeout"),
    INTERNAL_ERROR("internal_error"),
    UNSUPPORTED_FEATURE("unsupported_feature"),
    PC_AUDIO_UNAVAILABLE("pc_audio_unavailable");

    companion object {
        fun fromWire(code: String?): ServerErrorCode? {
            val normalized = code?.trim()?.lowercase() ?: return null
            return entries.firstOrNull { it.wire == normalized }
        }
    }
}

/** Fallback when the server sends an unknown error code without a message. */
enum class ServerErrorFallback {
    /** HELLO_ACK with ok:false and no usable code/message. */
    REJECTED,
    /** ERROR frame with no usable code/message. */
    SERVER_ERROR
}

/**
 * Result of resolving a server error code/message.
 *
 * Known codes always resolve to [code] with [serverMessage] = null so the Android UI
 * shows its own localized text; the server message is kept only for unknown codes.
 */
data class ResolvedServerError(
    val code: ServerErrorCode?,
    val serverMessage: String?
)

object ServerErrorResolver {
    fun resolve(error: String?, message: String?): ResolvedServerError {
        val code = ServerErrorCode.fromWire(error)
        if (code != null) return ResolvedServerError(code, null)
        val text = message?.trim().orEmpty()
        return ResolvedServerError(null, text.ifEmpty { null })
    }
}
