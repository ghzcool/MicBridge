package com.micbridge.app

import android.app.Application
import android.content.Context
import android.os.Build
import androidx.lifecycle.AndroidViewModel
import com.micbridge.app.protocol.EndpointValidation
import com.micbridge.app.protocol.EndpointValidator
import com.micbridge.app.protocol.Protocol
import com.micbridge.app.protocol.QrParseResult
import com.micbridge.app.protocol.QrParser
import com.micbridge.app.session.MicBridgeSession
import com.micbridge.app.session.SessionFailure
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

enum class Screen { CONNECT, SCANNER, CONNECTED }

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
    val scannerMessage: UiMessage? = null
)

class MicBridgeViewModel(application: Application) : AndroidViewModel(application) {

    private val prefs = application.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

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

    // ---------------------------------------------------------------- connection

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
        _state.update {
            it.copy(
                ip = valid.ip,
                port = valid.port.toString(),
                connecting = true,
                connected = false,
                statusMessage = null,
                statusIsError = false,
                micActive = false,
                page = 0
            )
        }
        _level.value = 0f

        val deviceName = (Build.MODEL ?: "").trim().ifEmpty { "Android" }
        var created: MicBridgeSession? = null
        val listener = object : MicBridgeSession.Listener {
            override fun onEstablished(serverName: String, virtualMic: String) {
                if (session !== created) return
                saveEndpoint(valid.ip, valid.port)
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
                        scannerMessage = null
                    )
                }
            }

            override fun onClosed(failure: SessionFailure?, isError: Boolean) {
                if (session !== created) return
                session = null
                _level.value = 0f
                val message = failure?.let {
                    Localization.sessionFailureMessage(it, getApplication())
                }
                _state.update {
                    it.copy(
                        screen = Screen.CONNECT,
                        connecting = false,
                        connected = false,
                        micActive = false,
                        page = 0,
                        statusMessage = message,
                        statusIsError = isError && message != null,
                        scannerMessage = null
                    )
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
        }
        val newSession = MicBridgeSession(valid.ip, valid.port, deviceName, listener)
        created = newSession
        session = newSession
        newSession.start()
    }

    /** User disconnect: STATE 0 (if needed), BYE, return to the connection screen. */
    fun disconnect() {
        val active = session
        session = null
        active?.disconnectByUser()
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
                scannerMessage = null
            )
        }
    }

    /** App moved to background (Activity onStop): close session, microphone off. */
    fun onEnterBackground() {
        val s = _state.value
        val hasWork = session != null || s.connecting || s.connected || s.screen != Screen.CONNECT
        if (!hasWork) return
        val active = session
        session = null
        active?.disconnectByUser()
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
                scannerMessage = null
            )
        }
    }

    // ---------------------------------------------------------------- microphone and pages

    fun setMicActive(active: Boolean) {
        if (!_state.value.connected) return
        val s = session ?: return
        s.setMicActive(active)
    }

    fun toggleMic() {
        setMicActive(!_state.value.micActive)
    }

    /** Switching the pager page always turns the microphone off. */
    fun onPageChanged(page: Int) {
        val s = _state.value
        if (s.screen != Screen.CONNECTED || s.page == page) return
        if (s.micActive) {
            session?.setMicActive(false)
        }
        _state.update { it.copy(page = page, micActive = false) }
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

    override fun onCleared() {
        val active = session
        session = null
        active?.disconnectByUser()
        super.onCleared()
    }

    private companion object {
        const val PREFS_NAME = "micbridge_prefs"
        const val KEY_IP = "last_ip"
        const val KEY_PORT = "last_port"
        const val INVALID_QR_THROTTLE_MS = 1500L
    }
}
