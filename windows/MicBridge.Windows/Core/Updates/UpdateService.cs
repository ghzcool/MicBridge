using System.Net.Http.Headers;
using System.Text;

namespace MicBridge.Core.Updates;

/// <summary>
/// Проверка обновлений из GitHub Releases и загрузка ассетов с проверкой SHA-256.
/// HttpClient можно подменить для unit-тестов; URL и текущая версия также инъецируются.
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string DefaultApiUrl = "https://api.github.com/repos/ghzcool/MicBridge/releases/latest";
    public static readonly TimeSpan DefaultCheckTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly string _apiUrl;
    private readonly string _currentVersionText;
    private readonly string _updatesRoot;
    private readonly TimeSpan _checkTimeout;
    private bool _disposed;

    public string UpdatesRoot => _updatesRoot;

    public UpdateService(
        HttpClient? httpClient = null,
        string? apiUrl = null,
        string? currentVersion = null,
        string? updatesRoot = null,
        TimeSpan? checkTimeout = null)
    {
        if (httpClient == null)
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = true };
            _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            _ownsHttp = true;
        }
        else
        {
            _http = httpClient;
            _ownsHttp = false;
        }
        _apiUrl = string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl.Trim();
        _currentVersionText = string.IsNullOrWhiteSpace(currentVersion) ? AppInfo.Version : currentVersion.Trim();
        _updatesRoot = string.IsNullOrWhiteSpace(updatesRoot)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MicBridge", "updates")
            : updatesRoot;
        _checkTimeout = checkTimeout.HasValue && checkTimeout.Value > TimeSpan.Zero ? checkTimeout.Value : DefaultCheckTimeout;
    }

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!UpdateVersion.TryParse(_currentVersionText, out UpdateVersion current))
            return Error(UpdateErrorKind.InvalidResponse, $"invalid current version: {_currentVersionText}");
        if (!UpdateSecurity.IsAllowedHttpsUrl(_apiUrl))
            return Error(UpdateErrorKind.Network, $"API URL is not allowed: {_apiUrl}");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_checkTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _apiUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.TryAddWithoutValidation("User-Agent", $"MicBridge/{_currentVersionText}");
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
            if (!UpdateSecurity.IsAllowedHttpsUrl(response.RequestMessage?.RequestUri?.ToString()))
                return Error(UpdateErrorKind.InvalidResponse, "redirected to a non-GitHub URL");
            if (!response.IsSuccessStatusCode)
                return Error(UpdateErrorKind.Network, $"GitHub API returned {(int)response.StatusCode}");

            string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            var parsed = ReleaseParser.Parse(json);
            switch (parsed.Status)
            {
                case ReleaseParseStatus.NotPublished:
                    return Error(UpdateErrorKind.NotPublished, parsed.Error);
                case ReleaseParseStatus.InvalidJson:
                case ReleaseParseStatus.MissingTag:
                case ReleaseParseStatus.InvalidVersion:
                    return Error(UpdateErrorKind.InvalidResponse, parsed.Error);
            }

            var release = parsed.Release!;
            if (!parsed.Version.IsNewerThan(current))
                return new UpdateCheckResult(UpdateCheckKind.UpToDate, null, parsed.Version.ToString(), Release: release, ReleaseUrl: ReleaseUrlOf(release));

            var planResult = UpdatePlanner.Create(release, current);
            if (planResult.Status == UpdatePlanStatus.MissingChecksum)
            {
                var sumsAsset = release.Assets.FirstOrDefault(a =>
                    string.Equals(a.Name, UpdatePlanner.ChecksumsAssetName, StringComparison.Ordinal));
                if (sumsAsset != null && UpdateSecurity.IsAllowedHttpsUrl(sumsAsset.DownloadUrl))
                {
                    string sumsText = await DownloadStringAsync(sumsAsset.DownloadUrl, timeout.Token).ConfigureAwait(false);
                    var sums = ChecksumFileParser.Parse(sumsText);
                    planResult = UpdatePlanner.Create(release, current, sums);
                }
            }

            switch (planResult.Status)
            {
                case UpdatePlanStatus.UpdateAvailable:
                    var plan = planResult.Plan!;
                    return new UpdateCheckResult(
                        UpdateCheckKind.Available,
                        plan,
                        plan.VersionText,
                        ReleaseUrl: plan.ReleaseUrl,
                        Release: release);

                case UpdatePlanStatus.UpToDate:
                    return new UpdateCheckResult(UpdateCheckKind.UpToDate, null, parsed.Version.ToString(), Release: release, ReleaseUrl: ReleaseUrlOf(release));

                case UpdatePlanStatus.MissingAsset:
                    return Error(UpdateErrorKind.MissingAsset, planResult.Detail ?? "release asset is missing", release);

                case UpdatePlanStatus.MissingChecksum:
                    return Error(UpdateErrorKind.MissingChecksum, planResult.Detail ?? "checksum is missing", release);

                case UpdatePlanStatus.NotPublished:
                    return Error(UpdateErrorKind.NotPublished, planResult.Detail ?? "release is not published", release);

                default:
                    return Error(UpdateErrorKind.InvalidResponse, planResult.Detail ?? "invalid release", release);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Error(UpdateErrorKind.Network, "update check timed out");
        }
        catch (UpdateException ex)
        {
            return Error(ex.Kind, ex.Message);
        }
        catch (HttpRequestException ex)
        {
            return Error(UpdateErrorKind.Network, ex.Message);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return Error(UpdateErrorKind.InvalidResponse, ex.Message);
        }
    }

    public async Task<UpdateDownloadResult> DownloadAsync(
        UpdatePlan plan,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (plan == null)
            throw new ArgumentNullException(nameof(plan));
        string targetDir = Path.Combine(_updatesRoot, plan.VersionText);
        Directory.CreateDirectory(targetDir);

        var files = new List<UpdateAssetPlan> { plan.AppExe };
        if (plan.SetupExe != null)
            files.Add(plan.SetupExe);

        string? exePath = null;
        string? setupPath = null;
        for (int index = 0; index < files.Count; index++)
        {
            var asset = files[index];
            progress?.Report((int)(index * 100.0 / files.Count));
            string path = Path.Combine(targetDir, asset.Name);
            int fileIndex = index;
            int fileCount = files.Count;
            await DownloadOneAsync(
                asset,
                path,
                (written, total) =>
                {
                    double fraction = total.HasValue && total.Value > 0
                        ? Math.Min(0.999, (double)written / total.Value)
                        : 0.5;
                    int percent = (int)Math.Clamp((fileIndex + fraction) * 100.0 / fileCount, 0, 99);
                    progress?.Report(percent);
                },
                cancellationToken).ConfigureAwait(false);

            if (index == 0)
                exePath = path;
            else
                setupPath = path;
        }

        progress?.Report(100);
        return new UpdateDownloadResult(targetDir, exePath!, setupPath);
    }

    /// <summary>
    /// Проверяет доступность каталога программы для записи, создаёт apply-update.cmd и запускает его
    /// отдельным скрытым процессом cmd.exe (вне процесса приложения). Вызывается перед корректным выходом.
    /// </summary>
    public string PrepareAndLaunchInstaller(
        UpdatePlan plan,
        UpdateDownloadResult download,
        string currentExePath,
        int processId,
        string errorLogPath)
    {
        if (plan == null) throw new ArgumentNullException(nameof(plan));
        if (download == null) throw new ArgumentNullException(nameof(download));
        if (string.IsNullOrWhiteSpace(currentExePath))
            throw new UpdateException(UpdateErrorKind.Install, "Current executable path is unknown");

        string? targetDir = Path.GetDirectoryName(currentExePath);
        if (string.IsNullOrWhiteSpace(targetDir) || !UpdateInstallIo.IsDirectoryWritable(targetDir))
            throw new UpdateException(UpdateErrorKind.DirectoryNotWritable, $"Program directory is not writable: {targetDir}");
        if (!File.Exists(download.ExePath) || !string.Equals(Path.GetDirectoryName(download.ExePath), download.Directory, StringComparison.OrdinalIgnoreCase))
            throw new UpdateException(UpdateErrorKind.Install, $"Downloaded MicBridge.exe not found: {download.ExePath}");
        if (download.SetupPath != null && !File.Exists(download.SetupPath))
            throw new UpdateException(UpdateErrorKind.Install, $"Downloaded MicBridge.Setup.exe not found: {download.SetupPath}");

        string logDir = UpdateInstallIo.EnsureLogDirectory(errorLogPath);
        string scriptPath = Path.Combine(download.Directory, "apply-update.cmd");
        string script = UpdateApplyScriptBuilder.Build(new UpdateApplyScriptOptions(
            targetDir,
            processId,
            logDir,
            errorLogPath,
            plan.AppExe.Name,
            plan.SetupExe?.Name ?? UpdatePlanner.SetupAssetName));
        try
        {
            File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex)
        {
            throw new UpdateException(UpdateErrorKind.Install, $"Could not write update script: {ex.Message}", ex);
        }

        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c call \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = targetDir,
            };
            var process = System.Diagnostics.Process.Start(psi);
            if (process == null)
                throw new InvalidOperationException("cmd.exe did not start");
            AppLog.Info($"Запущен помощник обновления apply-update.cmd (PID {processId}), скрипт: {scriptPath}");
        }
        catch (Exception ex)
        {
            throw new UpdateException(UpdateErrorKind.Install, $"Could not start update helper: {ex.Message}", ex);
        }
        return scriptPath;
    }

    private async Task DownloadOneAsync(
        UpdateAssetPlan asset,
        string destinationPath,
        Action<long, long?> onProgress,
        CancellationToken cancellationToken)
    {
        if (!DigestParser.TryNormalizeSha256(asset.Sha256, out string expectedSha))
            throw new UpdateException(UpdateErrorKind.MissingChecksum, $"Expected SHA-256 is missing for {asset.Name}");
        if (!UpdateSecurity.IsAllowedHttpsUrl(asset.DownloadUrl))
            throw new UpdateException(UpdateErrorKind.Download, $"Download URL is not allowed: {asset.DownloadUrl}");

        string partPath = destinationPath + ".part";
        try
        {
            if (File.Exists(partPath))
                File.Delete(partPath);

            using var response = await _http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!UpdateSecurity.IsAllowedHttpsUrl(response.RequestMessage?.RequestUri?.ToString()))
                throw new UpdateException(UpdateErrorKind.Download, "Download redirected to a non-GitHub URL");
            if (!response.IsSuccessStatusCode)
                throw new UpdateException(UpdateErrorKind.Download, $"Download failed with HTTP {(int)response.StatusCode} for {asset.Name}");

            long? totalLength = response.Content.Headers.ContentLength;
            using (var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            using (var target = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                long written = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    written += read;
                    onProgress(written, totalLength);
                }
                await target.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            string actualSha = UpdateHashing.ComputeFileSha256(partPath);
            if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(partPath);
                throw new UpdateException(UpdateErrorKind.ChecksumMismatch, $"SHA-256 mismatch for {asset.Name}: expected {expectedSha}, got {actualSha}");
            }

            File.Move(partPath, destinationPath, overwrite: true);
        }
        catch (UpdateException)
        {
            TryDelete(partPath);
            throw;
        }
        catch (OperationCanceledException)
        {
            TryDelete(partPath);
            throw;
        }
        catch (Exception ex)
        {
            TryDelete(partPath);
            throw new UpdateException(UpdateErrorKind.Download, $"Could not download {asset.Name}: {ex.Message}", ex);
        }
    }

    private async Task<string> DownloadStringAsync(string url, CancellationToken cancellationToken)
    {
        if (!UpdateSecurity.IsAllowedHttpsUrl(url))
            throw new UpdateException(UpdateErrorKind.Download, $"Download URL is not allowed: {url}");
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
        if (!UpdateSecurity.IsAllowedHttpsUrl(response.RequestMessage?.RequestUri?.ToString()))
            throw new UpdateException(UpdateErrorKind.Download, "Download redirected to a non-GitHub URL");
        if (!response.IsSuccessStatusCode)
            throw new UpdateException(UpdateErrorKind.Download, $"Download failed with HTTP {(int)response.StatusCode}");
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ReleaseUrlOf(ReleaseInfo? release) =>
        release != null && !string.IsNullOrWhiteSpace(release.HtmlUrl) && UpdateSecurity.IsAllowedHttpsUrl(release.HtmlUrl)
            ? release.HtmlUrl!
            : UpdateSecurity.ReleasePageFallback;

    private static UpdateCheckResult Error(UpdateErrorKind kind, string? detail, ReleaseInfo? release = null) =>
        new(UpdateCheckKind.Error, null, ErrorKind: kind, Detail: detail, ReleaseUrl: ReleaseUrlOf(release), Release: release);

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_ownsHttp)
            _http.Dispose();
    }
}
