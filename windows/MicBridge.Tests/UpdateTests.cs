using System.Net;
using System.Security.Cryptography;
using System.Text;
using MicBridge.Core;
using MicBridge.Core.Localization;
using MicBridge.Core.Updates;

namespace MicBridge.Tests;

public class UpdateTests
{
    private const string ApiUrl = "https://api.github.com/repos/ghzcool/MicBridge/releases/latest";
    private const string ReleasePage = "https://github.com/ghzcool/MicBridge/releases/tag/v1.4.0";

    [Theory]
    [InlineData("1.3.0", 1, 3, 0)]
    [InlineData("v1.3.0", 1, 3, 0)]
    [InlineData("V2.10.1", 2, 10, 1)]
    [InlineData("v1.4.0-beta.1", 1, 4, 0)]
    [InlineData(" 1.2.3 ", 1, 2, 3)]
    public void UpdateVersion_TryParse_Valid(string text, int major, int minor, int patch)
    {
        Assert.True(UpdateVersion.TryParse(text, out var version));
        Assert.Equal(new UpdateVersion(major, minor, patch), version);
        Assert.Equal($"{major}.{minor}.{patch}", version.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("vv1.2.3")]
    [InlineData("1.2.x")]
    [InlineData("1..2")]
    [InlineData("v")]
    [InlineData("-1.2.3")]
    public void UpdateVersion_TryParse_Invalid(string? text)
    {
        Assert.False(UpdateVersion.TryParse(text, out _));
    }

    [Fact]
    public void UpdateVersion_2_0_0_ComparesNumericallyWith1_x()
    {
        var v2 = UpdateVersion.Parse("2.0.0");
        Assert.True(v2.IsNewerThan(UpdateVersion.Parse("1.9.9")));
        Assert.True(v2.IsNewerThan(UpdateVersion.Parse("1.3.0")));
        Assert.False(v2.IsNewerThan(UpdateVersion.Parse("2.0.0")));
        Assert.False(v2.IsNewerThan(UpdateVersion.Parse("2.0.1")));
        Assert.True(UpdateVersion.Parse("v2.0.0").IsNewerThan(UpdateVersion.Parse("1.3.0")));
    }

    [Fact]
    public void UpdateVersion_2_1_0_ComparesWith2_0_0_And2_10_0()
    {
        var v21 = UpdateVersion.Parse("2.1.0");
        Assert.True(v21.IsNewerThan(UpdateVersion.Parse("2.0.0")));
        Assert.True(v21.IsNewerThan(UpdateVersion.Parse("2.0.9")));
        Assert.False(v21.IsNewerThan(UpdateVersion.Parse("2.1.0")));
        Assert.False(v21.IsNewerThan(UpdateVersion.Parse("2.1.1")));
        Assert.True(UpdateVersion.Parse("2.10.0").IsNewerThan(v21));
        Assert.True(UpdateVersion.Parse("v2.1.0").IsNewerThan(UpdateVersion.Parse("2.0.0")));
    }

    [Fact]
    public void UpdateVersion_ComparesNumerically()
    {
        Assert.True(UpdateVersion.Parse("1.10.0").IsNewerThan(UpdateVersion.Parse("1.9.9")));
        Assert.True(UpdateVersion.Parse("1.3.1").IsNewerThan(UpdateVersion.Parse("1.3.0")));
        Assert.True(UpdateVersion.Parse("2.0.0").IsNewerThan(UpdateVersion.Parse("1.99.99")));
        Assert.False(UpdateVersion.Parse("1.3.0").IsNewerThan(UpdateVersion.Parse("1.3.0")));
        Assert.False(UpdateVersion.Parse("1.2.9").IsNewerThan(UpdateVersion.Parse("1.3.0")));
    }

    [Fact]
    public void ReleaseParser_ParsesPublishedReleaseAndAssets()
    {
        string json = $$"""
        {
          "tag_name": "v1.4.0",
          "html_url": "{{ReleasePage}}",
          "draft": false,
          "prerelease": false,
          "assets": [
            { "name": "MicBridge.exe", "browser_download_url": "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.exe", "digest": "sha256:{{Hash("app")}}" },
            { "name": "MicBridge.Setup.exe", "browser_download_url": "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.Setup.exe", "digest": null }
          ]
        }
        """;

        var parsed = ReleaseParser.Parse(json);

        Assert.Equal(ReleaseParseStatus.Ok, parsed.Status);
        Assert.Equal("1.4.0", parsed.Version.ToString());
        Assert.NotNull(parsed.Release);
        Assert.Equal(ReleasePage, parsed.Release!.HtmlUrl);
        Assert.False(parsed.Release.Draft);
        Assert.Equal(2, parsed.Release.Assets.Count);
        Assert.Equal("sha256:" + Hash("app"), parsed.Release.Assets[0].Digest);
        Assert.Null(parsed.Release.Assets[1].Digest);
    }

    [Theory]
    [InlineData("\"draft\": true, \"prerelease\": false")]
    [InlineData("\"draft\": false, \"prerelease\": true")]
    public void ReleaseParser_RejectsDraftAndPrerelease(string flags)
    {
        string json = $"{{\"tag_name\":\"v1.4.0\",{flags},\"assets\":[]}}";
        var parsed = ReleaseParser.Parse(json);
        Assert.Equal(ReleaseParseStatus.NotPublished, parsed.Status);
    }

    [Fact]
    public void ReleaseParser_HandlesInvalidPayloads()
    {
        Assert.Equal(ReleaseParseStatus.InvalidJson, ReleaseParser.Parse("not json").Status);
        Assert.Equal(ReleaseParseStatus.InvalidJson, ReleaseParser.Parse("[]").Status);
        Assert.Equal(ReleaseParseStatus.MissingTag, ReleaseParser.Parse("{\"name\":\"x\"}").Status);
        Assert.Equal(ReleaseParseStatus.MissingTag, ReleaseParser.Parse("{\"tag_name\":\"\"}").Status);
        Assert.Equal(ReleaseParseStatus.InvalidVersion, ReleaseParser.Parse("{\"tag_name\":\"latest\"}").Status);
        Assert.Equal(ReleaseParseStatus.InvalidJson, ReleaseParser.Parse("{\"tag_name\":\"v1.4.0\",\"assets\":{}}").Status);
        Assert.Equal(ReleaseParseStatus.InvalidJson, ReleaseParser.Parse("{\"tag_name\":\"v1.4.0\",\"draft\":\"yes\"}").Status);
    }

    [Theory]
    [InlineData("sha256:" + "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF", true, "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("SHA256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", true, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("sha512:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false, "")]
    [InlineData("sha256:short", false, "")]
    [InlineData("sha256:zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz", false, "")]
    [InlineData(null, false, "")]
    public void DigestParser_ValidatesSha256PrefixAndHex(string? digest, bool expectedOk, string expectedHex)
    {
        bool ok = DigestParser.TryParseSha256(digest, out string hex);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedHex, hex);
    }

    [Fact]
    public void ChecksumFileParser_ParsesHexAndFilenames()
    {
        string sums = $"# comment\r\n{Hash("app")}  MicBridge.exe\r\n{Hash("setup")} *MicBridge.Setup.exe\ninvalid line\n{Hash("zip")} MicBridge-1.4.0-windows-x64.zip\n";
        var map = ChecksumFileParser.Parse(sums);
        Assert.Equal(3, map.Count);
        Assert.Equal(Hash("app"), map["MicBridge.exe"]);
        Assert.Equal(Hash("setup"), map["MicBridge.Setup.exe"]);
        Assert.Equal(Hash("zip"), map["MicBridge-1.4.0-windows-x64.zip"]);
    }

    [Fact]
    public void Planner_SelectsExactAssetsAndAssetDigests()
    {
        var release = MakeRelease("v1.4.0",
            Asset("MicBridge.exe", "app", Hash("app")),
            Asset("MicBridge.Setup.exe", "setup", Hash("setup")),
            Asset("MicBridge-1.4.0-windows-x64.zip", "zip", Hash("zip")),
            Asset("SHA256SUMS.txt", "sums", null));

        var result = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0"));

        Assert.Equal(UpdatePlanStatus.UpdateAvailable, result.Status);
        var plan = result.Plan!;
        Assert.Equal("1.4.0", plan.VersionText);
        Assert.Equal("MicBridge.exe", plan.AppExe.Name);
        Assert.Equal(Hash("app"), plan.AppExe.Sha256);
        Assert.Equal("digest", plan.AppExe.ChecksumSource);
        Assert.Equal("MicBridge.Setup.exe", plan.SetupExe!.Name);
        Assert.Equal(Hash("setup"), plan.SetupExe.Sha256);
        Assert.Equal(ReleasePage, plan.ReleaseUrl);
    }

    [Fact]
    public void Planner_FallsBackToSha256SumsAndSetupIsOptional()
    {
        var release = MakeRelease("v1.4.0",
            Asset("MicBridge.exe", "app", null),
            Asset("SHA256SUMS.txt", "sums", null));
        var sums = new Dictionary<string, string> { ["MicBridge.exe"] = Hash("app") };

        var result = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0"), sums);

        Assert.Equal(UpdatePlanStatus.UpdateAvailable, result.Status);
        Assert.Equal(Hash("app"), result.Plan!.AppExe.Sha256);
        Assert.Equal(UpdatePlanner.ChecksumsAssetName, result.Plan.AppExe.ChecksumSource);
        Assert.Null(result.Plan.SetupExe);
    }

    [Fact]
    public void Planner_DigestTakesPrecedenceOverSums()
    {
        var release = MakeRelease("v1.4.0", Asset("MicBridge.exe", "app", Hash("app")));
        var sums = new Dictionary<string, string> { ["MicBridge.exe"] = Hash("other") };

        var result = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0"), sums);

        Assert.Equal(Hash("app"), result.Plan!.AppExe.Sha256);
        Assert.Equal("digest", result.Plan.AppExe.ChecksumSource);
    }

    [Fact]
    public void Planner_RequiresChecksumForExeAndSetup()
    {
        var noChecksum = UpdatePlanner.Create(MakeRelease("v1.4.0", Asset("MicBridge.exe", "app", null)), UpdateVersion.Parse("1.3.0"));
        Assert.Equal(UpdatePlanStatus.MissingChecksum, noChecksum.Status);
        Assert.Equal("MicBridge.exe", noChecksum.ErrorAssetName);

        var setupNoChecksum = UpdatePlanner.Create(
            MakeRelease("v1.4.0", Asset("MicBridge.exe", "app", Hash("app")), Asset("MicBridge.Setup.exe", "setup", null)),
            UpdateVersion.Parse("1.3.0"));
        Assert.Equal(UpdatePlanStatus.MissingChecksum, setupNoChecksum.Status);
        Assert.Equal("MicBridge.Setup.exe", setupNoChecksum.ErrorAssetName);
    }

    [Fact]
    public void Planner_RequiresExactMicBridgeAssetName()
    {
        var missing = UpdatePlanner.Create(
            MakeRelease("v1.4.0",
                Asset("micbridge.exe", "app", Hash("app")),
                Asset("MicBridge.exe.bak", "app2", Hash("app"))),
            UpdateVersion.Parse("1.3.0"));

        Assert.Equal(UpdatePlanStatus.MissingAsset, missing.Status);
        Assert.Equal("MicBridge.exe", missing.ErrorAssetName);
    }

    [Theory]
    [InlineData("v1.3.0")]
    [InlineData("v1.2.0")]
    public void Planner_ReportsUpToDateForSameOrOlderRelease(string tag)
    {
        var release = MakeRelease(tag, Asset("MicBridge.exe", "app", Hash("app")));
        var result = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0"));
        Assert.Equal(UpdatePlanStatus.UpToDate, result.Status);
        Assert.Null(result.Plan);
    }

    [Theory]
    [InlineData("https://api.github.com/repos/ghzcool/MicBridge/releases/latest", true)]
    [InlineData("https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.exe", true)]
    [InlineData("https://objects.githubusercontent.com/x", true)]
    [InlineData("https://release-assets.githubusercontent.com/x", true)]
    [InlineData("http://github.com/x", false)]
    [InlineData("https://evil.example/MicBridge.exe", false)]
    [InlineData("https://github.com.evil.example/x", false)]
    [InlineData("ftp://github.com/x", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void UpdateSecurity_AllowsOnlyHttpsGitHubHosts(string? url, bool expected)
    {
        Assert.Equal(expected, UpdateSecurity.IsAllowedHttpsUrl(url));
    }

    [Fact]
    public void StateMachine_TransitionsCheckDownloadErrorAndRestart()
    {
        var initial = UpdateStateMachine.Initial();
        Assert.Equal(UpdateUiPhase.Idle, initial.Phase);

        var checking = UpdateStateMachine.BeginCheck();
        Assert.Equal(UpdateUiPhase.Checking, checking.Phase);

        var plan = UpdatePlanner.Create(MakeRelease("v1.4.0", Asset("MicBridge.exe", "app", Hash("app"))), UpdateVersion.Parse("1.3.0")).Plan!;
        var available = UpdateStateMachine.ApplyCheckResult(new UpdateCheckResult(UpdateCheckKind.Available, plan, plan.VersionText, ReleaseUrl: plan.ReleaseUrl), manual: true);
        Assert.Equal(UpdateUiPhase.Available, available.Phase);
        Assert.Equal("1.4.0", available.Version);

        var upToDate = UpdateStateMachine.ApplyCheckResult(new UpdateCheckResult(UpdateCheckKind.UpToDate, null, "1.3.0"), manual: true);
        Assert.Equal(UpdateUiPhase.UpToDate, upToDate.Phase);

        var manualError = UpdateStateMachine.ApplyCheckResult(new UpdateCheckResult(UpdateCheckKind.Error, null, ErrorKind: UpdateErrorKind.Network), manual: true);
        Assert.Equal(UpdateUiPhase.Error, manualError.Phase);
        Assert.Equal(UpdateErrorKind.Network, manualError.ErrorKind);

        var autoError = UpdateStateMachine.ApplyCheckResult(new UpdateCheckResult(UpdateCheckKind.Error, null, ErrorKind: UpdateErrorKind.Network), manual: false);
        Assert.Equal(UpdateUiPhase.Idle, autoError.Phase);

        var downloading = UpdateStateMachine.BeginDownload(plan);
        Assert.Equal(UpdateUiPhase.Downloading, downloading.Phase);
        Assert.Equal(0, downloading.Progress);
        var progress = UpdateStateMachine.WithDownloadProgress(downloading, 42);
        Assert.Equal(42, progress.Progress);
        Assert.Equal(100, UpdateStateMachine.WithDownloadProgress(downloading, 150).Progress);

        var restarting = UpdateStateMachine.Restarting("1.4.0");
        Assert.Equal(UpdateUiPhase.Restarting, restarting.Phase);
        Assert.Equal(100, restarting.Progress);
    }

    [Fact]
    public void Presentation_MapsErrorsAndReleasePageAction()
    {
        Assert.Equal(L.UpdateErrorMissingAsset, UpdatePresentation.ErrorKey(UpdateErrorKind.MissingAsset));
        Assert.Equal(L.UpdateErrorChecksum, UpdatePresentation.ErrorKey(UpdateErrorKind.MissingChecksum));
        Assert.Equal(L.UpdateErrorChecksum, UpdatePresentation.ErrorKey(UpdateErrorKind.ChecksumMismatch));
        Assert.Equal(L.UpdateErrorDownload, UpdatePresentation.ErrorKey(UpdateErrorKind.Download));
        Assert.Equal(L.UpdateErrorNotWritable, UpdatePresentation.ErrorKey(UpdateErrorKind.DirectoryNotWritable));
        Assert.Equal(L.UpdateErrorInstall, UpdatePresentation.ErrorKey(UpdateErrorKind.Install));
        Assert.Equal(L.UpdateErrorCheck, UpdatePresentation.ErrorKey(UpdateErrorKind.Network));

        var notWritable = UpdateStateMachine.Fail(UpdateErrorKind.DirectoryNotWritable, "1.4.0", ReleasePage);
        Assert.True(UpdatePresentation.OffersReleasePage(notWritable));
        Assert.False(UpdatePresentation.OffersReleasePage(UpdateStateMachine.Fail(UpdateErrorKind.Network)));
    }

    [Fact]
    public void ApplyScript_ContainsWaitCopyRestartAndErrorLog()
    {
        string script = UpdateApplyScriptBuilder.Build(new UpdateApplyScriptOptions(
            @"C:\Program Files\MicBridge 100%\app",
            4321,
            @"C:\Users\User\AppData\Local\MicBridge\logs",
            @"C:\Users\User\AppData\Local\MicBridge\logs\update-error.log"));

        Assert.Contains("@echo off", script);
        Assert.Contains("set \"SRC=%~dp0\"", script);
        Assert.Contains("set \"DST=C:\\Program Files\\MicBridge 100%%\\app\"", script);
        Assert.Contains("set \"PID=4321\"", script);
        Assert.Contains("tasklist /FI \"PID eq %PID%\"", script);
        Assert.Contains(":wait", script);
        Assert.Contains("goto wait", script);
        Assert.Contains("copy /Y \"%SRC%%EXE%\" \"%DST%\\%EXE%\"", script);
        Assert.Contains("if exist \"%SRC%%SETUP%\"", script);
        Assert.Contains("copy /Y \"%SRC%%SETUP%\" \"%DST%\\%SETUP%\"", script);
        Assert.Contains("start \"\" \"%DST%\\%EXE%\"", script);
        Assert.Contains("del /F /Q \"%~f0\"", script);
        Assert.Contains(":fail", script);
        Assert.Contains("MicBridge update failed", script);
        Assert.Contains("update-error.log", script);
        Assert.Contains("\r\n", script);
    }

    [Fact]
    public void UpdateInstallIo_ChecksWritableDirectory()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mb_update_io_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.True(UpdateInstallIo.IsDirectoryWritable(dir));
            Assert.False(UpdateInstallIo.IsDirectoryWritable(Path.Combine(dir, "missing")));
            string file = Path.Combine(dir, "file.txt");
            File.WriteAllText(file, "x");
            Assert.False(UpdateInstallIo.IsDirectoryWritable(file));
            Assert.False(UpdateInstallIo.IsDirectoryWritable(null));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task UpdateService_CheckAsync_ReturnsAvailablePlanAndSendsRequiredHeaders()
    {
        string body = MakeReleaseJson("v1.4.0",
            AssetJson("MicBridge.exe", "app", Hash("app")),
            AssetJson("MicBridge.Setup.exe", "setup", Hash("setup")));
        var handler = new FakeHandler(req =>
        {
            Assert.Equal(ApiUrl, req.RequestUri!.ToString());
            Assert.Equal("MicBridge/1.3.0", req.Headers.UserAgent.ToString());
            Assert.Contains("application/vnd.github+json", req.Headers.Accept.ToString());
            return JsonResponse(body);
        });
        using var service = new UpdateService(new HttpClient(handler), ApiUrl, "1.3.0", Path.GetTempPath());

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckKind.Available, result.Kind);
        Assert.Equal("1.4.0", result.Plan!.VersionText);
        Assert.Equal(Hash("app"), result.Plan.AppExe.Sha256);
        Assert.Equal(Hash("setup"), result.Plan.SetupExe!.Sha256);
    }

    [Fact]
    public async Task UpdateService_CheckAsync_UpToDateForOlderRelease()
    {
        string body = MakeReleaseJson("v1.2.0", AssetJson("MicBridge.exe", "app", Hash("app")));
        var handler = new FakeHandler(_ => JsonResponse(body));
        using var service = new UpdateService(new HttpClient(handler), ApiUrl, "1.3.0", Path.GetTempPath());

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckKind.UpToDate, result.Kind);
        Assert.Null(result.Plan);
    }

    [Fact]
    public async Task UpdateService_CheckAsync_DownloadsSha256SumsWhenDigestMissing()
    {
        string exeDirect = "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.exe";
        string sumsDirect = "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/SHA256SUMS.txt";
        string body = $$"""
        {
          "tag_name": "v1.4.0",
          "html_url": "{{ReleasePage}}",
          "draft": false,
          "prerelease": false,
          "assets": [
            { "name": "MicBridge.exe", "browser_download_url": "{{exeDirect}}" },
            { "name": "SHA256SUMS.txt", "browser_download_url": "{{sumsDirect}}" }
          ]
        }
        """;
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.ToString() == ApiUrl)
                return JsonResponse(body);
            if (req.RequestUri.ToString() == sumsDirect)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{Hash("app")}  MicBridge.exe\n", Encoding.UTF8, "text/plain") };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var service = new UpdateService(new HttpClient(handler), ApiUrl, "1.3.0", Path.GetTempPath());

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckKind.Available, result.Kind);
        Assert.Equal(Hash("app"), result.Plan!.AppExe.Sha256);
        Assert.Equal(UpdatePlanner.ChecksumsAssetName, result.Plan.AppExe.ChecksumSource);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task UpdateService_CheckAsync_ReportsMissingChecksumAndMissingAssetAndBadResponse()
    {
        string missingChecksum = MakeReleaseJson("v1.4.0", AssetJson("MicBridge.exe", "app", null));
        using (var service = new UpdateService(new HttpClient(new FakeHandler(_ => JsonResponse(missingChecksum))), ApiUrl, "1.3.0", Path.GetTempPath()))
        {
            var result = await service.CheckAsync();
            Assert.Equal(UpdateCheckKind.Error, result.Kind);
            Assert.Equal(UpdateErrorKind.MissingChecksum, result.ErrorKind);
        }

        string missingAsset = MakeReleaseJson("v1.4.0", AssetJson("other.exe", "app", Hash("app")));
        using (var service = new UpdateService(new HttpClient(new FakeHandler(_ => JsonResponse(missingAsset))), ApiUrl, "1.3.0", Path.GetTempPath()))
        {
            var result = await service.CheckAsync();
            Assert.Equal(UpdateCheckKind.Error, result.Kind);
            Assert.Equal(UpdateErrorKind.MissingAsset, result.ErrorKind);
        }

        using (var service = new UpdateService(new HttpClient(new FakeHandler(_ => JsonResponse("{bad json"))), ApiUrl, "1.3.0", Path.GetTempPath()))
        {
            var result = await service.CheckAsync();
            Assert.Equal(UpdateCheckKind.Error, result.Kind);
            Assert.Equal(UpdateErrorKind.InvalidResponse, result.ErrorKind);
        }

        using (var service = new UpdateService(new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))), ApiUrl, "1.3.0", Path.GetTempPath()))
        {
            var result = await service.CheckAsync();
            Assert.Equal(UpdateCheckKind.Error, result.Kind);
            Assert.Equal(UpdateErrorKind.Network, result.ErrorKind);
        }
    }

    [Fact]
    public async Task UpdateService_CheckAsync_RejectsDraftRelease()
    {
        string body = MakeReleaseJson("v1.4.0", true, AssetJson("MicBridge.exe", "app", Hash("app")));
        using var service = new UpdateService(new HttpClient(new FakeHandler(_ => JsonResponse(body))), ApiUrl, "1.3.0", Path.GetTempPath());
        var result = await service.CheckAsync();
        Assert.Equal(UpdateCheckKind.Error, result.Kind);
        Assert.Equal(UpdateErrorKind.NotPublished, result.ErrorKind);
    }

    [Fact]
    public async Task UpdateService_DownloadAsync_VerifiesSha256AndWritesFiles()
    {
        byte[] appBytes = Encoding.UTF8.GetBytes("new-micbridge-exe");
        byte[] setupBytes = Encoding.UTF8.GetBytes("new-setup-exe");
        string appHash = Sha(appBytes);
        string setupHash = Sha(setupBytes);
        string appUrl = "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.exe";
        string setupUrl = "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.Setup.exe";
        var release = MakeRelease("v1.4.0",
            Asset("MicBridge.exe", appUrl, appHash),
            Asset("MicBridge.Setup.exe", setupUrl, setupHash));
        var plan = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0")).Plan!;
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.ToString() == appUrl) return BytesResponse(appBytes);
            if (req.RequestUri.ToString() == setupUrl) return BytesResponse(setupBytes);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        string root = Path.Combine(Path.GetTempPath(), "mb_update_dl_" + Guid.NewGuid().ToString("N"));
        try
        {
            using var service = new UpdateService(new HttpClient(handler), ApiUrl, "1.3.0", root);
            var progress = new List<int>();
            var download = await service.DownloadAsync(plan, new SyncProgress(progress.Add));

            Assert.True(File.Exists(download.ExePath));
            Assert.True(File.Exists(download.SetupPath));
            Assert.Equal(appBytes, await File.ReadAllBytesAsync(download.ExePath));
            Assert.Equal(setupBytes, await File.ReadAllBytesAsync(download.SetupPath!));
            Assert.Equal(root, Path.GetDirectoryName(Path.GetDirectoryName(download.ExePath)));
            Assert.Contains(100, progress);
            Assert.All(progress, p => Assert.InRange(p, 0, 100));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task UpdateService_DownloadAsync_DeletesFileOnChecksumMismatch()
    {
        byte[] wrong = Encoding.UTF8.GetBytes("tampered");
        string appUrl = "https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/MicBridge.exe";
        var release = MakeRelease("v1.4.0", Asset("MicBridge.exe", appUrl, Hash("expected")));
        var plan = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0")).Plan!;
        var handler = new FakeHandler(_ => BytesResponse(wrong));
        string root = Path.Combine(Path.GetTempPath(), "mb_update_bad_" + Guid.NewGuid().ToString("N"));
        try
        {
            using var service = new UpdateService(new HttpClient(handler), ApiUrl, "1.3.0", root);
            var ex = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(plan));
            Assert.Equal(UpdateErrorKind.ChecksumMismatch, ex.Kind);
            string dir = Path.Combine(root, "1.4.0");
            Assert.False(File.Exists(Path.Combine(dir, "MicBridge.exe")));
            Assert.False(File.Exists(Path.Combine(dir, "MicBridge.exe.part")));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task UpdateService_DownloadAsync_RejectsNonGitHubUrlWithoutRequest()
    {
        string appUrl = "https://evil.example/MicBridge.exe";
        var release = MakeRelease("v1.4.0", Asset("MicBridge.exe", appUrl, Hash("app")));
        var plan = UpdatePlanner.Create(release, UpdateVersion.Parse("1.3.0")).Plan!;
        var handler = new FakeHandler(_ => BytesResponse(new byte[] { 1 }));
        string root = Path.Combine(Path.GetTempPath(), "mb_update_url_" + Guid.NewGuid().ToString("N"));
        try
        {
            using var service = new UpdateService(new HttpClient(handler), ApiUrl, "1.3.0", root);
            var ex = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(plan));
            Assert.Equal(UpdateErrorKind.Download, ex.Kind);
            Assert.Empty(handler.Requests);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static string Hash(string seed) => Sha(Encoding.UTF8.GetBytes("payload-" + seed));

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static ReleaseAsset Asset(string name, string urlSuffix, string? hash) =>
        new(name,
            urlSuffix.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? urlSuffix
                : $"https://github.com/ghzcool/MicBridge/releases/download/v1.4.0/{urlSuffix}",
            hash == null ? null : "sha256:" + hash);

    private static ReleaseInfo MakeRelease(string tag, params ReleaseAsset[] assets) =>
        new(tag, ReleasePage, false, false, assets);

    private static string AssetJson(string name, string url, string? hash)
    {
        string digest = hash == null ? "null" : $"\"sha256:{hash}\"";
        return $"{{\"name\":\"{name}\",\"browser_download_url\":\"{url}\",\"digest\":{digest}}}";
    }

    private static string MakeReleaseJson(string tag, params string[] assetsJson) => MakeReleaseJson(tag, false, assetsJson);

    private static string MakeReleaseJson(string tag, bool draft, params string[] assetsJson)
    {
        return $$"""
        {
          "tag_name": "{{tag}}",
          "html_url": "{{ReleasePage}}",
          "draft": {{(draft ? "true" : "false")}},
          "prerelease": false,
          "assets": [ {{string.Join(",", assetsJson)}} ]
        }
        """;
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage BytesResponse(byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentLength = bytes.Length;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public List<HttpRequestMessage> Requests { get; } = new();

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var response = _responder(request);
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }

    private sealed class SyncProgress : IProgress<int>
    {
        private readonly Action<int> _report;
        public SyncProgress(Action<int> report) => _report = report;
        public void Report(int value) => _report(value);
    }
}
