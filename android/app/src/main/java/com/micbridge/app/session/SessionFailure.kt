package com.micbridge.app.session

import com.micbridge.app.protocol.ProtocolErrorKind
import com.micbridge.app.protocol.ResolvedServerError
import com.micbridge.app.protocol.ServerErrorFallback

/** Structured reasons for closing a session; mapped to localized resources in the Android layer. */
sealed interface SessionFailure {
    data class ServerRejected(
        val error: ResolvedServerError,
        val fallback: ServerErrorFallback
    ) : SessionFailure

    data object ServerClosed : SessionFailure
    data object ServerClosedDuringHandshake : SessionFailure
    data object InvalidServerResponse : SessionFailure
    data object UnexpectedServerResponse : SessionFailure
    data object AudioInitFailed : SessionFailure
    data class Protocol(
        val kind: ProtocolErrorKind,
        val value: Long?,
        val secondValue: Long?
    ) : SessionFailure

    data object ConnectTimeout : SessionFailure
    data object HandshakeTimeout : SessionFailure
    data object ConnectionRefused : SessionFailure
    data object NoRoute : SessionFailure
    data class UnknownHost(val host: String) : SessionFailure
    data class SocketError(val detail: String?) : SessionFailure
    data class ConnectFailed(val detail: String?) : SessionFailure
    data class NetworkError(val detail: String?) : SessionFailure
    data class GenericError(val detail: String?) : SessionFailure
    data object ConnectionLost : SessionFailure
    data class ConnectionError(val detail: String?) : SessionFailure
    data object ReadTimeout : SessionFailure
    data object SendStateFailed : SessionFailure
    data object SendAudioFailed : SessionFailure
    data object SendSpeakerFailed : SessionFailure
    data class MicReadFailed(val code: Int?) : SessionFailure
}
