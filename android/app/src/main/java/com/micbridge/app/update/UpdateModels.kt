package com.micbridge.app.update

import java.net.URI
import kotlin.math.roundToInt

/** Numeric MAJOR.MINOR.PATCH version (suffixes after '-' are ignored). */
data class AppVersion(val major: Int, val minor: Int, val patch: Int) : Comparable<AppVersion> {
    override fun compareTo(other: AppVersion): Int {
        if (major != other.major) return major.compareTo(other.major)
        if (minor != other.minor) return minor.compareTo(other.minor)
        return patch.compareTo(other.patch)
    }

    override fun toString(): String = "$major.$minor.$patch"
}

/** Parses "v1.3.0", "1.3.0", "v1.3.0-beta.1" etc.; returns null for invalid strings. */
fun parseVersion(raw: String?): AppVersion? {
    val text = raw?.trim().orEmpty()
    if (text.isEmpty()) return null
    val withoutPrefix = if (text.startsWith("v") || text.startsWith("V")) text.substring(1) else text
    val core = withoutPrefix.substringBefore('-').substringBefore('+').trim()
    val parts = core.split('.')
    if (parts.size != 3) return null
    val numbers = IntArray(3)
    for (i in 0 until 3) {
        val part = parts[i]
        if (part.isEmpty() || part.length > 9 || !part.all { it in '0'..'9' }) return null
        numbers[i] = part.toIntOrNull() ?: return null
    }
    return AppVersion(numbers[0], numbers[1], numbers[2])
}

fun isUpdateAvailable(current: AppVersion, release: AppVersion): Boolean = release > current

data class ReleaseAsset(
    val name: String,
    val downloadUrl: String,
    val digest: String?,
    val size: Long
)

data class ReleaseInfo(
    val tagName: String,
    val version: AppVersion,
    val assets: List<ReleaseAsset>,
    val htmlUrl: String?
)

// ---------------------------------------------------------------- minimal JSON parser

sealed interface JsonValue {
    data class Obj(val fields: Map<String, JsonValue>) : JsonValue
    data class Arr(val items: List<JsonValue>) : JsonValue
    data class Str(val value: String) : JsonValue
    data class Num(val raw: String) : JsonValue {
        fun asLong(): Long? = raw.toLongOrNull() ?: raw.toDoubleOrNull()?.takeIf { it.isFinite() }?.toLong()
    }
    data class Bool(val value: Boolean) : JsonValue
    data object Null : JsonValue
}

private class JsonParseException : Exception()

private class JsonReader(private val text: String) {
    var pos = 0

    fun readValue(depth: Int): JsonValue {
        if (depth > MAX_DEPTH) throw JsonParseException()
        skipWs()
        if (pos >= text.length) throw JsonParseException()
        return when (val ch = text[pos]) {
            '{' -> readObject(depth)
            '[' -> readArray(depth)
            '"' -> JsonValue.Str(readString())
            't' -> { expectLiteral("true"); JsonValue.Bool(true) }
            'f' -> { expectLiteral("false"); JsonValue.Bool(false) }
            'n' -> { expectLiteral("null"); JsonValue.Null }
            else -> if (ch == '-' || ch in '0'..'9') readNumber() else throw JsonParseException()
        }
    }

    fun skipWs() {
        while (pos < text.length && (text[pos] == ' ' || text[pos] == '\t' || text[pos] == '\n' || text[pos] == '\r')) pos++
    }

    private fun readObject(depth: Int): JsonValue.Obj {
        pos++ // {
        val map = LinkedHashMap<String, JsonValue>()
        skipWs()
        if (pos < text.length && text[pos] == '}') {
            pos++
            return JsonValue.Obj(map)
        }
        while (true) {
            skipWs()
            if (pos >= text.length || text[pos] != '"') throw JsonParseException()
            val key = readString()
            skipWs()
            if (pos >= text.length || text[pos] != ':') throw JsonParseException()
            pos++
            map[key] = readValue(depth + 1)
            skipWs()
            if (pos >= text.length) throw JsonParseException()
            when (text[pos]) {
                ',' -> pos++
                '}' -> { pos++; return JsonValue.Obj(map) }
                else -> throw JsonParseException()
            }
        }
    }

    private fun readArray(depth: Int): JsonValue.Arr {
        pos++ // [
        val items = ArrayList<JsonValue>()
        skipWs()
        if (pos < text.length && text[pos] == ']') {
            pos++
            return JsonValue.Arr(items)
        }
        while (true) {
            items.add(readValue(depth + 1))
            skipWs()
            if (pos >= text.length) throw JsonParseException()
            when (text[pos]) {
                ',' -> pos++
                ']' -> { pos++; return JsonValue.Arr(items) }
                else -> throw JsonParseException()
            }
        }
    }

    private fun readString(): String {
        pos++ // opening quote
        val sb = StringBuilder()
        while (pos < text.length) {
            val ch = text[pos]
            when (ch) {
                '"' -> { pos++; return sb.toString() }
                '\\' -> {
                    pos++
                    if (pos >= text.length) throw JsonParseException()
                    when (val esc = text[pos]) {
                        '"', '\\', '/' -> sb.append(esc)
                        'b' -> sb.append('\b')
                        'f' -> sb.append('\u000C')
                        'n' -> sb.append('\n')
                        'r' -> sb.append('\r')
                        't' -> sb.append('\t')
                        'u' -> {
                            if (pos + 4 >= text.length) throw JsonParseException()
                            val hex = text.substring(pos + 1, pos + 5)
                            val code = hex.toIntOrNull(16) ?: throw JsonParseException()
                            sb.append(code.toChar())
                            pos += 4
                        }
                        else -> throw JsonParseException()
                    }
                    pos++
                }
                else -> {
                    if (ch < ' ') throw JsonParseException()
                    sb.append(ch)
                    pos++
                }
            }
        }
        throw JsonParseException()
    }

    private fun expectLiteral(literal: String) {
        if (!text.startsWith(literal, pos)) throw JsonParseException()
        pos += literal.length
    }

    private fun readNumber(): JsonValue.Num {
        val match = NUMBER_REGEX.find(text, pos)
        if (match == null || match.range.first != pos) throw JsonParseException()
        val raw = match.value
        pos = match.range.last + 1
        return JsonValue.Num(raw)
    }

    companion object {
        const val MAX_DEPTH = 64
        val NUMBER_REGEX = Regex("-?(0|[1-9][0-9]*)(\\.[0-9]+)?([eE][+-]?[0-9]+)?")
    }
}

object JsonParser {
    fun parse(text: String): JsonValue? = try {
        val reader = JsonReader(text)
        val value = reader.readValue(0)
        reader.skipWs()
        if (reader.pos == text.length) value else null
    } catch (_: Exception) {
        null
    }
}

// ---------------------------------------------------------------- release parsing and asset selection

private fun JsonValue?.asObject(): Map<String, JsonValue>? = (this as? JsonValue.Obj)?.fields
private fun JsonValue?.asString(): String? = (this as? JsonValue.Str)?.value

/**
 * Parses a GitHub "release" JSON object. Returns null for malformed JSON, invalid tag_name,
 * or draft/prerelease entries (only published releases are considered).
 */
fun parseRelease(json: String): ReleaseInfo? {
    val root = JsonParser.parse(json).asObject() ?: return null
    if ((root["draft"] as? JsonValue.Bool)?.value == true) return null
    if ((root["prerelease"] as? JsonValue.Bool)?.value == true) return null
    val tagName = root["tag_name"].asString()?.trim().orEmpty()
    val version = parseVersion(tagName) ?: return null
    val assets = (root["assets"] as? JsonValue.Arr)?.items.orEmpty().mapNotNull { item ->
        val obj = item.asObject() ?: return@mapNotNull null
        val name = obj["name"].asString()?.trim().orEmpty()
        val url = obj["browser_download_url"].asString()?.trim().orEmpty()
        if (name.isEmpty() || url.isEmpty()) return@mapNotNull null
        val digest = obj["digest"].asString()?.trim()?.takeIf { it.isNotEmpty() }
        val size = (obj["size"] as? JsonValue.Num)?.asLong() ?: 0L
        ReleaseAsset(name = name, downloadUrl = url, digest = digest, size = if (size > 0) size else 0L)
    }
    val htmlUrl = root["html_url"].asString()?.trim()?.takeIf { it.isNotEmpty() }
    return ReleaseInfo(tagName = tagName, version = version, assets = assets, htmlUrl = htmlUrl)
}

/** Selects the APK asset: name ends with .apk; prefers names containing the release version, then "android". */
fun selectApkAsset(assets: List<ReleaseAsset>, releaseVersion: AppVersion): ReleaseAsset? {
    val apks = assets.filter { it.name.endsWith(".apk", ignoreCase = true) }
    if (apks.isEmpty()) return null
    val versionText = releaseVersion.toString()
    return apks.firstOrNull { it.name.contains(versionText, ignoreCase = true) }
        ?: apks.firstOrNull { it.name.contains("android", ignoreCase = true) }
        ?: apks.first()
}

fun selectSumsAsset(assets: List<ReleaseAsset>): ReleaseAsset? =
    assets.firstOrNull { it.name.equals("SHA256SUMS.txt", ignoreCase = true) }

// ---------------------------------------------------------------- checksums and file names

private fun normalizeSha256Hex(hex: String): String? {
    val text = hex.trim()
    if (text.length != 64) return null
    if (!text.all { it in '0'..'9' || it in 'a'..'f' || it in 'A'..'F' }) return null
    return text.lowercase()
}

/** Parses GitHub asset digest "sha256:<hex>" and returns lowercase hex, or null. */
fun parseDigest(digest: String?): String? {
    val text = digest?.trim().orEmpty()
    if (!text.startsWith("sha256:", ignoreCase = true)) return null
    return normalizeSha256Hex(text.substring(7))
}

private val CHECKSUM_LINE = Regex("^([0-9a-fA-F]{64})\\s+\\*?(.+)$")

/** Parses "hex  filename" lines of SHA256SUMS.txt into filename -> lowercase hex. */
fun parseChecksumFile(text: String): Map<String, String> {
    val result = LinkedHashMap<String, String>()
    for (rawLine in text.lineSequence()) {
        val line = rawLine.trim()
        if (line.isEmpty() || line.startsWith("#")) continue
        val match = CHECKSUM_LINE.matchEntire(line) ?: continue
        val hash = match.groupValues[1].lowercase()
        val name = match.groupValues[2].trim()
        if (name.isNotEmpty() && !result.containsKey(name)) result[name] = hash
    }
    return result
}

fun findChecksum(sumsText: String, fileName: String): String? {
    val map = parseChecksumFile(sumsText)
    return map[fileName] ?: map.entries.firstOrNull { it.key.equals(fileName, ignoreCase = true) }?.value
}

/** Name of the cached APK in cacheDir/updates (release asset is MicBridge-<version>-android.apk). */
fun cachedApkName(version: AppVersion): String = "MicBridge-$version.apk"

/** Download progress 0..1 -> 0..100 for display. */
fun formatProgressPercent(progress: Float): Int {
    val value = if (progress.isNaN()) 0f else progress.coerceIn(0f, 1f)
    return (value * 100f).roundToInt()
}

private val ALLOWED_GITHUB_HOSTS = setOf(
    "api.github.com",
    "github.com",
    "objects.githubusercontent.com",
    "release-assets.githubusercontent.com"
)

/** Downloads/API requests are allowed only over HTTPS to GitHub domains. */
fun isAllowedGitHubUrl(url: String): Boolean = try {
    val uri = URI(url.trim())
    uri.scheme.equals("https", ignoreCase = true) && uri.host?.lowercase() in ALLOWED_GITHUB_HOSTS
} catch (_: Exception) {
    false
}

// ---------------------------------------------------------------- update state machine

enum class UpdateError {
    NETWORK,
    INVALID_RESPONSE,
    NO_APK_ASSET,
    NO_CHECKSUM,
    CHECKSUM_MISMATCH,
    DOWNLOAD_FAILED,
    INSTALL_PERMISSION_REQUIRED,
    NO_INSTALLER,
    UNKNOWN
}

sealed interface UpdateState {
    data object Idle : UpdateState
    data object Checking : UpdateState
    data class UpToDate(val currentVersion: AppVersion) : UpdateState
    data class Available(
        val version: AppVersion,
        val asset: ReleaseAsset,
        val checksum: String
    ) : UpdateState

    data class Downloading(
        val version: AppVersion,
        val asset: ReleaseAsset,
        val checksum: String,
        val progress: Float
    ) : UpdateState

    data class ReadyToInstall(
        val version: AppVersion,
        val asset: ReleaseAsset,
        val checksum: String,
        val apkFile: String?
    ) : UpdateState

    data class Installing(
        val version: AppVersion,
        val asset: ReleaseAsset,
        val checksum: String,
        val apkFile: String?
    ) : UpdateState

    data class Error(
        val error: UpdateError,
        val available: Available? = null
    ) : UpdateState
}

/** Pure transition helpers for update states (unit-tested on the JVM). */
object UpdateStateMachine {
    /** Manual/automatic check can start only from Idle, UpToDate or Error. */
    fun beginCheck(state: UpdateState): UpdateState? = when (state) {
        UpdateState.Idle, is UpdateState.UpToDate, is UpdateState.Error -> UpdateState.Checking
        else -> null
    }

    fun checkUpToDate(current: AppVersion): UpdateState = UpdateState.UpToDate(current)

    fun checkAvailable(version: AppVersion, asset: ReleaseAsset, checksum: String): UpdateState =
        UpdateState.Available(version, asset, checksum)

    /** Automatic check errors are silent (back to Idle); manual errors are shown. */
    fun checkFailed(error: UpdateError, manual: Boolean, available: UpdateState.Available? = null): UpdateState =
        if (manual) UpdateState.Error(error, available) else UpdateState.Idle

    fun beginDownload(state: UpdateState): UpdateState? = when (state) {
        is UpdateState.Available -> UpdateState.Downloading(state.version, state.asset, state.checksum, 0f)
        is UpdateState.Error -> state.available?.let {
            UpdateState.Downloading(it.version, it.asset, it.checksum, 0f)
        }
        else -> null
    }

    fun downloadProgress(state: UpdateState, progress: Float): UpdateState {
        if (state !is UpdateState.Downloading) return state
        val clamped = if (progress.isNaN()) 0f else progress.coerceIn(0f, 1f)
        return state.copy(progress = clamped)
    }

    fun downloadFinished(state: UpdateState, apkFile: String): UpdateState =
        if (state is UpdateState.Downloading) {
            UpdateState.ReadyToInstall(state.version, state.asset, state.checksum, apkFile)
        } else {
            state
        }

    fun downloadFailed(state: UpdateState, error: UpdateError): UpdateState =
        if (state is UpdateState.Downloading) {
            UpdateState.Error(error, UpdateState.Available(state.version, state.asset, state.checksum))
        } else {
            state
        }

    fun cancelDownload(state: UpdateState): UpdateState? =
        if (state is UpdateState.Downloading) {
            UpdateState.Available(state.version, state.asset, state.checksum)
        } else {
            null
        }

    fun beginInstall(state: UpdateState): UpdateState? =
        if (state is UpdateState.ReadyToInstall) {
            UpdateState.Installing(state.version, state.asset, state.checksum, state.apkFile)
        } else {
            null
        }

    fun installerLaunched(state: UpdateState): UpdateState? =
        if (state is UpdateState.Installing) {
            UpdateState.ReadyToInstall(state.version, state.asset, state.checksum, state.apkFile)
        } else {
            null
        }

    fun installFailed(state: UpdateState, error: UpdateError): UpdateState {
        val ready = state as? UpdateState.ReadyToInstall ?: return state
        return UpdateState.Error(error, UpdateState.Available(ready.version, ready.asset, ready.checksum))
    }
}
