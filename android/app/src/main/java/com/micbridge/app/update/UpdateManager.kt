package com.micbridge.app.update

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.core.content.FileProvider
import com.micbridge.app.BuildConfig
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import java.io.File

/**
 * App-scoped update manager: checks GitHub Releases, downloads and verifies the APK,
 * then opens the system installer through FileProvider. Installation is never started while
 * a MicBridge session is active ([isSessionActive]); available state survives until the
 * connection screen is shown again.
 */
class UpdateManager(
    context: Context,
    private val currentVersionName: String = BuildConfig.VERSION_NAME,
    private val isSessionActive: () -> Boolean = { false }
) {
    private val appContext = context.applicationContext
    private val userAgent = "MicBridge/$currentVersionName"
    private val client = UpdateClient(appContext, userAgent)
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)

    private val _state = MutableStateFlow<UpdateState>(UpdateState.Idle)
    val state: StateFlow<UpdateState> = _state.asStateFlow()

    private var autoCheckStarted = false
    private var job: Job? = null
    private var pendingInstallAfterSettings = false

    private val currentVersion: AppVersion
        get() = parseVersion(currentVersionName) ?: AppVersion(0, 0, 0)

    private val updatesDir: File
        get() = File(appContext.cacheDir, UPDATES_DIR)

    /** Automatic check: once per app process when the connection screen is shown; errors are silent. */
    fun checkAutomatically() {
        if (autoCheckStarted) return
        autoCheckStarted = true
        val next = UpdateStateMachine.beginCheck(_state.value) ?: return
        _state.value = next
        launchCheck(manual = false)
    }

    /** Manual check from the button; errors are shown as localized Error state. */
    fun checkManually() {
        if (job?.isActive == true) return
        val next = UpdateStateMachine.beginCheck(_state.value) ?: return
        _state.value = next
        launchCheck(manual = true)
    }

    private fun launchCheck(manual: Boolean) {
        job?.cancel()
        job = scope.launch {
            try {
                val release = client.fetchLatestRelease()
                val current = currentVersion
                if (!isUpdateAvailable(current, release.version)) {
                    _state.value = UpdateStateMachine.checkUpToDate(current)
                    return@launch
                }
                val asset = selectApkAsset(release.assets, release.version)
                if (asset == null) {
                    _state.value = UpdateStateMachine.checkFailed(UpdateError.NO_APK_ASSET, manual)
                    return@launch
                }
                val checksum = resolveChecksum(release, asset)
                if (checksum == null) {
                    _state.value = UpdateStateMachine.checkFailed(UpdateError.NO_CHECKSUM, manual)
                    return@launch
                }
                _state.value = UpdateStateMachine.checkAvailable(release.version, asset, checksum)
            } catch (e: CancellationException) {
                throw e
            } catch (e: UpdateException) {
                _state.value = UpdateStateMachine.checkFailed(e.error, manual)
            } catch (_: Exception) {
                _state.value = UpdateStateMachine.checkFailed(UpdateError.UNKNOWN, manual)
            }
        }
    }

    /** Primary checksum source: asset.digest ("sha256:<hex>"); fallback: SHA256SUMS.txt. */
    private suspend fun resolveChecksum(release: ReleaseInfo, asset: ReleaseAsset): String? {
        parseDigest(asset.digest)?.let { return it }
        val sumsAsset = selectSumsAsset(release.assets) ?: return null
        if (!isAllowedGitHubUrl(sumsAsset.downloadUrl)) return null
        val text = client.fetchChecksums(sumsAsset.downloadUrl) ?: return null
        return findChecksum(text, asset.name)
    }

    /**
     * Downloads (or reuses a verified cached APK), verifies SHA-256 and opens the installer.
     * Also handles ReadyToInstall (retry install) and Error with a known release (retry download).
     */
    fun downloadAndInstall() {
        val st = _state.value
        when (st) {
            is UpdateState.ReadyToInstall -> {
                installOrRequestPermission(st)
                return
            }
            is UpdateState.Available, is UpdateState.Error -> Unit
            else -> return
        }
        if (job?.isActive == true) return
        val downloadState = UpdateStateMachine.beginDownload(st) as? UpdateState.Downloading ?: return
        _state.value = downloadState
        job = scope.launch {
            val version = downloadState.version
            val asset = downloadState.asset
            val checksum = downloadState.checksum
            val dir = updatesDir
            if (!dir.exists() && !dir.mkdirs()) {
                _state.value = UpdateStateMachine.downloadFailed(downloadState, UpdateError.DOWNLOAD_FAILED)
                return@launch
            }
            val apkFile = File(dir, cachedApkName(version))
            try {
                val cachedValid = apkFile.exists() && try {
                    sha256Hex(apkFile).equals(checksum, ignoreCase = true)
                } catch (_: Exception) {
                    false
                }
                if (!cachedValid) {
                    if (apkFile.exists()) apkFile.delete()
                    if (!isAllowedGitHubUrl(asset.downloadUrl)) {
                        _state.value = UpdateStateMachine.downloadFailed(downloadState, UpdateError.INVALID_RESPONSE)
                        return@launch
                    }
                    var lastPercent = -1
                    val result = client.downloadApk(
                        url = asset.downloadUrl,
                        destFile = apkFile,
                        expectedSha256 = checksum,
                        sizeHint = asset.size
                    ) { progress ->
                        val percent = formatProgressPercent(progress)
                        if (percent != lastPercent) {
                            lastPercent = percent
                            _state.value = UpdateStateMachine.downloadProgress(downloadState, progress)
                        }
                    }
                    when (result) {
                        DownloadResult.OK -> Unit
                        DownloadResult.CHECKSUM_MISMATCH -> {
                            apkFile.delete()
                            _state.value = UpdateStateMachine.downloadFailed(downloadState, UpdateError.CHECKSUM_MISMATCH)
                            return@launch
                        }
                        DownloadResult.NETWORK_ERROR -> {
                            apkFile.delete()
                            _state.value = UpdateStateMachine.downloadFailed(downloadState, UpdateError.DOWNLOAD_FAILED)
                            return@launch
                        }
                    }
                }
                val ready = UpdateStateMachine.downloadFinished(
                    UpdateStateMachine.downloadProgress(downloadState, 1f),
                    apkFile.absolutePath
                ) as? UpdateState.ReadyToInstall ?: return@launch
                _state.value = ready
                installOrRequestPermission(ready)
            } catch (e: CancellationException) {
                throw e
            } catch (_: Exception) {
                apkFile.delete()
                _state.value = UpdateStateMachine.downloadFailed(downloadState, UpdateError.DOWNLOAD_FAILED)
            }
        }
    }

    /** Cancels an in-flight download, removes the partial file and returns to Available. */
    fun cancelDownload() {
        val st = _state.value
        if (st !is UpdateState.Downloading) return
        job?.cancel()
        job = null
        _state.value = UpdateStateMachine.cancelDownload(st) ?: return
    }

    /** Called when the connection screen resumes (e.g. returning from unknown-sources Settings). */
    fun onAppResumed() {
        if (!pendingInstallAfterSettings) return
        if (isSessionActive()) return
        pendingInstallAfterSettings = false
        val granted = Build.VERSION.SDK_INT < Build.VERSION_CODES.O ||
            appContext.packageManager.canRequestPackageInstalls()
        if (!granted) return
        val st = _state.value
        val available = (st as? UpdateState.Error)?.available ?: return
        _state.value = available
        downloadAndInstall()
    }

    private fun installOrRequestPermission(ready: UpdateState.ReadyToInstall) {
        if (isSessionActive()) {
            // Installation is never started during an active session; keep ReadyToInstall for later.
            _state.value = ready
            return
        }
        val path = ready.apkFile
        val apkFile = if (path != null) File(path) else null
        if (apkFile == null || !apkFile.exists()) {
            _state.value = UpdateState.Error(
                UpdateError.DOWNLOAD_FAILED,
                UpdateState.Available(ready.version, ready.asset, ready.checksum)
            )
            return
        }
        val canInstall = Build.VERSION.SDK_INT < Build.VERSION_CODES.O ||
            appContext.packageManager.canRequestPackageInstalls()
        if (!canInstall) {
            pendingInstallAfterSettings = true
            _state.value = UpdateState.Error(
                UpdateError.INSTALL_PERMISSION_REQUIRED,
                UpdateState.Available(ready.version, ready.asset, ready.checksum)
            )
            openUnknownSourcesSettings()
            return
        }
        val installing = UpdateStateMachine.beginInstall(ready)
        if (installing == null) {
            _state.value = ready
            return
        }
        _state.value = installing
        try {
            val uri = FileProvider.getUriForFile(appContext, "${appContext.packageName}.fileprovider", apkFile)
            val intent = Intent(Intent.ACTION_VIEW).apply {
                setDataAndType(uri, APK_MIME_TYPE)
                addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            appContext.startActivity(intent)
            _state.value = UpdateStateMachine.installerLaunched(installing) ?: ready
            pendingInstallAfterSettings = false
        } catch (_: ActivityNotFoundException) {
            _state.value = UpdateState.Error(
                UpdateError.NO_INSTALLER,
                UpdateState.Available(ready.version, ready.asset, ready.checksum)
            )
        } catch (_: Exception) {
            _state.value = UpdateState.Error(
                UpdateError.NO_INSTALLER,
                UpdateState.Available(ready.version, ready.asset, ready.checksum)
            )
        }
    }

    private fun openUnknownSourcesSettings() {
        try {
            val intent = Intent(
                Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                Uri.parse("package:${appContext.packageName}")
            ).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            appContext.startActivity(intent)
        } catch (_: ActivityNotFoundException) {
            // Settings screen is unavailable; the error state with instructions remains visible.
        } catch (_: Exception) {
        }
    }

    private companion object {
        const val UPDATES_DIR = "updates"
        const val APK_MIME_TYPE = "application/vnd.android.package-archive"
    }
}
