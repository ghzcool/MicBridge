package com.micbridge.app.update

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class UpdateModelsTest {

    private val shaA = "a".repeat(64)
    private val shaB = "B".repeat(64)
    private val apkAsset = ReleaseAsset(
        name = "MicBridge-1.4.0-android.apk",
        downloadUrl = "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge-1.4.0-android.apk",
        digest = "sha256:$shaA",
        size = 19_500_000L
    )

    private fun releaseJson(
        tag: String = "v1.4.0",
        extraRoot: String = "",
        assets: String = """
            [
              {"name":"MicBridge.exe","browser_download_url":"https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.exe","digest":"sha256:$shaA","size":66000000},
              {"name":"MicBridge-1.4.0-windows-x64.zip","browser_download_url":"https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge-1.4.0-windows-x64.zip","digest":"sha256:$shaA","size":120000000},
              {"name":"MicBridge-1.4.0-android.apk","browser_download_url":"https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge-1.4.0-android.apk","digest":"sha256:$shaA","size":19500000},
              {"name":"SHA256SUMS.txt","browser_download_url":"https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/SHA256SUMS.txt","size":500}
            ]
        """.trimIndent()
    ): String = """
        {
          "tag_name": "$tag",
          "html_url": "https://github.com/ghzcool/MicBridge/releases/tag/$tag",
          "draft": false,
          "prerelease": false,
          $extraRoot
          "assets": $assets
        }
    """.trimIndent()

    // ---------------------------------------------------------------- semver

    @Test
    fun parsesVersionsWithOptionalVAndSuffixes() {
        assertEquals(AppVersion(1, 3, 0), parseVersion("1.3.0"))
        assertEquals(AppVersion(1, 3, 0), parseVersion("v1.3.0"))
        assertEquals(AppVersion(1, 3, 0), parseVersion("V1.3.0"))
        assertEquals(AppVersion(1, 3, 0), parseVersion("  v1.3.0  "))
        assertEquals(AppVersion(1, 4, 0), parseVersion("v1.4.0-beta.1"))
        assertEquals(AppVersion(1, 4, 0), parseVersion("1.4.0-rc1+build.7"))
        assertEquals(AppVersion(10, 20, 30), parseVersion("v10.20.30"))
        assertEquals(AppVersion(0, 0, 0), parseVersion("0.0.0"))
    }

    @Test
    fun rejectsInvalidVersions() {
        assertNull(parseVersion(null))
        assertNull(parseVersion(""))
        assertNull(parseVersion("   "))
        assertNull(parseVersion("v"))
        assertNull(parseVersion("1"))
        assertNull(parseVersion("1.3"))
        assertNull(parseVersion("1.3.0.1"))
        assertNull(parseVersion("1.3.x"))
        assertNull(parseVersion("v1..3"))
        assertNull(parseVersion("1.-3.0"))
        assertNull(parseVersion("version 1.3.0"))
        assertNull(parseVersion("1.3.0 beta"))
        assertNull(parseVersion("9999999999.0.0"))
    }

    @Test
    fun comparesVersionsNumerically() {
        assertTrue(isUpdateAvailable(parseVersion("1.3.0")!!, parseVersion("1.4.0")!!))
        assertTrue(isUpdateAvailable(parseVersion("1.3.0")!!, parseVersion("1.3.1")!!))
        assertTrue(isUpdateAvailable(parseVersion("1.3.0")!!, parseVersion("1.10.0")!!))
        assertTrue(isUpdateAvailable(parseVersion("1.9.9")!!, parseVersion("1.10.0")!!))
        assertTrue(isUpdateAvailable(parseVersion("1.99.99")!!, parseVersion("2.0.0")!!))
        assertTrue(isUpdateAvailable(parseVersion("0.9.9")!!, parseVersion("1.0.0")!!))
        assertFalse(isUpdateAvailable(parseVersion("1.3.0")!!, parseVersion("1.3.0")!!))
        assertFalse(isUpdateAvailable(parseVersion("1.3.0")!!, parseVersion("v1.3.0-rc1")!!))
        assertFalse(isUpdateAvailable(parseVersion("1.4.0")!!, parseVersion("1.3.9")!!))
        assertEquals(0, parseVersion("1.3.0")!!.compareTo(parseVersion("v1.3.0")!!))
        assertEquals("1.3.0", parseVersion("v1.3.0")!!.toString())
    }

    // ---------------------------------------------------------------- JSON / release parsing

    @Test
    fun parsesReleaseJson() {
        val release = parseRelease(releaseJson())
        assertNotNull(release)
        release!!
        assertEquals("v1.4.0", release.tagName)
        assertEquals(AppVersion(1, 4, 0), release.version)
        assertEquals("https://github.com/ghzcool/MicBridge/releases/tag/v1.4.0", release.htmlUrl)
        assertEquals(4, release.assets.size)
        val apk = release.assets.first { it.name == "MicBridge-1.4.0-android.apk" }
        assertEquals("sha256:$shaA", apk.digest)
        assertEquals(19_500_000L, apk.size)
        assertEquals(
            "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge-1.4.0-android.apk",
            apk.downloadUrl
        )
        val sums = release.assets.first { it.name == "SHA256SUMS.txt" }
        assertNull(sums.digest)
        assertEquals(500L, sums.size)
    }

    @Test
    fun rejectsDraftPrereleaseAndInvalidRelease() {
        assertNull(parseRelease("""{"tag_name":"v1.4.0","draft":true,"assets":[]}"""))
        assertNull(parseRelease("""{"tag_name":"v1.4.0","prerelease":true,"assets":[]}"""))
        assertNull(parseRelease("""{"tag_name":"nightly","assets":[]}"""))
        assertNull(parseRelease("""{"tag_name":"v1.4","assets":[]}"""))
        assertNull(parseRelease("""{"assets":[]}"""))
        assertNull(parseRelease("not json"))
        assertNull(parseRelease(""))
        assertNull(parseRelease("[]"))
        assertNull(parseRelease("""{"tag_name":"v1.4.0","assets":[]"""))
        assertNull(parseRelease("""{"tag_name":"v1.4.0"} trailing"""))
    }

    @Test
    fun missingOrMalformedAssetsAreTolerated() {
        val noAssets = parseRelease("""{"tag_name":"1.4.0","assets":"oops"}""")
        assertNotNull(noAssets)
        assertTrue(noAssets!!.assets.isEmpty())
        val nullAssets = parseRelease("""{"tag_name":"1.4.0"}""")
        assertNotNull(nullAssets)
        assertTrue(nullAssets!!.assets.isEmpty())
        val mixed = parseRelease(
            """
            {"tag_name":"1.4.0","assets":[
              {"name":"no-url.apk"},
              {"browser_download_url":"https://github.com/x.apk"},
              {"name":"","browser_download_url":"https://github.com/empty.apk"},
              "not-an-object",
              {"name":"MicBridge-1.4.0-android.apk","browser_download_url":"https://github.com/a.apk","size":-5},
              {"name":"other.apk","browser_download_url":"https://github.com/b.apk","size":"123","digest":123}
            ]}
            """.trimIndent()
        )
        assertNotNull(mixed)
        assertEquals(2, mixed!!.assets.size)
        val first = mixed.assets[0]
        assertEquals("MicBridge-1.4.0-android.apk", first.name)
        assertEquals(0L, first.size)
        assertNull(first.digest)
        val second = mixed.assets[1]
        assertEquals("other.apk", second.name)
        assertEquals(0L, second.size)
        assertNull(second.digest)
    }

    @Test
    fun jsonParserHandlesEscapesAndUnicode() {
        val value = JsonParser.parse("""{"s":"a\"b\\c\/d\n\t\u0041\u00e9","n":-12.5e2,"t":true,"f":false,"z":null,"a":[1,2,{"x":[]}]}""")
        assertNotNull(value)
        val obj = (value as JsonValue.Obj).fields
        assertEquals("a\"b\\c/d\n\tAé", (obj["s"] as JsonValue.Str).value)
        assertEquals("-12.5e2", (obj["n"] as JsonValue.Num).raw)
        assertEquals(JsonValue.Bool(true), obj["t"])
        assertEquals(JsonValue.Bool(false), obj["f"])
        assertEquals(JsonValue.Null, obj["z"])
        assertEquals(3, (obj["a"] as JsonValue.Arr).items.size)
        assertNull(JsonParser.parse("""{"s":"unterminated}"""))
        assertNull(JsonParser.parse("""{"a":}"""))
        assertNull(JsonParser.parse("""{"a":01}"""))
        assertNull(JsonParser.parse(""))
    }

    // ---------------------------------------------------------------- asset selection

    @Test
    fun selectsApkAssetPreferringMatchingVersion() {
        val other = ReleaseAsset("other.apk", "https://github.com/other.apk", null, 1)
        val androidNoVersion = ReleaseAsset("MicBridge-android.apk", "https://github.com/android.apk", null, 1)
        val matching = ReleaseAsset("MicBridge-1.4.0-android.apk", "https://github.com/match.apk", null, 1)
        val version = AppVersion(1, 4, 0)
        assertEquals(matching, selectApkAsset(listOf(other, matching, androidNoVersion), version))
        assertEquals(androidNoVersion, selectApkAsset(listOf(other, androidNoVersion), version))
        assertEquals(other, selectApkAsset(listOf(other), version))
        val upper = ReleaseAsset("APP.APK", "https://github.com/u.apk", null, 1)
        assertEquals(upper, selectApkAsset(listOf(upper, other), version))
        assertNull(selectApkAsset(emptyList(), version))
        assertNull(selectApkAsset(listOf(ReleaseAsset("MicBridge-1.4.0-windows.zip", "https://github.com/z.zip", null, 1)), version))
    }

    @Test
    fun selectsSumsAsset() {
        val sums = ReleaseAsset("SHA256SUMS.txt", "https://github.com/SHA256SUMS.txt", null, 10)
        val other = ReleaseAsset("README.txt", "https://github.com/README.txt", null, 10)
        assertEquals(sums, selectSumsAsset(listOf(other, sums)))
        val lower = ReleaseAsset("sha256sums.txt", "https://github.com/s.txt", null, 1)
        assertEquals(lower, selectSumsAsset(listOf(lower)))
        assertNull(selectSumsAsset(listOf(other)))
        assertNull(selectSumsAsset(emptyList()))
    }

    // ---------------------------------------------------------------- digests and checksums

    @Test
    fun parsesSha256Digest() {
        assertEquals(shaA, parseDigest("sha256:$shaA"))
        assertEquals(shaA, parseDigest("  SHA256:${shaA.uppercase()}  "))
        assertNull(parseDigest(null))
        assertNull(parseDigest(""))
        assertNull(parseDigest(shaA))
        assertNull(parseDigest("md5:$shaA"))
        assertNull(parseDigest("sha256:${"a".repeat(63)}"))
        assertNull(parseDigest("sha256:${"g".repeat(64)}"))
        assertNull(parseDigest("sha512:$shaA"))
    }

    @Test
    fun parsesAndFindsChecksumsFromSumsFile() {
        val text = """
            # comment

            ${shaA.uppercase()}  MicBridge-1.4.0-android.apk
            $shaB   MicBridge.exe
            ${shaA} *MicBridge-1.4.0-windows-x64.zip
            invalid line
            ${"c".repeat(63)}  short.apk
            ${shaA}  with space.apk
        """.trimIndent()
        val map = parseChecksumFile(text)
        assertEquals(shaA, map["MicBridge-1.4.0-android.apk"])
        assertEquals(shaB.lowercase(), map["MicBridge.exe"])
        assertEquals(shaA, map["MicBridge-1.4.0-windows-x64.zip"])
        assertEquals(shaA, map["with space.apk"])
        assertNull(map["short.apk"])
        assertFalse(map.containsKey("invalid line"))
        assertEquals(shaA, findChecksum(text, "MicBridge-1.4.0-android.apk"))
        assertEquals(shaB.lowercase(), findChecksum(text, "micbridge.exe"))
        assertNull(findChecksum(text, "missing.apk"))
        assertNull(findChecksum("", "MicBridge-1.4.0-android.apk"))
    }

    @Test
    fun cachedFileNameUsesVersionOnly() {
        assertEquals("MicBridge-1.3.0.apk", cachedApkName(AppVersion(1, 3, 0)))
        assertEquals("MicBridge-1.4.0.apk", cachedApkName(AppVersion(1, 4, 0)))
    }

    @Test
    fun formatsProgressPercent() {
        assertEquals(0, formatProgressPercent(0f))
        assertEquals(42, formatProgressPercent(0.424f))
        assertEquals(100, formatProgressPercent(1f))
        assertEquals(100, formatProgressPercent(1.5f))
        assertEquals(0, formatProgressPercent(-0.5f))
        assertEquals(0, formatProgressPercent(Float.NaN))
        assertEquals(1, formatProgressPercent(0.006f))
        assertEquals(50, formatProgressPercent(0.5f))
    }

    @Test
    fun allowsOnlyHttpsGitHubUrls() {
        assertTrue(isAllowedGitHubUrl("https://api.github.com/repos/ghzcool/MicBridge/releases/latest"))
        assertTrue(isAllowedGitHubUrl("https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/a.apk"))
        assertTrue(isAllowedGitHubUrl("https://objects.githubusercontent.com/foo/bar"))
        assertTrue(isAllowedGitHubUrl("https://release-assets.githubusercontent.com/foo/bar"))
        assertFalse(isAllowedGitHubUrl("http://github.com/ghzcool/MicBridge"))
        assertFalse(isAllowedGitHubUrl("https://evil.example.com/MicBridge.apk"))
        assertFalse(isAllowedGitHubUrl("https://github.com.evil.example/MicBridge.apk"))
        assertFalse(isAllowedGitHubUrl("https://raw.githubusercontent.com/ghzcool/MicBridge/main/x"))
        assertFalse(isAllowedGitHubUrl("ftp://github.com/x"))
        assertFalse(isAllowedGitHubUrl(""))
        assertFalse(isAllowedGitHubUrl("not a url"))
    }

    // ---------------------------------------------------------------- state machine

    @Test
    fun checkStartsOnlyFromIdleUpToDateOrError() {
        assertEquals(UpdateState.Checking, UpdateStateMachine.beginCheck(UpdateState.Idle))
        assertEquals(UpdateState.Checking, UpdateStateMachine.beginCheck(UpdateState.UpToDate(AppVersion(1, 3, 0))))
        assertEquals(
            UpdateState.Checking,
            UpdateStateMachine.beginCheck(UpdateState.Error(UpdateError.NETWORK))
        )
        assertNull(UpdateStateMachine.beginCheck(UpdateState.Checking))
        assertNull(UpdateStateMachine.beginCheck(UpdateState.Available(AppVersion(1, 4, 0), apkAsset, shaA)))
        assertNull(UpdateStateMachine.beginCheck(UpdateState.Downloading(AppVersion(1, 4, 0), apkAsset, shaA, 0.5f)))
        assertNull(UpdateStateMachine.beginCheck(UpdateState.ReadyToInstall(AppVersion(1, 4, 0), apkAsset, shaA, "x")))
        assertNull(UpdateStateMachine.beginCheck(UpdateState.Installing(AppVersion(1, 4, 0), apkAsset, shaA, "x")))
    }

    @Test
    fun checkFailuresAreSilentForAutoAndVisibleForManual() {
        assertEquals(
            UpdateState.Error(UpdateError.NETWORK),
            UpdateStateMachine.checkFailed(UpdateError.NETWORK, manual = true)
        )
        assertEquals(UpdateState.Idle, UpdateStateMachine.checkFailed(UpdateError.NETWORK, manual = false))
        val available = UpdateState.Available(AppVersion(1, 4, 0), apkAsset, shaA)
        assertEquals(
            UpdateState.Error(UpdateError.CHECKSUM_MISMATCH, available),
            UpdateStateMachine.checkFailed(UpdateError.CHECKSUM_MISMATCH, manual = true, available = available)
        )
        assertEquals(
            UpdateState.UpToDate(AppVersion(1, 3, 0)),
            UpdateStateMachine.checkUpToDate(AppVersion(1, 3, 0))
        )
        assertEquals(
            available,
            UpdateStateMachine.checkAvailable(AppVersion(1, 4, 0), apkAsset, shaA)
        )
    }

    @Test
    fun downloadLifecycleTransitions() {
        val version = AppVersion(1, 4, 0)
        val available = UpdateState.Available(version, apkAsset, shaA)
        val downloading = UpdateStateMachine.beginDownload(available)
        assertEquals(UpdateState.Downloading(version, apkAsset, shaA, 0f), downloading)
        assertNull(UpdateStateMachine.beginDownload(UpdateState.Idle))
        assertNull(UpdateStateMachine.beginDownload(UpdateState.Checking))
        assertNull(UpdateStateMachine.beginDownload(UpdateState.ReadyToInstall(version, apkAsset, shaA, "x")))

        // Retry from Error that still knows the available release.
        val fromError = UpdateStateMachine.beginDownload(
            UpdateState.Error(UpdateError.DOWNLOAD_FAILED, available)
        )
        assertEquals(UpdateState.Downloading(version, apkAsset, shaA, 0f), fromError)
        assertNull(UpdateStateMachine.beginDownload(UpdateState.Error(UpdateError.NETWORK)))

        val half = UpdateStateMachine.downloadProgress(downloading!!, 0.5f)
        assertEquals(0.5f, (half as UpdateState.Downloading).progress, 0.0001f)
        assertEquals(0f, (UpdateStateMachine.downloadProgress(half, -1f) as UpdateState.Downloading).progress, 0.0001f)
        assertEquals(1f, (UpdateStateMachine.downloadProgress(half, 2f) as UpdateState.Downloading).progress, 0.0001f)
        assertEquals(0f, (UpdateStateMachine.downloadProgress(half, Float.NaN) as UpdateState.Downloading).progress, 0.0001f)
        assertEquals(available, UpdateStateMachine.downloadProgress(available, 0.5f))

        val ready = UpdateStateMachine.downloadFinished(half, "C:/cache/updates/MicBridge-1.4.0.apk")
        assertEquals(
            UpdateState.ReadyToInstall(version, apkAsset, shaA, "C:/cache/updates/MicBridge-1.4.0.apk"),
            ready
        )

        val failed = UpdateStateMachine.downloadFailed(half, UpdateError.CHECKSUM_MISMATCH)
        assertEquals(UpdateState.Error(UpdateError.CHECKSUM_MISMATCH, available), failed)

        assertEquals(available, UpdateStateMachine.cancelDownload(half))
        assertNull(UpdateStateMachine.cancelDownload(available))
        assertNull(UpdateStateMachine.cancelDownload(ready))
    }

    @Test
    fun installLifecycleTransitions() {
        val version = AppVersion(1, 4, 0)
        val available = UpdateState.Available(version, apkAsset, shaA)
        val ready = UpdateState.ReadyToInstall(version, apkAsset, shaA, "C:/cache/updates/MicBridge-1.4.0.apk")
        val installing = UpdateStateMachine.beginInstall(ready)
        assertEquals(
            UpdateState.Installing(version, apkAsset, shaA, "C:/cache/updates/MicBridge-1.4.0.apk"),
            installing
        )
        assertNull(UpdateStateMachine.beginInstall(available))
        assertNull(UpdateStateMachine.beginInstall(UpdateState.Idle))
        assertEquals(ready, UpdateStateMachine.installerLaunched(installing!!))
        assertNull(UpdateStateMachine.installerLaunched(ready))
        assertEquals(
            UpdateState.Error(UpdateError.INSTALL_PERMISSION_REQUIRED, available),
            UpdateStateMachine.installFailed(ready, UpdateError.INSTALL_PERMISSION_REQUIRED)
        )
        assertEquals(
            UpdateState.Error(UpdateError.NO_INSTALLER, available),
            UpdateStateMachine.installFailed(ready, UpdateError.NO_INSTALLER)
        )
        assertEquals(UpdateState.Idle, UpdateStateMachine.installFailed(UpdateState.Idle, UpdateError.UNKNOWN))
    }

    // ---------------------------------------------------------------- SHA-256

    @Test
    fun sha256KnownVectors() {
        assertEquals(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            sha256Hex("abc".toByteArray(Charsets.UTF_8))
        )
        assertEquals(
            "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
            sha256Hex(ByteArray(0))
        )
        assertEquals(
            "248d6a61d20638b8e5c026930c3e6039a33ce45964ff2167f6ecedd419db06c1",
            sha256Hex("abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq".toByteArray(Charsets.UTF_8))
        )
    }
}
