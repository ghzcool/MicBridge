package com.micbridge.app

import com.micbridge.app.protocol.ProtocolErrorKind
import com.micbridge.app.protocol.QrErrorReason
import com.micbridge.app.protocol.ResolvedServerError
import com.micbridge.app.protocol.ServerErrorCode
import com.micbridge.app.protocol.ServerErrorFallback
import com.micbridge.app.protocol.ServerErrorResolver
import com.micbridge.app.protocol.ValidationReason
import com.micbridge.app.session.PcSpeakerError
import com.micbridge.app.update.UpdateError
import com.micbridge.app.video.VideoError
import com.micbridge.app.video.VideoServerErrorCode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class LocalizationTest {

    private val knownCodes = mapOf(
        "busy" to ServerErrorCode.BUSY,
        "unsupported_audio" to ServerErrorCode.UNSUPPORTED_AUDIO,
        "virtual_mic_unavailable" to ServerErrorCode.VIRTUAL_MIC_UNAVAILABLE,
        "bad_hello" to ServerErrorCode.BAD_HELLO,
        "protocol_error" to ServerErrorCode.PROTOCOL_ERROR,
        "timeout" to ServerErrorCode.TIMEOUT,
        "internal_error" to ServerErrorCode.INTERNAL_ERROR,
        "unsupported_feature" to ServerErrorCode.UNSUPPORTED_FEATURE,
        "pc_audio_unavailable" to ServerErrorCode.PC_AUDIO_UNAVAILABLE
    )

    @Test
    fun wireCodesMapToKnownServerErrors() {
        assertEquals(knownCodes.size, ServerErrorCode.entries.size)
        for ((wire, expected) in knownCodes) {
            assertEquals(expected, ServerErrorCode.fromWire(wire))
            assertEquals(expected, ServerErrorCode.fromWire("  ${wire.uppercase()} "))
        }
    }

    @Test
    fun knownServerCodeIgnoresServerMessage() {
        for ((wire, code) in knownCodes) {
            val resolved = ServerErrorResolver.resolve(wire, "Localized PC text")
            assertEquals(code, resolved.code)
            assertNull("Server message must be ignored for known code $wire", resolved.serverMessage)
        }
    }

    @Test
    fun knownServerCodeWinsEvenWithoutMessage() {
        val resolved = ServerErrorResolver.resolve("busy", null)
        assertEquals(ServerErrorCode.BUSY, resolved.code)
        assertNull(resolved.serverMessage)
        val blank = ServerErrorResolver.resolve("busy", "   ")
        assertEquals(ServerErrorCode.BUSY, blank.code)
        assertNull(blank.serverMessage)
    }

    @Test
    fun unknownServerCodeUsesServerMessage() {
        val resolved = ServerErrorResolver.resolve("some_new_error", "  Server says hello  ")
        assertNull(resolved.code)
        assertEquals("Server says hello", resolved.serverMessage)
    }

    @Test
    fun unknownServerCodeWithoutMessageFallsBack() {
        assertNull(ServerErrorResolver.resolve("weird", "").serverMessage)
        assertNull(ServerErrorResolver.resolve("weird", "   ").serverMessage)
        assertNull(ServerErrorResolver.resolve(null, null).serverMessage)
        assertNull(ServerErrorResolver.resolve("", "  ").serverMessage)
    }

    @Test
    fun knownServerCodesMapToDistinctStringResources() {
        val ids = ServerErrorCode.entries.map { Localization.serverErrorCodeRes(it) }
        assertEquals(knownCodes.size, ids.toSet().size)
        assertTrue(ids.all { it != 0 })
        assertEquals(R.string.error_server_busy, Localization.serverErrorCodeRes(ServerErrorCode.BUSY))
        assertEquals(
            R.string.error_server_virtual_mic_unavailable,
            Localization.serverErrorCodeRes(ServerErrorCode.VIRTUAL_MIC_UNAVAILABLE)
        )
    }

    @Test
    fun serverRejectedMessagePrefersKnownCodeOverMessage() {
        for ((wire, code) in knownCodes) {
            val message = Localization.serverRejectedMessage(
                ResolvedServerError(code, "ignored"),
                ServerErrorFallback.REJECTED
            )
            val res = message as UiMessage.Res
            assertEquals(Localization.serverErrorCodeRes(code), res.resId)
            assertTrue(res.args.isEmpty())
            // Sanity: the resolver never carries the server message for known codes.
            val resolved = ServerErrorResolver.resolve(wire, "ignored")
            val fromResolved = Localization.serverRejectedMessage(resolved, ServerErrorFallback.REJECTED) as UiMessage.Res
            assertEquals(res, fromResolved)
        }
    }

    @Test
    fun serverRejectedUnknownCodeUsesRawServerMessage() {
        val msg = Localization.serverRejectedMessage(
            ResolvedServerError(null, "Custom error"),
            ServerErrorFallback.SERVER_ERROR
        )
        assertEquals(UiMessage.Raw("Custom error"), msg)
    }

    @Test
    fun serverRejectedUnknownCodeWithoutMessageUsesFallback() {
        val rejected = Localization.serverRejectedMessage(
            ResolvedServerError(null, null),
            ServerErrorFallback.REJECTED
        )
        assertEquals(UiMessage.Res(R.string.error_server_rejected), rejected)

        val generic = Localization.serverRejectedMessage(
            ResolvedServerError(null, null),
            ServerErrorFallback.SERVER_ERROR
        )
        assertEquals(UiMessage.Res(R.string.error_server_generic), generic)
        assertNotEquals(rejected, generic)
    }

    @Test
    fun validationReasonsMapToDistinctStringResources() {
        val ids = ValidationReason.entries.map { Localization.validationReasonRes(it) }
        assertEquals(ValidationReason.entries.size, ids.toSet().size)
        assertTrue(ids.all { it != 0 })
        assertEquals(
            UiMessage.Res(R.string.validation_port_invalid),
            Localization.validationMessage(ValidationReason.INVALID_PORT)
        )
    }

    @Test
    fun qrReasonsMapToDistinctStringResourcesAndArgs() {
        val ids = QrErrorReason.entries.map { Localization.qrErrorReasonRes(it) }
        assertEquals(QrErrorReason.entries.size, ids.toSet().size)
        assertTrue(ids.all { it != 0 })

        val version = Localization.qrErrorMessage(
            com.micbridge.app.protocol.QrParseResult.Error(QrErrorReason.UNSUPPORTED_VERSION, "2")
        )
        assertEquals(UiMessage.Res(R.string.qr_error_unsupported_version, listOf("2")), version)

        val plain = Localization.qrErrorMessage(
            com.micbridge.app.protocol.QrParseResult.Error(QrErrorReason.EMPTY)
        )
        assertEquals(UiMessage.Res(R.string.qr_error_empty), plain)
    }

    @Test
    fun protocolErrorKindsMapToDistinctStringResources() {
        val ids = ProtocolErrorKind.entries.map { Localization.protocolErrorRes(it) }
        assertEquals(ProtocolErrorKind.entries.size, ids.toSet().size)
        assertTrue(ids.all { it != 0 })
        for (kind in ProtocolErrorKind.entries) {
            assertTrue(kind.wire.isNotBlank())
            assertTrue(kind.wire.all { it in 'a'..'z' || it == '_' })
            assertNotNull(Localization.protocolErrorRes(kind))
        }
    }

    @Test
    fun speakerErrorsAreLocalized() {
        assertEquals(
            UiMessage.Res(R.string.error_pc_audio_unavailable),
            Localization.speakerErrorMessage(PcSpeakerError.KnownCode(ServerErrorCode.PC_AUDIO_UNAVAILABLE))
        )
        assertEquals(
            UiMessage.Res(R.string.error_server_busy),
            Localization.speakerErrorMessage(PcSpeakerError.KnownCode(ServerErrorCode.BUSY))
        )
        assertEquals(
            UiMessage.Raw("PC says no"),
            Localization.speakerErrorMessage(PcSpeakerError.ServerMessage("PC says no"))
        )
        assertEquals(
            UiMessage.Res(R.string.error_pc_audio_failed),
            Localization.speakerErrorMessage(PcSpeakerError.Unknown)
        )
        assertEquals(
            UiMessage.Res(R.string.error_pc_audio_timeout),
            Localization.speakerErrorMessage(PcSpeakerError.Timeout)
        )
        assertEquals(
            UiMessage.Res(R.string.error_pc_audio_playback),
            Localization.speakerErrorMessage(PcSpeakerError.PlayerError)
        )
        assertEquals(
            R.string.error_pc_audio_unavailable,
            Localization.serverErrorCodeRes(ServerErrorCode.PC_AUDIO_UNAVAILABLE)
        )
        assertEquals(
            R.string.error_server_unsupported_feature,
            Localization.serverErrorCodeRes(ServerErrorCode.UNSUPPORTED_FEATURE)
        )
    }

    @Test
    fun updateErrorsAreLocalized() {
        val expected = mapOf(
            UpdateError.NETWORK to R.string.update_error_network,
            UpdateError.INVALID_RESPONSE to R.string.update_error_invalid_response,
            UpdateError.NO_APK_ASSET to R.string.update_error_no_apk,
            UpdateError.NO_CHECKSUM to R.string.update_error_no_checksum,
            UpdateError.CHECKSUM_MISMATCH to R.string.update_error_checksum_mismatch,
            UpdateError.DOWNLOAD_FAILED to R.string.update_error_download,
            UpdateError.INSTALL_PERMISSION_REQUIRED to R.string.update_error_install_permission,
            UpdateError.NO_INSTALLER to R.string.update_error_no_installer,
            UpdateError.UNKNOWN to R.string.update_error_unknown
        )
        assertEquals(UpdateError.entries.size, expected.size)
        for ((error, res) in expected) {
            assertEquals(UiMessage.Res(res), Localization.updateErrorMessage(error))
        }
        assertEquals(UpdateError.entries.size, expected.values.toSet().size)
        assertTrue(expected.values.all { it != 0 })
    }

    @Test
    fun videoErrorsAreLocalized() {
        val serverCodes = mapOf(
            VideoServerErrorCode.BUSY to R.string.error_video_busy,
            VideoServerErrorCode.NOT_CONNECTED to R.string.error_video_not_connected,
            VideoServerErrorCode.UNSUPPORTED_VIDEO to R.string.error_video_unsupported,
            VideoServerErrorCode.PROTOCOL_ERROR to R.string.error_video_protocol
        )
        assertEquals(VideoServerErrorCode.entries.size, serverCodes.size)
        for ((code, res) in serverCodes) {
            assertEquals(
                UiMessage.Res(res),
                Localization.videoErrorMessage(VideoError.ServerCode(code))
            )
        }
        assertEquals(
            UiMessage.Raw("Server says no video"),
            Localization.videoErrorMessage(VideoError.ServerMessage("Server says no video"))
        )
        val errors = listOf(
            VideoError.Protocol to R.string.error_video_protocol,
            VideoError.ConnectFailed to R.string.error_video_connect,
            VideoError.ConnectTimeout to R.string.error_video_connect_timeout,
            VideoError.HandshakeTimeout to R.string.error_video_handshake_timeout,
            VideoError.ConnectionLost to R.string.error_video_connection_lost,
            VideoError.ServerClosed to R.string.error_video_server_closed,
            VideoError.ReadTimeout to R.string.error_video_read_timeout,
            VideoError.SendFailed to R.string.error_video_send,
            VideoError.CameraPermission to R.string.error_video_permission_denied,
            VideoError.CameraUnavailable to R.string.error_video_camera_unavailable,
            VideoError.CameraFailed to R.string.error_video_camera_failed,
            VideoError.Unknown to R.string.error_video_unknown
        )
        for ((error, res) in errors) {
            assertEquals(UiMessage.Res(res), Localization.videoErrorMessage(error))
        }
        val allRes = serverCodes.values + errors.map { it.second }
        // error_video_protocol is shared by ServerCode(PROTOCOL_ERROR) and VideoError.Protocol.
        assertEquals(allRes.size - 1, allRes.toSet().size)
        assertTrue(allRes.all { it != 0 })
    }
}
