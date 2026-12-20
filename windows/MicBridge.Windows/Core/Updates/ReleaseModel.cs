using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MicBridge.Core.Updates;

public enum UpdateErrorKind
{
    None,
    Network,
    InvalidResponse,
    NotPublished,
    MissingAsset,
    MissingChecksum,
    ChecksumMismatch,
    Download,
    DirectoryNotWritable,
    Install,
}

public sealed class UpdateException : Exception
{
    public UpdateErrorKind Kind { get; }

    public UpdateException(UpdateErrorKind kind, string message, Exception? inner = null) : base(message, inner)
    {
        Kind = kind;
    }
}

public sealed record ReleaseAsset(string Name, string DownloadUrl, string? Digest);

public sealed record ReleaseInfo(string TagName, string? HtmlUrl, bool Draft, bool Prerelease, IReadOnlyList<ReleaseAsset> Assets);

public enum ReleaseParseStatus
{
    Ok,
    InvalidJson,
    MissingTag,
    InvalidVersion,
    NotPublished,
}

public sealed record ReleaseParseResult(ReleaseParseStatus Status, ReleaseInfo? Release, UpdateVersion Version, string? Error);

public static class ReleaseParser
{
    public static ReleaseParseResult Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new ReleaseParseResult(ReleaseParseStatus.InvalidJson, null, default, "empty response");

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new ReleaseParseResult(ReleaseParseStatus.InvalidJson, null, default, "release must be a JSON object");

            if (!root.TryGetProperty("tag_name", out var tagProp) || tagProp.ValueKind != JsonValueKind.String)
                return new ReleaseParseResult(ReleaseParseStatus.MissingTag, null, default, "release tag_name missing");
            string tag = (tagProp.GetString() ?? string.Empty).Trim();
            if (tag.Length == 0)
                return new ReleaseParseResult(ReleaseParseStatus.MissingTag, null, default, "release tag_name is empty");

            bool draft = ReadBool(root, "draft");
            bool prerelease = ReadBool(root, "prerelease");
            string? htmlUrl = null;
            if (root.TryGetProperty("html_url", out var htmlProp) && htmlProp.ValueKind == JsonValueKind.String)
                htmlUrl = htmlProp.GetString();

            var assets = new List<ReleaseAsset>();
            if (root.TryGetProperty("assets", out var assetsProp))
            {
                if (assetsProp.ValueKind != JsonValueKind.Array)
                    return new ReleaseParseResult(ReleaseParseStatus.InvalidJson, null, default, "assets must be an array");
                foreach (var item in assetsProp.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                        continue;
                    string? name = null, url = null, digest = null;
                    if (item.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
                        name = nameProp.GetString();
                    if (item.TryGetProperty("browser_download_url", out var urlProp) && urlProp.ValueKind == JsonValueKind.String)
                        url = urlProp.GetString();
                    if (item.TryGetProperty("digest", out var digestProp) && digestProp.ValueKind == JsonValueKind.String)
                        digest = digestProp.GetString();
                    if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(url))
                        assets.Add(new ReleaseAsset(name!, url!, string.IsNullOrWhiteSpace(digest) ? null : digest));
                }
            }

            if (!UpdateVersion.TryParse(tag, out var version))
                return new ReleaseParseResult(ReleaseParseStatus.InvalidVersion, null, default, $"invalid release version: '{tag}'");

            var release = new ReleaseInfo(tag, string.IsNullOrWhiteSpace(htmlUrl) ? null : htmlUrl, draft, prerelease, assets);
            if (draft || prerelease)
                return new ReleaseParseResult(ReleaseParseStatus.NotPublished, release, version, "release is draft or prerelease");
            return new ReleaseParseResult(ReleaseParseStatus.Ok, release, version, null);
        }
        catch (JsonException ex)
        {
            return new ReleaseParseResult(ReleaseParseStatus.InvalidJson, null, default, ex.Message);
        }
    }

    private static bool ReadBool(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var prop))
            return false;
        if (prop.ValueKind == JsonValueKind.True) return true;
        if (prop.ValueKind == JsonValueKind.False) return false;
        throw new JsonException($"'{name}' must be boolean");
    }
}

public static class DigestParser
{
    public static bool TryParseSha256(string? digest, out string hex)
    {
        hex = string.Empty;
        if (string.IsNullOrWhiteSpace(digest))
            return false;
        string value = digest.Trim();
        const string prefix = "sha256:";
        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;
        return TryNormalizeSha256(value.Substring(prefix.Length), out hex);
    }

    public static bool TryNormalizeSha256(string? value, out string hex)
    {
        hex = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
            return false;
        string v = value.Trim();
        if (v.Length != 64)
            return false;
        foreach (char c in v)
        {
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!ok)
                return false;
        }
        hex = v.ToLowerInvariant();
        return true;
    }
}

public static class ChecksumFileParser
{
    /// <summary>Разбирает SHA256SUMS.txt формата «hex  filename» (допускается «*filename» и комментарии/пустые строки).</summary>
    public static IReadOnlyDictionary<string, string> Parse(string? content)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(content))
            return result;
        foreach (string rawLine in content.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            int pos = 0;
            while (pos < line.Length && !char.IsWhiteSpace(line[pos]))
                pos++;
            if (pos <= 0 || pos >= line.Length)
                continue;
            string hashPart = line.Substring(0, pos);
            string name = line.Substring(pos).TrimStart();
            if (name.StartsWith('*'))
                name = name.Substring(1);
            if (name.Length == 0)
                continue;
            if (DigestParser.TryNormalizeSha256(hashPart, out string hex))
                result[name] = hex;
        }
        return result;
    }
}

public static class UpdateHashing
{
    public static string ComputeFileSha256(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }
}

public static class UpdateSecurity
{
    public const string ReleasePageFallback = "https://github.com/ghzcool/MicBridge/releases";

    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "api.github.com",
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };

    public static bool IsAllowedHttpsUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri))
            return false;
        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
               AllowedHosts.Contains(uri.Host);
    }
}

public enum UpdatePlanStatus
{
    UpdateAvailable,
    UpToDate,
    NotPublished,
    InvalidVersion,
    MissingAsset,
    MissingChecksum,
}

public sealed record UpdateAssetPlan(string Name, string DownloadUrl, string Sha256, string ChecksumSource);

public sealed record UpdatePlan(
    UpdateVersion Version,
    string VersionText,
    UpdateAssetPlan AppExe,
    UpdateAssetPlan? SetupExe,
    string ReleaseUrl);

public sealed record UpdatePlanResult(UpdatePlanStatus Status, UpdatePlan? Plan, string? ErrorAssetName = null, string? Detail = null);

public static class UpdatePlanner
{
    public const string AppExeAssetName = "MicBridge.exe";
    public const string SetupAssetName = "MicBridge.Setup.exe";
    public const string ChecksumsAssetName = "SHA256SUMS.txt";

    public static UpdatePlanResult Create(
        ReleaseInfo? release,
        UpdateVersion currentVersion,
        IReadOnlyDictionary<string, string>? sums = null)
    {
        if (release == null)
            return new UpdatePlanResult(UpdatePlanStatus.InvalidVersion, null, Detail: "release is missing");
        if (release.Draft || release.Prerelease)
            return new UpdatePlanResult(UpdatePlanStatus.NotPublished, null, Detail: "release is draft or prerelease");
        if (!UpdateVersion.TryParse(release.TagName, out UpdateVersion version))
            return new UpdatePlanResult(UpdatePlanStatus.InvalidVersion, null, Detail: $"invalid release version: '{release.TagName}'");
        if (!version.IsNewerThan(currentVersion))
            return new UpdatePlanResult(UpdatePlanStatus.UpToDate, null, Detail: version.ToString());

        var exe = release.Assets.FirstOrDefault(a => string.Equals(a.Name, AppExeAssetName, StringComparison.Ordinal));
        if (exe == null)
            return new UpdatePlanResult(UpdatePlanStatus.MissingAsset, null, AppExeAssetName, "MicBridge.exe asset missing");

        if (!TryResolveChecksum(exe, sums, out string exeSha, out string exeSource))
            return new UpdatePlanResult(UpdatePlanStatus.MissingChecksum, null, AppExeAssetName, "checksum missing for MicBridge.exe");

        var setup = release.Assets.FirstOrDefault(a => string.Equals(a.Name, SetupAssetName, StringComparison.Ordinal));
        UpdateAssetPlan? setupPlan = null;
        if (setup != null)
        {
            if (!TryResolveChecksum(setup, sums, out string setupSha, out string setupSource))
                return new UpdatePlanResult(UpdatePlanStatus.MissingChecksum, null, SetupAssetName, "checksum missing for MicBridge.Setup.exe");
            setupPlan = new UpdateAssetPlan(setup.Name, setup.DownloadUrl, setupSha, setupSource);
        }

        string releaseUrl = !string.IsNullOrWhiteSpace(release.HtmlUrl) && UpdateSecurity.IsAllowedHttpsUrl(release.HtmlUrl)
            ? release.HtmlUrl!
            : UpdateSecurity.ReleasePageFallback;
        var plan = new UpdatePlan(
            version,
            version.ToString(),
            new UpdateAssetPlan(exe.Name, exe.DownloadUrl, exeSha, exeSource),
            setupPlan,
            releaseUrl);
        return new UpdatePlanResult(UpdatePlanStatus.UpdateAvailable, plan);
    }

    private static bool TryResolveChecksum(ReleaseAsset asset, IReadOnlyDictionary<string, string>? sums, out string hash, out string source)
    {
        if (DigestParser.TryParseSha256(asset.Digest, out hash))
        {
            source = "digest";
            return true;
        }
        if (sums != null && sums.TryGetValue(asset.Name, out string? sum) && DigestParser.TryNormalizeSha256(sum, out hash))
        {
            source = ChecksumsAssetName;
            return true;
        }
        hash = string.Empty;
        source = string.Empty;
        return false;
    }
}

public enum UpdateCheckKind
{
    UpToDate,
    Available,
    Error,
}

public sealed record UpdateCheckResult(
    UpdateCheckKind Kind,
    UpdatePlan? Plan,
    string? Version = null,
    UpdateErrorKind ErrorKind = UpdateErrorKind.None,
    string? Detail = null,
    string? ReleaseUrl = null,
    ReleaseInfo? Release = null);

public sealed record UpdateDownloadResult(string Directory, string ExePath, string? SetupPath);
