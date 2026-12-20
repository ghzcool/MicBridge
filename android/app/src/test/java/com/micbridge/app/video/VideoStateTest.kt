package com.micbridge.app.video

import org.junit.Assert.assertEquals
import org.junit.Test

class VideoStateTest {

    @Test
    fun resetReflectsServerSupport() {
        assertEquals(
            VideoState.Idle,
            VideoStateMachine.reduce(VideoState.Streaming, VideoEvent.Reset(true))
        )
        assertEquals(
            VideoState.Unsupported,
            VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Reset(false))
        )
        assertEquals(
            VideoState.Unsupported,
            VideoStateMachine.reduce(VideoState.Error(VideoError.Unknown), VideoEvent.Reset(false))
        )
    }

    @Test
    fun startConnectsOnlyFromIdleOrError() {
        assertEquals(VideoState.Connecting, VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Start))
        assertEquals(
            VideoState.Connecting,
            VideoStateMachine.reduce(VideoState.Error(VideoError.ServerCode(VideoServerErrorCode.BUSY)), VideoEvent.Start)
        )
        assertEquals(VideoState.Connecting, VideoStateMachine.reduce(VideoState.Connecting, VideoEvent.Start))
        assertEquals(VideoState.Streaming, VideoStateMachine.reduce(VideoState.Streaming, VideoEvent.Start))
        assertEquals(VideoState.Unsupported, VideoStateMachine.reduce(VideoState.Unsupported, VideoEvent.Start))
    }

    @Test
    fun ackOkMovesConnectingToStreaming() {
        assertEquals(
            VideoState.Streaming,
            VideoStateMachine.reduce(VideoState.Connecting, VideoEvent.Connected)
        )
        assertEquals(VideoState.Idle, VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Connected))
        assertEquals(VideoState.Streaming, VideoStateMachine.reduce(VideoState.Streaming, VideoEvent.Connected))
        assertEquals(VideoState.Unsupported, VideoStateMachine.reduce(VideoState.Unsupported, VideoEvent.Connected))
    }

    @Test
    fun failuresApplyWhileConnectingOrStreaming() {
        val error = VideoError.ServerCode(VideoServerErrorCode.BUSY)
        assertEquals(
            VideoState.Error(error),
            VideoStateMachine.reduce(VideoState.Connecting, VideoEvent.Failed(error))
        )
        assertEquals(
            VideoState.Error(error),
            VideoStateMachine.reduce(VideoState.Streaming, VideoEvent.Failed(error))
        )
        // Stale failures must not overwrite idle/unsupported/error states.
        assertEquals(VideoState.Idle, VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Failed(error)))
        assertEquals(
            VideoState.Unsupported,
            VideoStateMachine.reduce(VideoState.Unsupported, VideoEvent.Failed(error))
        )
        val previous = VideoState.Error(VideoError.ConnectFailed)
        assertEquals(previous, VideoStateMachine.reduce(previous, VideoEvent.Failed(error)))
    }

    @Test
    fun stopReturnsToIdleExceptUnsupported() {
        assertEquals(VideoState.Idle, VideoStateMachine.reduce(VideoState.Connecting, VideoEvent.Stopped))
        assertEquals(VideoState.Idle, VideoStateMachine.reduce(VideoState.Streaming, VideoEvent.Stopped))
        assertEquals(
            VideoState.Idle,
            VideoStateMachine.reduce(VideoState.Error(VideoError.ConnectionLost), VideoEvent.Stopped)
        )
        assertEquals(VideoState.Idle, VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Stopped))
        assertEquals(VideoState.Unsupported, VideoStateMachine.reduce(VideoState.Unsupported, VideoEvent.Stopped))
    }

    @Test
    fun fullLifecycleSequence() {
        var state: VideoState = VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Reset(true))
        assertEquals(VideoState.Idle, state)
        state = VideoStateMachine.reduce(state, VideoEvent.Start)
        assertEquals(VideoState.Connecting, state)
        state = VideoStateMachine.reduce(state, VideoEvent.Connected)
        assertEquals(VideoState.Streaming, state)
        state = VideoStateMachine.reduce(state, VideoEvent.Failed(VideoError.ReadTimeout))
        assertEquals(VideoState.Error(VideoError.ReadTimeout), state)
        state = VideoStateMachine.reduce(state, VideoEvent.Start)
        assertEquals(VideoState.Connecting, state)
        state = VideoStateMachine.reduce(state, VideoEvent.Stopped)
        assertEquals(VideoState.Idle, state)
    }
}
