package com.micbridge.app

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import kotlinx.coroutines.flow.StateFlow

/**
 * Activity-scoped facade over the application-scoped [MicBridgeController].
 * Survives configuration changes; the controller keeps session state across Activity recreation.
 */
class MicBridgeViewModel(application: Application) : AndroidViewModel(application) {

    private val controller: MicBridgeController =
        (application as MicBridgeApplication).controller

    val state: StateFlow<UiState> = controller.state
    val level: StateFlow<Float> = controller.level

    fun onIpChange(value: String) = controller.onIpChange(value)
    fun onPortChange(value: String) = controller.onPortChange(value)
    fun prepareConnect(): Boolean = controller.prepareConnect()
    fun connect() = controller.connect()
    fun disconnect() = controller.disconnect()
    fun setMicActive(active: Boolean) = controller.setMicActive(active)
    fun toggleMic() = controller.toggleMic()
    fun togglePcSpeaker() = controller.togglePcSpeaker()
    fun onPageChanged(page: Int) = controller.onPageChanged(page)
    fun onMicPermissionDenied() = controller.onMicPermissionDenied()
    fun onCameraPermissionDenied() = controller.onCameraPermissionDenied()
    fun openScanner() = controller.openScanner()
    fun cancelScanner() = controller.cancelScanner()
    fun onQrScanned(raw: String) = controller.onQrScanned(raw)
}
