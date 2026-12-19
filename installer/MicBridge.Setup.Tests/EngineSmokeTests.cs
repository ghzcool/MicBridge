using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class EngineSmokeTests
{
    [Fact]
    public void SetupEngine_GetStatus_ReadOnlySmokeTest()
    {
        var engine = new SetupEngine();

        DriverStatusSnapshot status = engine.GetStatus(verifySignature: true);

        Assert.NotNull(status);
        Assert.True(status.ResourcesValid, status.Resources.FirstError);
        Assert.Equal("Unitra.Mic.Driver", status.PackageName);
        Assert.Equal("0.1.0", status.PackageVersion);
        Assert.Equal(SetupConstants.SignerDisplayName, status.Signer);
        Assert.True(status.SignatureValid == true, status.SignatureDetail);
        Assert.Equal(SetupConstants.PackageVersion, status.PackageVersion);
    }

    [Fact]
    public void SetupEngine_IsAdministrator_DoesNotThrow()
    {
        bool isAdmin = SetupEngine.IsAdministrator();
        Assert.True(isAdmin || !isAdmin);
    }
}
