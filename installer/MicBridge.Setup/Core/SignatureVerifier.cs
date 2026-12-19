using MicBridge.Setup.Core.Native;

namespace MicBridge.Setup.Core;

public static class SignatureVerifier
{
    public static (bool Valid, string Detail) VerifyFile(string path) =>
        WinTrustNative.VerifyFile(path);

    public static (bool Valid, string Detail) VerifyEmbeddedCatalog()
    {
        byte[]? bytes = EmbeddedResources.TryLoad(SetupConstants.CatResource);
        if (bytes is null)
            return (false, "embedded catalog resource is missing");

        string dir = Path.Combine(Path.GetTempPath(), "MicBridge.Setup", "sig-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, SetupConstants.ExpectedCatalogName);
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, bytes);
            return WinTrustNative.VerifyFile(path);
        }
        catch (Exception ex)
        {
            return (false, "signature check failed: " + ex.Message);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }
}
