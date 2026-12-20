package com.micbridge.app.video

/** Structured video failures; mapped to localized string resources in the Android layer. */
sealed interface VideoError {
    data class ServerCode(val code: VideoServerErrorCode) : VideoError
    data class ServerMessage(val text: String) : VideoError
    data object Protocol : VideoError
    data object ConnectFailed : VideoError
    data object ConnectTimeout : VideoError
    data object HandshakeTimeout : VideoError
    data object ConnectionLost : VideoError
    data object ServerClosed : VideoError
    data object ReadTimeout : VideoError
    data object SendFailed : VideoError
    data object CameraPermission : VideoError
    data object CameraUnavailable : VideoError
    data object CameraFailed : VideoError
    data object Unknown : VideoError
}

/** UI state of the camera/video session. */
sealed interface VideoState {
    data object Idle : VideoState
    data object Connecting : VideoState
    data object Streaming : VideoState
    data class Error(val error: VideoError) : VideoState
    data object Unsupported : VideoState
}

sealed interface VideoEvent {
    data class Reset(val supported: Boolean) : VideoEvent
    data object Start : VideoEvent
    data object Connected : VideoEvent
    data class Failed(val error: VideoError) : VideoEvent
    data object Stopped : VideoEvent
}

/** Pure state reducer for camera/video lifecycle transitions. */
object VideoStateMachine {
    fun reduce(state: VideoState, event: VideoEvent): VideoState = when (event) {
        is VideoEvent.Reset -> if (event.supported) VideoState.Idle else VideoState.Unsupported
        VideoEvent.Start -> when (state) {
            VideoState.Idle, is VideoState.Error -> VideoState.Connecting
            else -> state
        }
        VideoEvent.Connected -> if (state == VideoState.Connecting) VideoState.Streaming else state
        is VideoEvent.Failed -> when (state) {
            VideoState.Connecting, VideoState.Streaming -> VideoState.Error(event.error)
            else -> state
        }
        VideoEvent.Stopped -> when (state) {
            VideoState.Unsupported -> VideoState.Unsupported
            else -> VideoState.Idle
        }
    }
}
