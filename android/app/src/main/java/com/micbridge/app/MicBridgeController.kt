package com.micbridge.app

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.util.Log
import androidx.core.content.ContextCompat
import com.micbridge.app.audio.PcAudioError
import com.micbridge.app.audio.PcAudioPlayer
import com.micbridge.app.protocol.EndpointValidation
import com.micbridge.app.protocol.EndpointValidator
import com.micbridge.app.protocol.Protocol
import com.micbridge.app.protocol.QrParseResult
import com.micbridge.app.protocol.QrParser
import com.micbridge.app.session.MicBridgeSession
import com.micbridge.app.session.PcSpeakerMachine
import com.micbridge.app.session.PcSpeakerState
import com.micbridge.app.session.SessionFailure
import com.micbridge.app.session.SpeakerStatus
import com.micbridge.app.update.UpdateManager
import com.micbridge.app.update.UpdateState
import com.micbridge.app.video.VideoError
import com.micbridge.app.video.VideoEvent
import com.micbridge.app.video.VideoSession
import com.micbridge.app.video.VideoState
import com.micbridge.app.video.VideoStateMachine
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

/**
 * Application-scoped controller: owns the active session, UI state, PC sound player and
 * foreground-service lifecycle. It outlives Activity/ViewModel recreation, so a session keeps
 * running in the background while [MicBridgeService] is in the foreground.
 */
class MicBridgeController(context: Context) {

    private val appContext = context.applicationContext
    private val prefs = appContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

    private val _state = MutableStateFlow(
        UiState(
            ip = prefs.getString(KEY_IP, "") ?: "",
            port = prefs.getInt(KEY_PORT, Protocol.DEFAULT_PORT).coerceIn(1, 65535).toString()
        )
    )
    val state: StateFlow<UiState> = _state.asStateFlow()

    private val _level = MutableStateFlow(0f)
    val level: StateFlow<Float> = _level.asStateFlow()

    private var session: MicBridgeSession? = null
    private var lastInvalidQr: String? = null
    private var lastInvalidQrAt = 0L

    // Camera/video session (app-scoped; video errors never affect the audio session)
    private var videoSession: VideoSession? = null
    private var videoHost: String = ""
    private var videoPort: Int = 0

    @Volatile
    private var videoFirstFrameLogged = false

    // PC sound ("speaker") state and playback
    private val speakerLock = Any()
    private var speakerState = PcSpeakerState()
    private val pcAudioPlayer = PcAudioPlayer { error -> onPcAudioPlayerError(error) }
    private val mainHandler = Handler(Looper.getMainLooper())

    @Volatile
    private var speakerTimeoutRunnable: Runnable? = null

    // GitHub Releases updater (app-scoped; available update persists across session/Activity changes)
    private val updateManager = UpdateManager(appContext) { isSessionActive() }
    val updateState: StateFlow<UpdateState> = updateManager.state

    // ---------------------------------------------------------------- updates

    /** Called once when the connection screen is shown; runs the silent automatic check. */
    fun onConnectScreenShown() = updateManager.checkAutomatically()

    /** Called on connection screen ON_RESUME (return from unknown-sources Settings). */
    fun onConnectScreenResumed() = updateManager.onAppResumed()

    fun checkForUpdates() = updateManager.checkManually()
    fun downloadAndInstallUpdate() = updateManager.downloadAndInstall()
    fun cancelUpdateDownload() = updateManager.cancelDownload()

    private fun isSessionActive(): Boolean =
        session != null || _state.value.connecting || _state.value.connected

    // ---------------------------------------------------------------- input fields

    fun onIpChange(value: String) {
        val filtered = value.filter { !it.isWhitespace() }.take(253)
        _state.update { it.copy(ip = filtered) }
        prefs.edit().putString(KEY_IP, filtered).apply()
    }

    fun onPortChange(value: String) {
        val filtered = value.filter { it in '0'..'9' }.take(5)
        _state.update { it.copy(port = filtered) }
        val parsed = filtered.toIntOrNull()
        if (parsed != null && parsed in 1..65535) {
            prefs.edit().putInt(KEY_PORT, parsed).apply()
        }
    }

    /**
     * Validates the IP/host and port before requesting permission or connecting.
     * Returns true when connecting may continue.
     */
    fun prepareConnect(): Boolean {
        val s = _state.value
        if (s.connecting || s.connected) return false
        return when (val v = EndpointValidator.validate(s.ip, s.port)) {
            is EndpointValidation.Invalid -> {
                setStatus(Localization.validationMessage(v.reason), isError = true)
                false
            }
            is EndpointValidation.Valid -> {
                setStatus(null, isError = false)
                true
            }
        }
    }

    // ---------------------------------------------------------------- connection and service

    fun connect() {
        val s = _state.value
        if (s.connecting || s.connected || session != null) return
        val valid = when (val v = EndpointValidator.validate(s.ip, s.port)) {
            is EndpointValidation.Invalid -> {
                setStatus(Localization.validationMessage(v.reason), true)
                return
            }
            is EndpointValidation.Valid -> v
        }
        saveEndpoint(valid.ip, valid.port)
        cancelSpeakerTimeout()
        pcAudioPlayer.stop()
        synchronized(speakerLock) { speakerState = PcSpeakerState() }
        stopVideoSession()
        videoHost = ""
        videoPort = 0
        _state.update {
            it.copy(
                ip = valid.ip,
                port = valid.port.toString(),
                connecting = true,
                connected = false,
                statusMessage = null,
                statusIsError = false,
                micActive = false,
                page = 0,
                speaker = PcSpeakerState(),
                videoSupported = false,
                video = VideoState.Idle
            )
        }
        _level.value = 0f
        // Must be started while the app is in the foreground (Connect button press).
        startSessionService()

        val deviceName = (Build.MODEL ?: "").trim().ifEmpty { "Android" }
        var created: MicBridgeSession? = null
        val listener = object : MicBridgeSession.Listener {
            override fun onEstablished(
                serverName: String,
                virtualMic: String,
                pcAudioSupported: Boolean,
                videoPort: Int
            ) {
                if (session !== created) return
                saveEndpoint(valid.ip, valid.port)
                cancelSpeakerTimeout()
                pcAudioPlayer.stop()
                videoHost = valid.ip
                this@MicBridgeController.videoPort = videoPort
                val videoSupported = videoPort > 0
                synchronized(speakerLock) {
                    if (session !== created) return
                    speakerState = PcSpeakerMachine.established(pcAudioSupported)
                    _state.update {
                        it.copy(
                            screen = Screen.CONNECTED,
                            connecting = false,
                            connected = true,
                            serverName = serverName,
                            virtualMic = virtualMic,
                            micActive = false,
                            page = 0,
                            statusMessage = null,
                            statusIsError = false,
                            scannerMessage = null,
                            speaker = speakerState,
                            videoSupported = videoSupported,
                            video = VideoStateMachine.reduce(VideoState.Idle, VideoEvent.Reset(videoSupported))
                        )
                    }
                }
            }

            override fun onClosed(failure: SessionFailure?, isError: Boolean) {
                if (session !== created) return
                session = null
                stopVideoSession()
                videoHost = ""
                videoPort = 0
                stopSessionService()
                cancelSpeakerTimeout()
                pcAudioPlayer.stop()
                _level.value = 0f
                val message = failure?.let {
                    Localization.sessionFailureMessage(it, appContext)
                }
                synchronized(speakerLock) {
                    speakerState = PcSpeakerState()
                    _state.update {
                        it.copy(
                            screen = Screen.CONNECT,
                            connecting = false,
                            connected = false,
                            micActive = false,
                            page = 0,
                            statusMessage = message,
                            statusIsError = isError && message != null,
                            scannerMessage = null,
                            speaker = speakerState,
                            videoSupported = false,
                            video = VideoState.Idle
                        )
                    }
                }
            }

            override fun onMicStateChanged(active: Boolean) {
                if (session !== created) return
                _state.update { it.copy(micActive = active) }
            }

            override fun onLevelChanged(level: Float) {
                if (session !== created) return
                _level.value = level
            }

            override fun onSpeakerStatus(status: SpeakerStatus) {
                if (session !== created) return
                handleSpeakerStatus(created ?: return, status)
            }

            override fun onPcAudio(frame: ByteArray) {
                if (session !== created) return
                pcAudioPlayer.enqueueFrame(frame)
            }
        }
        val newSession = MicBridgeSession(valid.ip, valid.port, deviceName, listener)
        created = newSession
        session = newSession
        newSession.start()
    }

    /** User disconnect: STATE 0 (if needed), SPEAKER 0 (if needed), BYE, stop service, return to connect. */
    fun disconnect() {
        val active = session
        session = null
        active?.disconnectByUser()
        stopVideoSession()
        videoHost = ""
        videoPort = 0
        stopSessionService()
        cancelSpeakerTimeout()
        pcAudioPlayer.stop()
        synchronized(speakerLock) { speakerState = PcSpeakerState() }
        _level.value = 0f
        _state.update {
            it.copy(
                screen = Screen.CONNECT,
                connecting = false,
                connected = false,
                micActive = false,
                page = 0,
                statusMessage = null,
                statusIsError = false,
                scannerMessage = null,
                speaker = PcSpeakerState(),
                videoSupported = false,
                video = VideoState.Idle
            )
        }
    }

    private fun startSessionService() {
        try {
            val intent = Intent(appContext, MicBridgeService::class.java)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                appContext.startForegroundService(intent)
            } else {
                appContext.startService(intent)
            }
        } catch (_: Exception) {
            // If the foreground service cannot be started the session still runs while visible.
        }
    }

    private fun stopSessionService() {
        try {
            appContext.stopService(Intent(appContext, MicBridgeService::class.java))
        } catch (_: Exception) {
        }
    }

    // ---------------------------------------------------------------- microphone, PC sound and pages

    fun setMicActive(active: Boolean) {
        if (!_state.value.connected) return
        val s = session ?: return
        s.setMicActive(active)
    }

    fun toggleMic() {
        setMicActive(!_state.value.micActive)
    }

    /**
     * User tapped the PC sound button. Ignored when the server did not negotiate pcAudio or while
     * a previous request is pending. The server confirms the new state via SPEAKER_STATUS.
     */
    fun togglePcSpeaker() {
        var activeSession: MicBridgeSession? = null
        var target = false
        var requestId = 0
        synchronized(speakerLock) {
            val s = _state.value
            if (!s.connected) return
            val sRef = session ?: return
            if (!speakerState.supported) return
            val request = PcSpeakerMachine.requestToggle(speakerState) ?: return
            speakerState = request.state
            target = request.target
            requestId = request.state.requestId
            activeSession = sRef
            _state.update { it.copy(speaker = speakerState) }
        }
        activeSession?.requestSpeaker(target)
        scheduleSpeakerTimeout(requestId)
    }

    /**
     * Switching the pager page always turns the microphone off. PC sound is independent and
     * keeps playing on other pages and while the app is in the background.
     */
    fun onPageChanged(page: Int) {
        val s = _state.value
        if (s.screen != Screen.CONNECTED || s.page == page) return
        if (s.micActive) {
            session?.setMicActive(false)
        }
        _state.update { it.copy(page = page, micActive = false) }
    }

    // ---------------------------------------------------------------- camera / video

    /** Opens the separate camera screen from the connected screen. */
    fun openCameraScreen() {
        val s = _state.value
        if (!s.connected || s.connecting || s.screen != Screen.CONNECTED) return
        _state.update { it.copy(screen = Screen.CAMERA) }
    }

    /** Back from the camera screen: stops the camera/video and returns to the connected screen. */
    fun closeCameraScreen() {
        stopVideo()
        val s = _state.value
        if (s.screen == Screen.CAMERA && s.connected) {
            _state.update { it.copy(screen = Screen.CONNECTED) }
        }
    }

    /** Leaving the camera screen by any route (composition disposed): stops video only. */
    fun onCameraScreenLeft() {
        stopVideo()
    }

    /** App went to background (Activity.onStop): camera stops, audio session continues. */
    fun onAppStopped() {
        stopVideo()
    }

    /** Starts the MBV1 video session and camera capture; ignored when unsupported or not connected. */
    fun startCamera() {
        val s = _state.value
        if (!s.connected || !s.videoSupported || videoPort <= 0) return
        if (videoSession != null) return
        if (s.video != VideoState.Idle && s.video !is VideoState.Error) return
        if (ContextCompat.checkSelfPermission(appContext, Manifest.permission.CAMERA) !=
            PackageManager.PERMISSION_GRANTED
        ) {
            _state.update { it.copy(video = VideoState.Error(VideoError.CameraPermission)) }
            return
        }
        val nextState = VideoStateMachine.reduce(s.video, VideoEvent.Start)
        if (nextState != VideoState.Connecting) return
        videoFirstFrameLogged = false
        _state.update { it.copy(video = nextState) }
        val host = videoHost.ifBlank { s.ip }
        val port = videoPort
        val deviceName = (Build.MODEL ?: "").trim().ifEmpty { "Android" }
        var created: VideoSession? = null
        val listener = object : VideoSession.Listener {
            override fun onReady() {
                if (videoSession !== created) return
                _state.update {
                    it.copy(video = VideoStateMachine.reduce(it.video, VideoEvent.Connected))
                }
            }

            override fun onFailed(error: VideoError) {
                if (videoSession !== created) return
                videoSession = null
                _state.update {
                    it.copy(video = VideoStateMachine.reduce(it.video, VideoEvent.Failed(error)))
                }
            }
        }
        val newSession = VideoSession(host, port, deviceName, listener)
        created = newSession
        videoSession = newSession
        newSession.start()
    }

    /** User stopped the camera ("Turn off camera"). */
    fun stopCamera() {
        stopVideo()
    }

    /** Stops the video session (sends BYE) and moves the video state to Idle (Unsupported stays). */
    fun stopVideo() {
        stopVideoSession()
        val s = _state.value
        val next = VideoStateMachine.reduce(s.video, VideoEvent.Stopped)
        if (next != s.video) {
            _state.update { it.copy(video = next) }
        }
    }

    private fun stopVideoSession() {
        val active = videoSession
        videoSession = null
        active?.stop()
    }

    /** JPEG frame from CameraX ImageAnalysis; forwarded to the video writer queue. */
    fun onVideoFrame(jpeg: ByteArray, width: Int, height: Int, ptsMs: Long) {
        val session = videoSession ?: return
        if (!videoFirstFrameLogged) {
            videoFirstFrameLogged = true
            Log.i("MicBridge", "video frame forwarded: ${width}x${height}, ${jpeg.size} bytes, pts=$ptsMs ms")
        }
        session.sendJpeg(ptsMs, width, height, jpeg)
    }

    fun onVideoCameraPermissionDenied() {
        stopVideoSession()
        _state.update { it.copy(video = VideoState.Error(VideoError.CameraPermission)) }
    }

    fun onVideoCameraUnavailable() {
        stopVideoSession()
        _state.update { it.copy(video = VideoState.Error(VideoError.CameraUnavailable)) }
    }

    fun onVideoCameraFailed() {
        stopVideoSession()
        _state.update { it.copy(video = VideoState.Error(VideoError.CameraFailed)) }
    }

    // ---------------------------------------------------------------- PC sound internals

    private fun handleSpeakerStatus(sessionRef: MicBridgeSession, status: SpeakerStatus) {
        var startPlayer = false
        var stopPlayer = false
        synchronized(speakerLock) {
            if (session !== sessionRef) return
            if (!speakerState.supported) return
            speakerState = PcSpeakerMachine.status(speakerState, status)
            startPlayer = speakerState.enabled
            stopPlayer = !speakerState.enabled
            _state.update { it.copy(speaker = speakerState) }
        }
        cancelSpeakerTimeout()
        if (startPlayer) {
            pcAudioPlayer.start()
        } else if (stopPlayer) {
            pcAudioPlayer.stop()
        }
    }

    private fun scheduleSpeakerTimeout(requestId: Int) {
        cancelSpeakerTimeout()
        val runnable = Runnable { onSpeakerTimeout(requestId) }
        speakerTimeoutRunnable = runnable
        mainHandler.postDelayed(runnable, Protocol.SPEAKER_STATUS_TIMEOUT_MS)
    }

    private fun cancelSpeakerTimeout() {
        speakerTimeoutRunnable?.let { mainHandler.removeCallbacks(it) }
        speakerTimeoutRunnable = null
    }

    private fun onSpeakerTimeout(requestId: Int) {
        synchronized(speakerLock) {
            val next = PcSpeakerMachine.timeout(speakerState, requestId) ?: return
            speakerState = next
            _state.update { it.copy(speaker = speakerState) }
        }
    }

    private fun onPcAudioPlayerError(@Suppress("UNUSED_PARAMETER") error: PcAudioError) {
        var sessionRef: MicBridgeSession? = null
        var sendOff = false
        synchronized(speakerLock) {
            if (!speakerState.supported) return
            val result = PcSpeakerMachine.playerError(speakerState)
            speakerState = result.state
            sendOff = result.sendSpeakerOff
            if (sendOff) sessionRef = session
            _state.update { it.copy(speaker = speakerState) }
        }
        cancelSpeakerTimeout()
        pcAudioPlayer.stop()
        if (sendOff) {
            sessionRef?.requestSpeaker(false)
        }
    }

    // ---------------------------------------------------------------- permissions and scanner

    fun onMicPermissionDenied() {
        setStatus(UiMessage.Res(R.string.error_mic_permission_denied), true)
    }

    fun onCameraPermissionDenied() {
        setStatus(UiMessage.Res(R.string.error_camera_permission_denied), true)
    }

    fun openScanner() {
        val s = _state.value
        if (s.connecting || s.connected || session != null) return
        lastInvalidQr = null
        _state.update {
            it.copy(
                screen = Screen.SCANNER,
                scannerMessage = null,
                statusMessage = null,
                statusIsError = false
            )
        }
    }

    fun cancelScanner() {
        _state.update { it.copy(screen = Screen.CONNECT, scannerMessage = null) }
    }

    fun onQrScanned(raw: String) {
        val s = _state.value
        if (s.screen != Screen.SCANNER) return
        when (val result = QrParser.parse(raw)) {
            is QrParseResult.Success -> {
                saveEndpoint(result.ip, result.port)
                _state.update {
                    it.copy(
                        screen = Screen.CONNECT,
                        ip = result.ip,
                        port = result.port.toString(),
                        statusMessage = UiMessage.Res(
                            R.string.status_qr_applied,
                            listOf(result.ip, result.port)
                        ),
                        statusIsError = false,
                        scannerMessage = null
                    )
                }
            }
            is QrParseResult.Error -> {
                val now = android.os.SystemClock.elapsedRealtime()
                if (raw == lastInvalidQr && now - lastInvalidQrAt < INVALID_QR_THROTTLE_MS) return
                lastInvalidQr = raw
                lastInvalidQrAt = now
                _state.update { it.copy(scannerMessage = Localization.qrErrorMessage(result)) }
            }
        }
    }

    // ---------------------------------------------------------------- helpers

    private fun setStatus(message: UiMessage?, isError: Boolean) {
        _state.update { it.copy(statusMessage = message, statusIsError = isError) }
    }

    private fun saveEndpoint(ip: String, port: Int) {
        prefs.edit().putString(KEY_IP, ip).putInt(KEY_PORT, port).apply()
    }

    private companion object {
        const val PREFS_NAME = "micbridge_prefs"
        const val KEY_IP = "last_ip"
        const val KEY_PORT = "last_port"
        const val INVALID_QR_THROTTLE_MS = 1500L
    }
}
