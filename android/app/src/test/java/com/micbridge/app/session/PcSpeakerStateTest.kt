package com.micbridge.app.session

import com.micbridge.app.protocol.ResolvedServerError
import com.micbridge.app.protocol.ServerErrorCode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class PcSpeakerStateTest {

    private fun statusOn() = SpeakerStatus(enabled = true, error = null)
    private fun statusOff() = SpeakerStatus(enabled = false, error = null)

    @Test
    fun establishedUnsupportedIgnoresRequests() {
        val state = PcSpeakerMachine.established(false)
        assertFalse(state.supported)
        assertFalse(state.enabled)
        assertNull(PcSpeakerMachine.requestToggle(state))
        // Status frames cannot enable the mode when it was not negotiated.
        assertEquals(state, PcSpeakerMachine.status(state, statusOn()))
    }

    @Test
    fun requestTurnOnSetsPendingWithoutEnabling() {
        val state = PcSpeakerMachine.established(true)
        val request = PcSpeakerMachine.requestToggle(state)
        assertNotNull(request)
        assertTrue(request!!.target)
        val next = request.state
        assertTrue(next.pending)
        assertTrue(next.pendingTarget)
        assertFalse(next.enabled)
        assertEquals(state.requestId + 1, next.requestId)
        assertNull(next.error)
    }

    @Test
    fun repeatedRequestWhilePendingIsIgnored() {
        val pending = PcSpeakerMachine.requestToggle(PcSpeakerMachine.established(true))!!.state
        assertNull(PcSpeakerMachine.requestToggle(pending))
    }

    @Test
    fun statusEnabledStartsPlaybackAndClearsPending() {
        val pending = PcSpeakerMachine.requestToggle(PcSpeakerMachine.established(true))!!.state
        val confirmed = PcSpeakerMachine.status(pending, statusOn())
        assertFalse(confirmed.pending)
        assertTrue(confirmed.enabled)
        assertTrue(confirmed.pendingTarget)
        assertNull(confirmed.error)
        assertEquals(pending.requestId + 1, confirmed.requestId)
    }

    @Test
    fun serverInitiatedEnableWithoutPendingWorks() {
        val idle = PcSpeakerMachine.established(true)
        val enabled = PcSpeakerMachine.status(idle, statusOn())
        assertTrue(enabled.enabled)
        assertFalse(enabled.pending)
        assertNull(enabled.error)
    }

    @Test
    fun toggleOffThenStatusOffDisables() {
        var state = PcSpeakerMachine.status(PcSpeakerMachine.established(true), statusOn())
        val request = PcSpeakerMachine.requestToggle(state)!!
        assertFalse(request.target)
        assertTrue(request.state.pending)
        assertTrue(request.state.enabled) // still confirmed on until the server answers
        state = PcSpeakerMachine.status(request.state, statusOff())
        assertFalse(state.enabled)
        assertFalse(state.pending)
        assertFalse(state.pendingTarget)
        assertNull(state.error)
        assertFalse(state.requestId == request.state.requestId)
    }

    @Test
    fun serverInitiatedDisableStopsPlayback() {
        val enabled = PcSpeakerMachine.status(PcSpeakerMachine.established(true), statusOn())
        val disabled = PcSpeakerMachine.status(enabled, statusOff())
        assertFalse(disabled.enabled)
        assertFalse(disabled.pending)
        assertNull(disabled.error)
    }

    @Test
    fun statusErrorTurnsOffAndMapsKnownCodeIgnoringMessage() {
        val enabled = PcSpeakerMachine.status(PcSpeakerMachine.established(true), statusOn())
        val resolved = ResolvedServerError(ServerErrorCode.PC_AUDIO_UNAVAILABLE, null)
        val next = PcSpeakerMachine.status(
            enabled,
            SpeakerStatus(enabled = false, error = resolved)
        )
        assertFalse(next.enabled)
        assertFalse(next.pending)
        assertEquals(PcSpeakerError.KnownCode(ServerErrorCode.PC_AUDIO_UNAVAILABLE), next.error)
    }

    @Test
    fun statusErrorMapsUnknownCodeWithOrWithoutMessage() {
        val base = PcSpeakerMachine.established(true)
        val withMessage = PcSpeakerMachine.status(
            base,
            SpeakerStatus(false, ResolvedServerError(null, "Capture failed"))
        )
        assertEquals(PcSpeakerError.ServerMessage("Capture failed"), withMessage.error)
        val withoutMessage = PcSpeakerMachine.status(
            base,
            SpeakerStatus(false, ResolvedServerError(null, null))
        )
        assertEquals(PcSpeakerError.Unknown, withoutMessage.error)
    }

    @Test
    fun timeoutResetsPendingAndKeepsConfirmedState() {
        val pendingOn = PcSpeakerMachine.requestToggle(PcSpeakerMachine.established(true))!!.state
        val timedOut = PcSpeakerMachine.timeout(pendingOn, pendingOn.requestId)
        assertNotNull(timedOut)
        assertFalse(timedOut!!.pending)
        assertFalse(timedOut.enabled)
        assertEquals(PcSpeakerError.Timeout, timedOut.error)
        assertTrue(timedOut.requestId > pendingOn.requestId)

        val enabled = PcSpeakerMachine.status(PcSpeakerMachine.established(true), statusOn())
        val pendingOff = PcSpeakerMachine.requestToggle(enabled)!!.state
        val timedOutOff = PcSpeakerMachine.timeout(pendingOff, pendingOff.requestId)!!
        assertFalse(timedOutOff.pending)
        assertTrue(timedOutOff.enabled) // confirmed state is preserved
        assertEquals(PcSpeakerError.Timeout, timedOutOff.error)
    }

    @Test
    fun staleTimeoutIsIgnored() {
        val pending = PcSpeakerMachine.requestToggle(PcSpeakerMachine.established(true))!!.state
        val staleId = pending.requestId - 1
        assertNull(PcSpeakerMachine.timeout(pending, staleId))

        val confirmed = PcSpeakerMachine.status(pending, statusOn())
        assertNull(PcSpeakerMachine.timeout(confirmed, pending.requestId))
    }

    @Test
    fun newRequestClearsPreviousError() {
        val pending = PcSpeakerMachine.requestToggle(PcSpeakerMachine.established(true))!!.state
        val timedOut = PcSpeakerMachine.timeout(pending, pending.requestId)!!
        assertEquals(PcSpeakerError.Timeout, timedOut.error)
        val retry = PcSpeakerMachine.requestToggle(timedOut)!!
        assertNull(retry.state.error)
        assertTrue(retry.state.pending)
    }

    @Test
    fun playerErrorTurnsOffAndRequestsSpeakerOff() {
        val enabled = PcSpeakerMachine.status(PcSpeakerMachine.established(true), statusOn())
        val result = PcSpeakerMachine.playerError(enabled)
        assertTrue(result.sendSpeakerOff)
        assertFalse(result.state.enabled)
        assertFalse(result.state.pending)
        assertEquals(PcSpeakerError.PlayerError, result.state.error)
        assertEquals(PcSpeakerError.PlayerError, result.state.error)
    }

    @Test
    fun playerErrorWorksWhenTurningOn() {
        val pending = PcSpeakerMachine.requestToggle(PcSpeakerMachine.established(true))!!.state
        val result = PcSpeakerMachine.playerError(pending)
        assertTrue(result.sendSpeakerOff)
        assertFalse(result.state.enabled)
        assertFalse(result.state.pending)
        assertEquals(PcSpeakerError.PlayerError, result.state.error)
    }

    @Test
    fun playerErrorDoesNotSendOffWhenIdleOrUnsupported() {
        assertFalse(PcSpeakerMachine.playerError(PcSpeakerMachine.established(true)).sendSpeakerOff)
        val unsupported = PcSpeakerMachine.established(false)
        val result = PcSpeakerMachine.playerError(unsupported)
        assertFalse(result.sendSpeakerOff)
        assertEquals(unsupported, result.state)
    }

    @Test
    fun playerErrorSurvivesConfirmatoryStatusOffButNotNewEnable() {
        val enabled = PcSpeakerMachine.status(PcSpeakerMachine.established(true), statusOn())
        val failed = PcSpeakerMachine.playerError(enabled).state
        val confirmedOff = PcSpeakerMachine.status(failed, statusOff())
        assertFalse(confirmedOff.enabled)
        assertEquals(PcSpeakerError.PlayerError, confirmedOff.error)

        val reenabled = PcSpeakerMachine.status(confirmedOff, statusOn())
        assertTrue(reenabled.enabled)
        assertNull(reenabled.error)
    }
}
