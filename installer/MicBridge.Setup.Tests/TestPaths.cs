using System.Runtime.CompilerServices;
using MicBridge.Setup.Core;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MicBridge.Setup.Tests;

internal static class TestPaths
{
    public static string RepoRoot => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));

    public static string DriverDir => Path.Combine(RepoRoot, "third_party", "unitra-mic-driver", "v0.1.0");

    public static string VcamDll => Path.Combine(RepoRoot, "dist", "vcam", "MicBridge.VCam.Source.dll");

    private static string ThisFile([CallerFilePath] string path = "") => path;

    public static void WithLanguage(string language, Action action)
    {
        string? previous = Environment.GetEnvironmentVariable("MICBRIDGE_LANG");
        try
        {
            Environment.SetEnvironmentVariable("MICBRIDGE_LANG", language);
            Loc.Initialize();
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable("MICBRIDGE_LANG", previous);
            Loc.Initialize();
        }
    }
}
