package com.micbridge.app.update

import android.content.Context
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.io.InputStream
import java.net.HttpURLConnection
import java.net.URL

enum class DownloadResult { OK, CHECKSUM_MISMATCH, NETWORK_ERROR }

class UpdateException(val error: UpdateError, message: String? = null) : Exception(message ?: error.name)

/**
 * Network layer for GitHub Releases updates. All methods run on Dispatchers.IO.
 * Only HTTPS URLs on GitHub domains are allowed; HttpURLConnection follows GitHub redirects.
 */
class UpdateClient(context: Context, private val userAgent: String) {

    @Suppress("unused")
    private val appContext = context.applicationContext

    suspend fun fetchLatestRelease(): ReleaseInfo = withContext(Dispatchers.IO) {
        val body = try {
            httpGetText(RELEASES_API_URL, ACCEPT_GITHUB_JSON, TIMEOUT_MS)
        } catch (e: IOException) {
            throw UpdateException(UpdateError.NETWORK, e.message)
        }
        parseRelease(body) ?: throw UpdateException(UpdateError.INVALID_RESPONSE)
    }

    /** Downloads SHA256SUMS.txt; returns null on any network/URL error. */
    suspend fun fetchChecksums(url: String): String? = withContext(Dispatchers.IO) {
        if (!isAllowedGitHubUrl(url)) return@withContext null
        try {
            httpGetText(url, null, TIMEOUT_MS)
        } catch (_: IOException) {
            null
        }
    }

    /**
     * Downloads [url] to a temporary file, verifies SHA-256 and renames it to [destFile].
     * On cancellation or error the temporary file is deleted. [onProgress] receives 0..1.
     */
    suspend fun downloadApk(
        url: String,
        destFile: File,
        expectedSha256: String,
        sizeHint: Long,
        onProgress: (Float) -> Unit
    ): DownloadResult = withContext(Dispatchers.IO) {
        if (!isAllowedGitHubUrl(url)) return@withContext DownloadResult.NETWORK_ERROR
        val dir = destFile.parentFile
        if (dir != null && !dir.exists() && !dir.mkdirs()) return@withContext DownloadResult.NETWORK_ERROR
        val part = File(dir, destFile.name + ".part")
        var connection: HttpURLConnection? = null
        try {
            if (part.exists()) part.delete()
            val conn = openConnection(url, null, DOWNLOAD_TIMEOUT_MS)
            connection = conn
            val total = when {
                sizeHint > 0L -> sizeHint
                conn.contentLengthLong > 0L -> conn.contentLengthLong
                else -> -1L
            }
            conn.inputStream.use { input ->
                FileOutputStream(part).use { output ->
                    val buffer = ByteArray(16 * 1024)
                    var written = 0L
                    var lastPercent = -1
                    while (true) {
                        currentCoroutineContext().ensureActive()
                        val read = input.read(buffer)
                        if (read < 0) break
                        if (read == 0) continue
                        output.write(buffer, 0, read)
                        written += read
                        if (total > 0L) {
                            val progress = (written.toFloat() / total.toFloat()).coerceIn(0f, 1f)
                            val percent = formatProgressPercent(progress)
                            if (percent != lastPercent) {
                                lastPercent = percent
                                onProgress(progress)
                            }
                        }
                    }
                    output.flush()
                }
            }
            onProgress(1f)
            val actual = try {
                sha256Hex(part)
            } catch (_: Exception) {
                ""
            }
            if (!actual.equals(expectedSha256, ignoreCase = true)) {
                part.delete()
                return@withContext DownloadResult.CHECKSUM_MISMATCH
            }
            if (destFile.exists()) destFile.delete()
            if (!part.renameTo(destFile)) {
                try {
                    part.copyTo(destFile, overwrite = true)
                    part.delete()
                } catch (_: Exception) {
                    part.delete()
                    destFile.delete()
                    return@withContext DownloadResult.NETWORK_ERROR
                }
            }
            DownloadResult.OK
        } catch (e: CancellationException) {
            part.delete()
            throw e
        } catch (_: Exception) {
            part.delete()
            DownloadResult.NETWORK_ERROR
        } finally {
            try {
                connection?.disconnect()
            } catch (_: Exception) {
            }
        }
    }

    private fun httpGetText(url: String, accept: String?, timeoutMs: Int): String {
        if (!isAllowedGitHubUrl(url)) throw IOException("URL is not allowed")
        val conn = openConnection(url, accept, timeoutMs)
        try {
            return conn.inputStream.use { input ->
                val out = java.io.ByteArrayOutputStream()
                val buffer = ByteArray(8 * 1024)
                var total = 0
                while (true) {
                    val read = input.read(buffer)
                    if (read < 0) break
                    total += read
                    if (total > MAX_TEXT_BYTES) throw IOException("Response is too large")
                    out.write(buffer, 0, read)
                }
                out.toString(Charsets.UTF_8.name())
            }
        } finally {
            try {
                conn.disconnect()
            } catch (_: Exception) {
            }
        }
    }

    private fun openConnection(url: String, accept: String?, timeoutMs: Int): HttpURLConnection {
        val conn = URL(url).openConnection() as HttpURLConnection
        conn.requestMethod = "GET"
        conn.connectTimeout = timeoutMs
        conn.readTimeout = timeoutMs
        conn.instanceFollowRedirects = true
        conn.useCaches = false
        conn.setRequestProperty("User-Agent", userAgent)
        if (accept != null) conn.setRequestProperty("Accept", accept)
        val code = try {
            conn.responseCode
        } catch (e: IOException) {
            conn.disconnect()
            throw e
        }
        if (code !in 200..299) {
            conn.disconnect()
            throw IOException("HTTP $code")
        }
        val finalUrl = conn.url?.toString()
        if (finalUrl != null && !isAllowedGitHubUrl(finalUrl)) {
            conn.disconnect()
            throw IOException("Redirected to a disallowed URL")
        }
        return conn
    }

    companion object {
        const val RELEASES_API_URL = "https://api.github.com/repos/ghzcool/MicBridge/releases/latest"
        const val ACCEPT_GITHUB_JSON = "application/vnd.github+json"
        const val TIMEOUT_MS = 10_000
        const val DOWNLOAD_TIMEOUT_MS = 15_000
        const val MAX_TEXT_BYTES = 2 * 1024 * 1024
    }
}
