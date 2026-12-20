using System.Reflection;
using System.Security.Cryptography;

namespace MicBridge.Setup.Core;

public sealed record ResourceSpec(string ResourceName, string FileName, string? ExpectedSha256, bool RequiredForDriver);

public sealed record ResourceCheck(
    string ResourceName,
    string FileName,
    bool Present,
    long Length,
    string? ActualSha256,
    string? ExpectedSha256,
    bool Valid);

public sealed record ResourceReport(IReadOnlyList<ResourceCheck> Checks)
{
    public bool IsValid => Checks.Count > 0 && Checks.All(c => c.Valid);

    public bool DriverFilesValid =>
        Checks.Count > 0 &&
        ResourceCatalog.DriverFiles.All(spec =>
            Checks.Any(c => c.ResourceName == spec.ResourceName && c.Valid));

    public bool PinnedFilesValid =>
        Checks.Count > 0 && Checks.Where(c => c.ExpectedSha256 is not null).All(c => c.Valid);

    public string? FirstError
    {
        get
        {
            var bad = Checks.FirstOrDefault(c => !c.Valid);
            if (bad is null)
                return null;
            if (!bad.Present)
                return $"embedded resource missing: {bad.ResourceName}";
            if (bad.ExpectedSha256 is not null)
                return $"SHA-256 mismatch for {bad.FileName}: expected {bad.ExpectedSha256}, got {bad.ActualSha256 ?? "<none>"}";
            return $"embedded resource is empty: {bad.ResourceName}";
        }
    }
}

public static class ResourceCatalog
{
    public static readonly ResourceSpec Inf = new(
        SetupConstants.InfResource,
        SetupConstants.InfFileName,
        SetupConstants.InfSha256,
        RequiredForDriver: true);

    public static readonly ResourceSpec Sys = new(
        SetupConstants.SysResource,
        SetupConstants.SysFileName,
        SetupConstants.SysSha256,
        RequiredForDriver: true);

    public static readonly ResourceSpec Cat = new(
        SetupConstants.CatResource,
        SetupConstants.CatFileName,
        SetupConstants.CatSha256,
        RequiredForDriver: true);

    public static readonly ResourceSpec License = new(
        SetupConstants.LicenseResource,
        SetupConstants.LicenseFileName,
        null,
        RequiredForDriver: false);

    public static readonly ResourceSpec Notices = new(
        SetupConstants.NoticesResource,
        SetupConstants.NoticesFileName,
        null,
        RequiredForDriver: false);

    public static readonly ResourceSpec CameraDll = new(
        SetupConstants.VirtualCameraDllResource,
        SetupConstants.VirtualCameraDllFileName,
        SetupConstants.VirtualCameraDllSha256,
        RequiredForDriver: false);

    public static readonly IReadOnlyList<ResourceSpec> DriverFiles = new[] { Inf, Sys, Cat };

    public static readonly IReadOnlyList<ResourceSpec> PinnedFiles = new[] { Inf, Sys, Cat, CameraDll };

    public static readonly IReadOnlyList<ResourceSpec> All = new[] { Inf, Sys, Cat, License, Notices, CameraDll };

    public static string NormalizeSha256(string hash) => hash.Trim().ToUpperInvariant();
}

public static class ResourceVerifier
{
    public static string ComputeSha256Hex(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data));

    public static string ComputeFileSha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    public static bool HashMatches(byte[]? data, string expectedSha256) =>
        data is not null &&
        string.Equals(ComputeSha256Hex(data), ResourceCatalog.NormalizeSha256(expectedSha256), StringComparison.OrdinalIgnoreCase);

    public static ResourceReport Verify(Func<string, byte[]?> loader)
    {
        ArgumentNullException.ThrowIfNull(loader);

        var checks = new List<ResourceCheck>(ResourceCatalog.All.Count);
        foreach (var spec in ResourceCatalog.All)
        {
            byte[]? data;
            try
            {
                data = loader(spec.ResourceName);
            }
            catch
            {
                data = null;
            }

            if (data is null)
            {
                checks.Add(new ResourceCheck(spec.ResourceName, spec.FileName, false, 0, null, spec.ExpectedSha256, false));
                continue;
            }

            string? actualHash = spec.ExpectedSha256 is not null ? ComputeSha256Hex(data) : null;
            bool valid;
            if (spec.ExpectedSha256 is not null)
            {
                valid = string.Equals(actualHash, ResourceCatalog.NormalizeSha256(spec.ExpectedSha256), StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                valid = data.Length > 0;
            }

            checks.Add(new ResourceCheck(
                spec.ResourceName,
                spec.FileName,
                true,
                data.LongLength,
                actualHash,
                spec.ExpectedSha256,
                valid));
        }

        return new ResourceReport(checks);
    }
}

public static class EmbeddedResources
{
    private static readonly Assembly Assembly = typeof(EmbeddedResources).Assembly;

    public static byte[]? TryLoad(string resourceName)
    {
        using var stream = Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
            return null;

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    public static byte[] Load(string resourceName) =>
        TryLoad(resourceName) ?? throw new InvalidOperationException($"Embedded resource not found: {resourceName}");

    public static ResourceReport Verify() => ResourceVerifier.Verify(TryLoad);

    public static IReadOnlyList<string> ListResourceNames() => Assembly.GetManifestResourceNames();
}
