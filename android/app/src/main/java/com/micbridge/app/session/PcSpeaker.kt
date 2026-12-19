package com.micbridge.app.session

import com.micbridge.app.protocol.ResolvedServerError
import com.micbridge.app.protocol.ServerErrorCode

/**
 * Parsed SPEAKER_STATUS payload. [error] is non-null only when the server reported an error;
 * [enabled] is the effective playback state (always false when an error is present).
 */
data class SpeakerStatus(
    val enabled: Boolean,
    val error: ResolvedServerError?
)

/** Localizable description of a PC sound failure. */
sealed interface PcSpeakerError {
    data class KnownCode(val code: ServerErrorCode) : PcSpeakerError
    data class ServerMessage(val text: String) : PcSpeakerError
    data object Unknown : PcSpeakerError
    data object Timeout : PcSpeakerError
    data object PlayerError : PcSpeakerError
}

/** Pure UI state of the "PC sound" mode (server-authoritative with a pending request). */
data class PcSpeakerState(
    val supported: Boolean = false,
    val enabled: Boolean = false,
    val pending: Boolean = false,
    val pendingTarget: Boolean = false,
    val requestId: Int = 0,
    val error: PcSpeakerError? = null
)

data class PcSpeakerRequest(
    val state: PcSpeakerState,
    val target: Boolean
)

data class PcSpeakerPlayerErrorResult(
    val state: PcSpeakerState,
    val sendSpeakerOff: Boolean
)

/** Pure state machine for the PC sound toggle/pending/error logic (unit-tested on the JVM). */
object PcSpeakerMachine {
    fun established(supported: Boolean): PcSpeakerState = PcSpeakerState(supported = supported)

    /** User pressed the PC sound button. Returns null when unsupported or a request is already pending. */
    fun requestToggle(state: PcSpeakerState): PcSpeakerRequest? {
        if (!state.supported || state.pending) return null
        val target = !state.enabled
        val next = state.copy(
            pending = true,
            pendingTarget = target,
            requestId = state.requestId + 1,
            error = null
        )
        return PcSpeakerRequest(next, target)
    }

    /** Handles SPEAKER_STATUS from the server (both replies and panel-initiated changes). */
    fun status(state: PcSpeakerState, status: SpeakerStatus): PcSpeakerState {
        if (!state.supported) return state
        val error = status.error
        if (error != null) {
            return state.copy(
                enabled = false,
                pending = false,
                pendingTarget = false,
                requestId = state.requestId + 1,
                error = mapError(error)
            )
        }
        // A local playback error must survive the server's confirmatory enabled:false reply.
        val keepLocalError = if (!status.enabled && state.error == PcSpeakerError.PlayerError) {
            PcSpeakerError.PlayerError
        } else {
            null
        }
        return state.copy(
            enabled = status.enabled,
            pending = false,
            pendingTarget = status.enabled,
            requestId = state.requestId + 1,
            error = keepLocalError
        )
    }

    /** 3-second timeout for the pending request; stale timeouts are ignored. */
    fun timeout(state: PcSpeakerState, requestId: Int): PcSpeakerState? {
        if (!state.pending || state.requestId != requestId) return null
        return state.copy(
            pending = false,
            pendingTarget = state.enabled,
            requestId = state.requestId + 1,
            error = PcSpeakerError.Timeout
        )
    }

    /** AudioTrack initialization/playback failure: turn the mode off and ask the server to stop too. */
    fun playerError(state: PcSpeakerState): PcSpeakerPlayerErrorResult {
        if (!state.supported) return PcSpeakerPlayerErrorResult(state, sendSpeakerOff = false)
        val sendOff = state.enabled || state.pending || state.pendingTarget
        val next = state.copy(
            enabled = false,
            pending = false,
            pendingTarget = false,
            requestId = state.requestId + 1,
            error = PcSpeakerError.PlayerError
        )
        return PcSpeakerPlayerErrorResult(next, sendOff)
    }

    private fun mapError(resolved: ResolvedServerError): PcSpeakerError {
        val code = resolved.code
        if (code != null) return PcSpeakerError.KnownCode(code)
        val message = resolved.serverMessage
        if (message != null) return PcSpeakerError.ServerMessage(message)
        return PcSpeakerError.Unknown
    }
}
