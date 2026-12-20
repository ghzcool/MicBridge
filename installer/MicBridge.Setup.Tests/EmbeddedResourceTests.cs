using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class EmbeddedResourceTests
{
    [Fact]
    public void EmbeddedResources_Verify_AllValid()
    {
        ResourceReport report = EmbeddedResources.Verify();

        Assert.True(report.IsValid, report.FirstError);
        Assert.True(report.DriverFilesValid);
        Assert.True(report.PinnedFilesValid);
        Assert.Equal(6, report.Checks.Count);

        ResourceCheck sys = report.Checks.Single(c => c.FileName == SetupConstants.SysFileName);
        ResourceCheck inf = report.Checks.Single(c => c.FileName == SetupConstants.InfFileName);
        ResourceCheck cat = report.Checks.Single(c => c.FileName == SetupConstants.CatFileName);
        ResourceCheck camera = report.Checks.Single(c => c.FileName == SetupConstants.VirtualCameraDllFileName);

        Assert.Equal(SetupConstants.SysSha256, sys.ActualSha256);
        Assert.Equal(SetupConstants.InfSha256, inf.ActualSha256);
        Assert.Equal(SetupConstants.CatSha256, cat.ActualSha256);
        Assert.Equal(SetupConstants.VirtualCameraDllSha256, camera.ActualSha256);
        Assert.Equal(70336, sys.Length);
        Assert.Equal(4344832, camera.Length);
    }

    [Fact]
    public void EmbeddedResources_MatchThirdPartyFiles()
    {
        Assert.True(Directory.Exists(TestPaths.DriverDir), "third_party driver directory not found: " + TestPaths.DriverDir);
        Assert.True(File.Exists(TestPaths.VcamDll), "virtual camera DLL not found: " + TestPaths.VcamDll);

        foreach (ResourceSpec spec in ResourceCatalog.All)
        {
            byte[]? embedded = EmbeddedResources.TryLoad(spec.ResourceName);
            Assert.NotNull(embedded);
            string sourcePath = spec == ResourceCatalog.CameraDll
                ? TestPaths.VcamDll
                : Path.Combine(TestPaths.DriverDir, spec.FileName);
            Assert.True(File.Exists(sourcePath), "missing source file: " + sourcePath);
            byte[] source = File.ReadAllBytes(sourcePath);
            Assert.Equal(source, embedded);
        }

        foreach (ResourceSpec spec in ResourceCatalog.PinnedFiles)
        {
            string sourcePath = spec == ResourceCatalog.CameraDll
                ? TestPaths.VcamDll
                : Path.Combine(TestPaths.DriverDir, spec.FileName);
            string hash = ResourceVerifier.ComputeFileSha256(sourcePath);
            Assert.Equal(spec.ExpectedSha256, hash);
        }

        Assert.Equal(SetupConstants.VirtualCameraDllSha256, ResourceVerifier.ComputeFileSha256(TestPaths.VcamDll));
        Assert.Equal(4344832L, new FileInfo(TestPaths.VcamDll).Length);
    }

    [Fact]
    public void ResourceVerifier_DetectsCorruptedAndMissingResources()
    {
        byte[] sys = EmbeddedResources.Load(SetupConstants.SysResource);
        byte[] corrupted = (byte[])sys.Clone();
        corrupted[corrupted.Length / 2] ^= 0xFF;

        ResourceReport report = ResourceVerifier.Verify(name =>
        {
            if (name == SetupConstants.SysResource)
                return corrupted;
            if (name == SetupConstants.InfResource)
                return null;
            return EmbeddedResources.TryLoad(name);
        });

        Assert.False(report.IsValid);
        Assert.False(report.DriverFilesValid);
        Assert.NotNull(report.FirstError);

        ResourceCheck sysCheck = report.Checks.Single(c => c.ResourceName == SetupConstants.SysResource);
        Assert.False(sysCheck.Valid);
        Assert.NotEqual(sysCheck.ExpectedSha256, sysCheck.ActualSha256);

        ResourceCheck infCheck = report.Checks.Single(c => c.ResourceName == SetupConstants.InfResource);
        Assert.False(infCheck.Present);
        Assert.False(infCheck.Valid);
        Assert.Contains("embedded resource missing", report.FirstError);
    }

    [Fact]
    public void ResourceVerifier_DetectsEmptyNonDriverResource()
    {
        ResourceReport report = ResourceVerifier.Verify(name =>
        {
            if (name == SetupConstants.LicenseResource)
                return Array.Empty<byte>();
            return EmbeddedResources.TryLoad(name);
        });

        Assert.False(report.IsValid);
        Assert.False(report.Checks.Single(c => c.ResourceName == SetupConstants.LicenseResource).Valid);
    }

    [Fact]
    public void ResourceCatalog_DriverHashesMatchConstants()
    {
        Assert.Equal(3, ResourceCatalog.DriverFiles.Count);
        Assert.All(ResourceCatalog.DriverFiles, spec => Assert.NotNull(spec.ExpectedSha256));
        Assert.Equal(SetupConstants.SysSha256, ResourceCatalog.Sys.ExpectedSha256);
        Assert.Equal(SetupConstants.InfSha256, ResourceCatalog.Inf.ExpectedSha256);
        Assert.Equal(SetupConstants.CatSha256, ResourceCatalog.Cat.ExpectedSha256);
        Assert.Equal(SetupConstants.VirtualCameraDllSha256, ResourceCatalog.CameraDll.ExpectedSha256);
        Assert.Equal(4, ResourceCatalog.PinnedFiles.Count);
        Assert.Equal(6, ResourceCatalog.All.Count);
    }

    [Fact]
    public void PackageStager_ExtractsVerifiedFilesAndCleansUp()
    {
        StagingResult result = PackageStager.Stage();

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Package);
        using StagedPackage package = result.Package!;

        string directory = package.DirectoryPath;
        Assert.True(Directory.Exists(directory));
        foreach (ResourceSpec spec in ResourceCatalog.All)
            Assert.True(File.Exists(Path.Combine(directory, spec.FileName)), "missing staged file: " + spec.FileName);

        Assert.Equal(SetupConstants.InfSha256, package.ActualHashes[SetupConstants.InfFileName]);
        Assert.Equal(SetupConstants.SysSha256, package.ActualHashes[SetupConstants.SysFileName]);
        Assert.Equal(SetupConstants.CatSha256, package.ActualHashes[SetupConstants.CatFileName]);
        Assert.Equal(SetupConstants.VirtualCameraDllSha256, package.ActualHashes[SetupConstants.VirtualCameraDllFileName]);
        Assert.Equal(SetupConstants.InfSha256, ResourceVerifier.ComputeFileSha256(package.InfPath));
        Assert.Equal(SetupConstants.SysSha256, ResourceVerifier.ComputeFileSha256(package.SysPath));
        Assert.Equal(SetupConstants.CatSha256, ResourceVerifier.ComputeFileSha256(package.CatPath));
        Assert.Equal(SetupConstants.VirtualCameraDllSha256, ResourceVerifier.ComputeFileSha256(package.CameraDllPath));
        Assert.False(string.IsNullOrWhiteSpace(package.SignatureDetail));

        package.Dispose();
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public void SignatureVerifier_VerifiesSignedDriverFiles()
    {
        string catPath = Path.Combine(TestPaths.DriverDir, SetupConstants.CatFileName);
        string sysPath = Path.Combine(TestPaths.DriverDir, SetupConstants.SysFileName);

        var cat = SignatureVerifier.VerifyFile(catPath);
        var sys = SignatureVerifier.VerifyFile(sysPath);

        Assert.True(cat.Valid, cat.Detail);
        Assert.True(sys.Valid, sys.Detail);

        var embedded = SignatureVerifier.VerifyEmbeddedCatalog();
        Assert.True(embedded.Valid, embedded.Detail);
    }
}
