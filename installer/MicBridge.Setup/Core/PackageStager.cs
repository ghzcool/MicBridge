namespace MicBridge.Setup.Core;

public sealed class StagedPackage : IDisposable
{
    private bool _disposed;

    internal StagedPackage(
        string directoryPath,
        IReadOnlyDictionary<string, string> actualHashes,
        bool signatureValid,
        string signatureDetail)
    {
        DirectoryPath = directoryPath;
        ActualHashes = actualHashes;
        SignatureValid = signatureValid;
        SignatureDetail = signatureDetail;
    }

    public string DirectoryPath { get; }
    public string InfPath => Path.Combine(DirectoryPath, SetupConstants.InfFileName);
    public string SysPath => Path.Combine(DirectoryPath, SetupConstants.SysFileName);
    public string CatPath => Path.Combine(DirectoryPath, SetupConstants.CatFileName);
    public string LicensePath => Path.Combine(DirectoryPath, SetupConstants.LicenseFileName);
    public string NoticesPath => Path.Combine(DirectoryPath, SetupConstants.NoticesFileName);
    public string CameraDllPath => Path.Combine(DirectoryPath, SetupConstants.VirtualCameraDllFileName);
    public IReadOnlyDictionary<string, string> ActualHashes { get; }
    public bool SignatureValid { get; }
    public string SignatureDetail { get; }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (Directory.Exists(DirectoryPath))
                    Directory.Delete(DirectoryPath, recursive: true);
                return;
            }
            catch
            {
                Thread.Sleep(120);
            }
        }
    }
}

public sealed record StagingResult(bool Success, StagedPackage? Package, string? Error);

public static class PackageStager
{
    public static StagingResult Stage()
    {
        ResourceReport report = EmbeddedResources.Verify();
        if (!report.IsValid)
            return new StagingResult(false, null, report.FirstError ?? "embedded resources are invalid");

        string directory = Path.Combine(Path.GetTempPath(), "MicBridge.Setup", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            foreach (ResourceSpec spec in ResourceCatalog.All)
            {
                byte[] bytes = EmbeddedResources.Load(spec.ResourceName);
                File.WriteAllBytes(Path.Combine(directory, spec.FileName), bytes);
            }

            var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ResourceSpec spec in ResourceCatalog.PinnedFiles)
            {
                string path = Path.Combine(directory, spec.FileName);
                string actual = ResourceVerifier.ComputeFileSha256(path);
                hashes[spec.FileName] = actual;
                string expected = ResourceCatalog.NormalizeSha256(spec.ExpectedSha256!);
                if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteDirectory(directory);
                    return new StagingResult(
                        false,
                        null,
                        $"SHA-256 mismatch for staged {spec.FileName}: expected {expected}, got {actual}");
                }
            }

            string catPath = Path.Combine(directory, SetupConstants.CatFileName);
            string sysPath = Path.Combine(directory, SetupConstants.SysFileName);
            var catSignature = SignatureVerifier.VerifyFile(catPath);
            var sysSignature = SignatureVerifier.VerifyFile(sysPath);
            SetupLog.Info($"WinVerifyTrust {SetupConstants.CatFileName}: {(catSignature.Valid ? "valid" : catSignature.Detail)}");
            SetupLog.Info($"WinVerifyTrust {SetupConstants.SysFileName}: {(sysSignature.Valid ? "valid" : sysSignature.Detail)}");

            bool signatureValid = catSignature.Valid && sysSignature.Valid;
            string signatureDetail = signatureValid
                ? "valid"
                : $"{SetupConstants.CatFileName}: {catSignature.Detail}; {SetupConstants.SysFileName}: {sysSignature.Detail}";

            var package = new StagedPackage(directory, hashes, signatureValid, signatureDetail);
            return new StagingResult(true, package, null);
        }
        catch (Exception ex)
        {
            TryDeleteDirectory(directory);
            return new StagingResult(false, null, ex.Message);
        }
    }

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
