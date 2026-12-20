package com.micbridge.app

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import com.micbridge.app.update.UpdateState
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
    val updateState: StateFlow<UpdateState> = controller.updateState

    fun onConnectScreenShown() = controller.onConnectScreenShown()
    fun onConnectScreenResumed() = controller.onConnectScreenResumed()
    fun checkForUpdates() = controller.checkForUpdates()
    fun downloadAndInstallUpdate() = controller.downloadAndInstallUpdate()
    fun cancelUpdateDownload() = controller.cancelUpdateDownload()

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

    fun openCameraScreen() = controller.openCameraScreen()
    fun closeCameraScreen() = controller.closeCameraScreen()
    fun onCameraScreenLeft() = controller.onCameraScreenLeft()
    fun onAppStopped() = controller.onAppStopped()
    fun startCamera() = controller.startCamera()
    fun stopCamera() = controller.stopCamera()
    fun onVideoFrame(jpeg: ByteArray, width: Int, height: Int, ptsMs: Long) =
        controller.onVideoFrame(jpeg, width, height, ptsMs)
    fun onVideoCameraPermissionDenied() = controller.onVideoCameraPermissionDenied()
    fun onVideoCameraUnavailable() = controller.onVideoCameraUnavailable()
    fun onVideoCameraFailed() = controller.onVideoCameraFailed()
}
