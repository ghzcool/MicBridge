package com.micbridge.app

import android.content.Context
import com.micbridge.app.protocol.ProtocolErrorKind
import com.micbridge.app.protocol.QrErrorReason
import com.micbridge.app.protocol.QrParseResult
import com.micbridge.app.protocol.ResolvedServerError
import com.micbridge.app.protocol.ServerErrorCode
import com.micbridge.app.protocol.ServerErrorFallback
import com.micbridge.app.protocol.ValidationReason
import com.micbridge.app.session.PcSpeakerError
import com.micbridge.app.session.SessionFailure
import com.micbridge.app.update.UpdateError
import com.micbridge.app.video.VideoError
import com.micbridge.app.video.VideoServerErrorCode

/**
 * User-visible message stored in UI state. Resource messages are resolved at render time
 * with the current system locale; [Raw] is used only for an unknown server error message.
 */
sealed interface UiMessage {
    data class Res(val resId: Int, val args: List<Any> = emptyList()) : UiMessage
    data class Raw(val text: String) : UiMessage
}

/** Maps structured errors/failures to Android string resources and format arguments. */
object Localization {

    fun validationReasonRes(reason: ValidationReason): Int = when (reason) {
        ValidationReason.EMPTY_IP -> R.string.validation_ip_empty
        ValidationReason.INVALID_IP -> R.string.validation_ip_invalid
        ValidationReason.EMPTY_PORT -> R.string.validation_port_empty
        ValidationReason.INVALID_PORT -> R.string.validation_port_invalid
    }

    fun qrErrorReasonRes(reason: QrErrorReason): Int = when (reason) {
        QrErrorReason.EMPTY -> R.string.qr_error_empty
        QrErrorReason.UNSUPPORTED_FORMAT -> R.string.qr_error_unsupported_format
        QrErrorReason.INVALID_FORMAT -> R.string.qr_error_invalid_format
        QrErrorReason.BAD_URI -> R.string.qr_error_bad_uri
        QrErrorReason.UNSUPPORTED_VERSION -> R.string.qr_error_unsupported_version
        QrErrorReason.MISSING_HOST -> R.string.qr_error_missing_ip
        QrErrorReason.INVALID_HOST -> R.string.qr_error_invalid_ip
        QrErrorReason.MISSING_PORT -> R.string.qr_error_missing_port
        QrErrorReason.INVALID_PORT -> R.string.qr_error_invalid_port
        QrErrorReason.INVALID_HOST_PORT_FORMAT -> R.string.qr_error_invalid_hostport_format
    }

    fun serverErrorCodeRes(code: ServerErrorCode): Int = when (code) {
        ServerErrorCode.BUSY -> R.string.error_server_busy
        ServerErrorCode.UNSUPPORTED_AUDIO -> R.string.error_server_unsupported_audio
        ServerErrorCode.VIRTUAL_MIC_UNAVAILABLE -> R.string.error_server_virtual_mic_unavailable
        ServerErrorCode.BAD_HELLO -> R.string.error_server_bad_hello
        ServerErrorCode.PROTOCOL_ERROR -> R.string.error_server_protocol_error
        ServerErrorCode.TIMEOUT -> R.string.error_server_timeout
        ServerErrorCode.INTERNAL_ERROR -> R.string.error_server_internal_error
        ServerErrorCode.UNSUPPORTED_FEATURE -> R.string.error_server_unsupported_feature
        ServerErrorCode.PC_AUDIO_UNAVAILABLE -> R.string.error_pc_audio_unavailable
    }

    fun protocolErrorRes(kind: ProtocolErrorKind): Int = when (kind) {
        ProtocolErrorKind.SHORT_HEADER -> R.string.error_protocol_short_header
        ProtocolErrorKind.BAD_MAGIC -> R.string.error_protocol_bad_magic
        ProtocolErrorKind.UNSUPPORTED_VERSION -> R.string.error_protocol_unsupported_version
        ProtocolErrorKind.UNKNOWN_TYPE -> R.string.error_protocol_unknown_type
        ProtocolErrorKind.PAYLOAD_TOO_LARGE -> R.string.error_protocol_payload_too_large
        ProtocolErrorKind.TOO_LARGE_LENGTH -> R.string.error_protocol_too_large_length
        ProtocolErrorKind.LENGTH_MISMATCH -> R.string.error_protocol_length_mismatch
        ProtocolErrorKind.BAD_AUDIO_SIZE -> R.string.error_protocol_bad_audio_size
        ProtocolErrorKind.BAD_SPEAKER_SIZE -> R.string.error_protocol_bad_speaker_size
        ProtocolErrorKind.BAD_PC_AUDIO_SIZE -> R.string.error_protocol_bad_pc_audio_size
        ProtocolErrorKind.BAD_SPEAKER_STATUS -> R.string.error_protocol_bad_speaker_status
        ProtocolErrorKind.FEATURE_NOT_NEGOTIATED -> R.string.error_protocol_feature_not_negotiated
    }

    /** Localized message for an update check/download/install failure. */
    fun updateErrorMessage(error: UpdateError): UiMessage = when (error) {
        UpdateError.NETWORK -> UiMessage.Res(R.string.update_error_network)
        UpdateError.INVALID_RESPONSE -> UiMessage.Res(R.string.update_error_invalid_response)
        UpdateError.NO_APK_ASSET -> UiMessage.Res(R.string.update_error_no_apk)
        UpdateError.NO_CHECKSUM -> UiMessage.Res(R.string.update_error_no_checksum)
        UpdateError.CHECKSUM_MISMATCH -> UiMessage.Res(R.string.update_error_checksum_mismatch)
        UpdateError.DOWNLOAD_FAILED -> UiMessage.Res(R.string.update_error_download)
        UpdateError.INSTALL_PERMISSION_REQUIRED -> UiMessage.Res(R.string.update_error_install_permission)
        UpdateError.NO_INSTALLER -> UiMessage.Res(R.string.update_error_no_installer)
        UpdateError.UNKNOWN -> UiMessage.Res(R.string.update_error_unknown)
    }

    /** Localized message for a PC sound (speaker) failure. */
    fun speakerErrorMessage(error: PcSpeakerError): UiMessage = when (error) {
        is PcSpeakerError.KnownCode -> UiMessage.Res(serverErrorCodeRes(error.code))
        is PcSpeakerError.ServerMessage -> UiMessage.Raw(error.text)
        PcSpeakerError.Unknown -> UiMessage.Res(R.string.error_pc_audio_failed)
        PcSpeakerError.Timeout -> UiMessage.Res(R.string.error_pc_audio_timeout)
        PcSpeakerError.PlayerError -> UiMessage.Res(R.string.error_pc_audio_playback)
    }

    /** Localized message for a camera/video failure. */
    fun videoErrorMessage(error: VideoError): UiMessage = when (error) {
        is VideoError.ServerCode -> when (error.code) {
            VideoServerErrorCode.BUSY -> UiMessage.Res(R.string.error_video_busy)
            VideoServerErrorCode.NOT_CONNECTED -> UiMessage.Res(R.string.error_video_not_connected)
            VideoServerErrorCode.UNSUPPORTED_VIDEO -> UiMessage.Res(R.string.error_video_unsupported)
            VideoServerErrorCode.PROTOCOL_ERROR -> UiMessage.Res(R.string.error_video_protocol)
        }
        is VideoError.ServerMessage -> UiMessage.Raw(error.text)
        VideoError.Protocol -> UiMessage.Res(R.string.error_video_protocol)
        VideoError.ConnectFailed -> UiMessage.Res(R.string.error_video_connect)
        VideoError.ConnectTimeout -> UiMessage.Res(R.string.error_video_connect_timeout)
        VideoError.HandshakeTimeout -> UiMessage.Res(R.string.error_video_handshake_timeout)
        VideoError.ConnectionLost -> UiMessage.Res(R.string.error_video_connection_lost)
        VideoError.ServerClosed -> UiMessage.Res(R.string.error_video_server_closed)
        VideoError.ReadTimeout -> UiMessage.Res(R.string.error_video_read_timeout)
        VideoError.SendFailed -> UiMessage.Res(R.string.error_video_send)
        VideoError.CameraPermission -> UiMessage.Res(R.string.error_video_permission_denied)
        VideoError.CameraUnavailable -> UiMessage.Res(R.string.error_video_camera_unavailable)
        VideoError.CameraFailed -> UiMessage.Res(R.string.error_video_camera_failed)
        VideoError.Unknown -> UiMessage.Res(R.string.error_video_unknown)
    }

    fun validationMessage(reason: ValidationReason): UiMessage =
        UiMessage.Res(validationReasonRes(reason))

    fun qrErrorMessage(error: QrParseResult.Error): UiMessage {
        val res = qrErrorReasonRes(error.reason)
        return when (error.reason) {
            QrErrorReason.UNSUPPORTED_VERSION -> UiMessage.Res(res, listOf(error.detail.orEmpty()))
            else -> UiMessage.Res(res)
        }
    }

    /**
     * Known server error codes always use the app's localized string (the PC's message is ignored);
     * the server message is shown only for unknown codes.
     */
    fun serverRejectedMessage(error: ResolvedServerError, fallback: ServerErrorFallback): UiMessage {
        val code = error.code
        if (code != null) return UiMessage.Res(serverErrorCodeRes(code))
        val serverMessage = error.serverMessage
        if (serverMessage != null) return UiMessage.Raw(serverMessage)
        val res = when (fallback) {
            ServerErrorFallback.REJECTED -> R.string.error_server_rejected
            ServerErrorFallback.SERVER_ERROR -> R.string.error_server_generic
        }
        return UiMessage.Res(res)
    }

    fun sessionFailureMessage(failure: SessionFailure, context: Context): UiMessage = when (failure) {
        is SessionFailure.ServerRejected -> serverRejectedMessage(failure.error, failure.fallback)
        SessionFailure.ServerClosed -> UiMessage.Res(R.string.error_server_closed)
        SessionFailure.ServerClosedDuringHandshake -> UiMessage.Res(R.string.error_server_closed_during_connect)
        SessionFailure.InvalidServerResponse -> UiMessage.Res(R.string.error_invalid_server_response)
        SessionFailure.UnexpectedServerResponse -> UiMessage.Res(R.string.error_unexpected_server_response)
        SessionFailure.AudioInitFailed -> UiMessage.Res(R.string.error_audio_init_failed)
        is SessionFailure.Protocol -> {
            val res = protocolErrorRes(failure.kind)
            when (failure.kind) {
                ProtocolErrorKind.SHORT_HEADER,
                ProtocolErrorKind.BAD_MAGIC,
                ProtocolErrorKind.LENGTH_MISMATCH -> UiMessage.Res(res)

                ProtocolErrorKind.UNSUPPORTED_VERSION,
                ProtocolErrorKind.UNKNOWN_TYPE,
                ProtocolErrorKind.PAYLOAD_TOO_LARGE,
                ProtocolErrorKind.TOO_LARGE_LENGTH -> UiMessage.Res(res, listOf(failure.value ?: 0L))

                ProtocolErrorKind.BAD_AUDIO_SIZE,
                ProtocolErrorKind.BAD_PC_AUDIO_SIZE -> UiMessage.Res(
                    res,
                    listOf(failure.value ?: 0L, failure.secondValue ?: 0L)
                )

                ProtocolErrorKind.BAD_SPEAKER_SIZE,
                ProtocolErrorKind.BAD_SPEAKER_STATUS,
                ProtocolErrorKind.FEATURE_NOT_NEGOTIATED -> UiMessage.Res(
                    res,
                    listOf(failure.value ?: 0L)
                )
            }
        }
        SessionFailure.ConnectTimeout -> UiMessage.Res(R.string.error_connect_timeout)
        SessionFailure.HandshakeTimeout -> UiMessage.Res(R.string.error_handshake_timeout)
        SessionFailure.ConnectionRefused -> UiMessage.Res(R.string.error_connection_refused)
        SessionFailure.NoRoute -> UiMessage.Res(R.string.error_no_route)
        is SessionFailure.UnknownHost -> UiMessage.Res(R.string.error_host_not_found, listOf(failure.host))
        is SessionFailure.SocketError -> UiMessage.Res(
            R.string.error_socket,
            listOf(failure.detail?.takeIf { it.isNotBlank() } ?: context.getString(R.string.error_socket_generic))
        )
        is SessionFailure.ConnectFailed -> UiMessage.Res(
            R.string.error_connect_failed,
            listOf(failure.detail?.takeIf { it.isNotBlank() } ?: context.getString(R.string.error_network_interrupted))
        )
        is SessionFailure.NetworkError -> UiMessage.Res(
            R.string.error_network,
            listOf(failure.detail?.takeIf { it.isNotBlank() } ?: context.getString(R.string.error_network_interrupted))
        )
        is SessionFailure.GenericError -> UiMessage.Res(
            R.string.error_generic,
            listOf(failure.detail?.takeIf { it.isNotBlank() } ?: context.getString(R.string.error_unknown_generic))
        )
        SessionFailure.ConnectionLost -> UiMessage.Res(R.string.error_connection_lost)
        is SessionFailure.ConnectionError -> UiMessage.Res(
            R.string.error_connection_lost_detail,
            listOf(failure.detail?.takeIf { it.isNotBlank() } ?: context.getString(R.string.error_unknown_generic))
        )
        SessionFailure.ReadTimeout -> UiMessage.Res(R.string.error_read_timeout)
        SessionFailure.SendStateFailed -> UiMessage.Res(R.string.error_send_state)
        SessionFailure.SendAudioFailed -> UiMessage.Res(R.string.error_send_audio)
        SessionFailure.SendSpeakerFailed -> UiMessage.Res(R.string.error_send_speaker)
        is SessionFailure.MicReadFailed -> {
            val code = failure.code
            if (code != null) UiMessage.Res(R.string.error_mic_read_code, listOf(code))
            else UiMessage.Res(R.string.error_mic_read)
        }
    }
}
