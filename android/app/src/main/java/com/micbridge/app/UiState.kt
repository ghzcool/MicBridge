package com.micbridge.app

import com.micbridge.app.protocol.Protocol
import com.micbridge.app.session.PcSpeakerState
import com.micbridge.app.video.VideoState

enum class Screen { CONNECT, SCANNER, CONNECTED, CAMERA }

data class UiState(
    val screen: Screen = Screen.CONNECT,
    val ip: String = "",
    val port: String = Protocol.DEFAULT_PORT.toString(),
    val connecting: Boolean = false,
    val connected: Boolean = false,
    val serverName: String = "",
    val virtualMic: String = "",
    val micActive: Boolean = false,
    val page: Int = 0,
    val statusMessage: UiMessage? = null,
    val statusIsError: Boolean = false,
    val scannerMessage: UiMessage? = null,
    val speaker: PcSpeakerState = PcSpeakerState(),
    val videoSupported: Boolean = false,
    val video: VideoState = VideoState.Idle
)
