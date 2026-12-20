using Microsoft.Win32;
using MicBridge.Setup.Core.Native;

namespace MicBridge.Setup.Core;

public static class VirtualCameraLayout
{
    public static string GetCompanyDirectory(string? programFiles = null)
    {
        string pf = string.IsNullOrWhiteSpace(programFiles)
            ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            : programFiles!;
        return Path.Combine(pf, SetupConstants.VirtualCameraCompanyDirName);
    }

    public static string GetInstallDirectory(string? programFiles = null) =>
        Path.Combine(GetCompanyDirectory(programFiles), SetupConstants.VirtualCameraDirName);

    public static string GetDllPath(string? programFiles = null) =>
        Path.Combine(GetInstallDirectory(programFiles), SetupConstants.VirtualCameraDllFileName);

    public static string GetOldDllPath(string dllPath) => dllPath + ".old";

    public static string GetRegsvr32Path(string? systemDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(systemDirectory)
            ? Environment.SystemDirectory
            : systemDirectory!;
        return Path.Combine(dir, "regsvr32.exe");
    }

    public static IReadOnlyList<string> BuildRegisterArguments(string dllPath) => new[] { "/s", dllPath };

    public static IReadOnlyList<string> BuildUnregisterArguments(string dllPath) => new[] { "/s", "/u", dllPath };

    public static string GetInProcServer32RegistryPath() => SetupConstants.VirtualCameraRegInProcServer32Path;

    public static string GetClsidRegistryPath() => SetupConstants.VirtualCameraRegClsidPath;

    public static string NormalizePath(string path) =>
        path.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');

    public static bool PathsEqual(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            return false;
        return string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase);
    }

    public static string FormatCommand(string exe, IReadOnlyList<string> args)
    {
        IEnumerable<string> formatted = args.Select(a =>
            a.Contains(' ', StringComparison.Ordinal) ? $"\"{a}\"" : a);
        return exe + " " + string.Join(" ", formatted);
    }
}

public enum VirtualCameraState
{
    NotFound,
    Invalid,
    NotRegistered,
    Installed
}

public sealed record VirtualCameraProbe(
    bool DllPresent,
    bool? DllHashValid,
    string DllPath,
    bool InProcKeyPresent,
    string? RegisteredServerPath,
    string? ThreadingModel);

public sealed record VirtualCameraSnapshot(
    bool DllPresent,
    bool DllValid,
    string DllPath,
    bool ComRegistered,
    string Clsid,
    VirtualCameraState Status,
    string? RegisteredServerPath,
    string? ThreadingModel,
    string? Warning)
{
    public bool Installed => Status == VirtualCameraState.Installed;
    public string StatusKey => VirtualCameraClassifier.StatusKey(Status);
}

public static class VirtualCameraClassifier
{
    public static VirtualCameraSnapshot Evaluate(VirtualCameraProbe probe)
    {
        bool dllValid = probe.DllPresent && probe.DllHashValid == true;
        bool comRegistered =
            probe.InProcKeyPresent &&
            VirtualCameraLayout.PathsEqual(probe.RegisteredServerPath, probe.DllPath) &&
            string.Equals(
                probe.ThreadingModel,
                SetupConstants.VirtualCameraThreadingModel,
                StringComparison.OrdinalIgnoreCase);

        VirtualCameraState state;
        if (!probe.DllPresent)
            state = VirtualCameraState.NotFound;
        else if (!dllValid)
            state = VirtualCameraState.Invalid;
        else if (!comRegistered)
            state = VirtualCameraState.NotRegistered;
        else
            state = VirtualCameraState.Installed;

        string? warning = null;
        if (probe.DllPresent && !dllValid)
        {
            warning = "virtual camera DLL SHA-256 does not match the pinned hash";
        }
        else if (!probe.DllPresent && probe.InProcKeyPresent)
        {
            warning = "virtual camera COM registration exists, but the DLL is missing";
        }
        else if (probe.DllPresent && !comRegistered)
        {
            warning = probe.InProcKeyPresent
                ? "virtual camera COM registration points to another path or has unexpected ThreadingModel"
                : "virtual camera COM server is not registered";
        }

        return new VirtualCameraSnapshot(
            DllPresent: probe.DllPresent,
            DllValid: dllValid,
            DllPath: probe.DllPath,
            ComRegistered: comRegistered,
            Clsid: SetupConstants.VirtualCameraClsid,
            Status: state,
            RegisteredServerPath: probe.RegisteredServerPath,
            ThreadingModel: probe.ThreadingModel,
            Warning: warning);
    }

    public static VirtualCameraSnapshot NotFound(string? programFiles = null) =>
        Evaluate(new VirtualCameraProbe(
            DllPresent: false,
            DllHashValid: null,
            DllPath: VirtualCameraLayout.GetDllPath(programFiles),
            InProcKeyPresent: false,
            RegisteredServerPath: null,
            ThreadingModel: null));

    public static string StatusKey(VirtualCameraState state) => state switch
    {
        VirtualCameraState.Installed => "camera.status.installed",
        VirtualCameraState.NotRegistered => "camera.status.notRegistered",
        VirtualCameraState.Invalid => "camera.status.invalid",
        _ => "camera.status.notFound"
    };

    public static string StatusText(VirtualCameraSnapshot snapshot) => Loc.T(snapshot.StatusKey);
}

public static class VirtualCameraInventory
{
    public static VirtualCameraProbe Probe(string? programFiles = null)
    {
        string dllPath = VirtualCameraLayout.GetDllPath(programFiles);
        bool present = false;
        bool? hashValid = null;
        try
        {
            present = File.Exists(dllPath);
            if (present)
            {
                string hash = ResourceVerifier.ComputeFileSha256(dllPath);
                hashValid = string.Equals(
                    hash,
                    SetupConstants.VirtualCameraDllSha256,
                    StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Virtual camera DLL check failed: " + ex.Message);
        }

        bool keyPresent = false;
        string? serverPath = null;
        string? threadingModel = null;
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? key = baseKey.OpenSubKey(SetupConstants.VirtualCameraRegInProcServer32Path, writable: false);
            if (key is not null)
            {
                keyPresent = true;
                serverPath = key.GetValue(string.Empty) as string;
                threadingModel = key.GetValue("ThreadingModel") as string;
            }
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Reading virtual camera COM registration failed: " + ex.Message);
        }

        return new VirtualCameraProbe(present, hashValid, dllPath, keyPresent, serverPath, threadingModel);
    }

    public static VirtualCameraSnapshot Query(string? programFiles = null) =>
        VirtualCameraClassifier.Evaluate(Probe(programFiles));
}

public sealed record VirtualCameraOperationResult(
    bool Success,
    bool DllPresent,
    bool ComRegistered,
    string? WarningDetail)
{
    public string? WarningMessage =>
        WarningDetail is null ? null : Loc.Format("msg.camera.warning", WarningDetail);
}

public static class VirtualCameraManager
{
    public static VirtualCameraOperationResult EnsureInstalled(
        string sourceDllPath,
        IProgress<string>? progress = null)
    {
        try
        {
            string targetPath = VirtualCameraLayout.GetDllPath();
            string targetDir = VirtualCameraLayout.GetInstallDirectory();
            var warnings = new List<string>();
            SetupLog.Info($"Virtual camera install: source='{sourceDllPath}', target='{targetPath}'");
            progress?.Report(Loc.T("step.cameraCopy"));

            if (!EnsureDll(sourceDllPath, targetPath, targetDir, warnings, out bool copied))
            {
                string detail = warnings.Count > 0
                    ? string.Join("; ", warnings)
                    : "failed to copy virtual camera DLL";
                SetupLog.Warn("Virtual camera install failed: " + detail);
                progress?.Report(Loc.Format("step.cameraWarning", detail));
                VirtualCameraSnapshot failed = VirtualCameraInventory.Query();
                return new VirtualCameraOperationResult(false, failed.DllPresent, failed.ComRegistered, detail);
            }

            VirtualCameraSnapshot current = VirtualCameraInventory.Query();
            bool needRegister = copied || !current.ComRegistered;
            if (needRegister)
            {
                progress?.Report(Loc.T("step.cameraRegister"));
                RegisterCom(targetPath, warnings);
            }
            else
            {
                SetupLog.Info("Virtual camera COM server is already registered for the target DLL");
            }

            VirtualCameraSnapshot after = VirtualCameraInventory.Query();
            if (after.Status == VirtualCameraState.Installed)
            {
                SetupLog.Info(
                    $"Virtual camera installed: dll='{after.DllPath}', comRegistered={after.ComRegistered}, " +
                    $"hashValid={after.DllValid}, copied={copied}");
                progress?.Report(Loc.Format("step.cameraInstalled", after.DllPath));
                return new VirtualCameraOperationResult(true, true, true, null);
            }

            string warningDetail = warnings.Count > 0
                ? string.Join("; ", warnings)
                : DescribeState(after);
            SetupLog.Warn("Virtual camera install incomplete: " + warningDetail);
            progress?.Report(Loc.Format("step.cameraWarning", warningDetail));
            return new VirtualCameraOperationResult(false, after.DllPresent, after.ComRegistered, warningDetail);
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Virtual camera install failed with exception: " + ex.Message);
            progress?.Report(Loc.Format("step.cameraWarning", ex.Message));
            VirtualCameraSnapshot failed = VirtualCameraInventory.Query();
            return new VirtualCameraOperationResult(false, failed.DllPresent, failed.ComRegistered, ex.Message);
        }
    }

    public static VirtualCameraOperationResult Uninstall(IProgress<string>? progress = null)
    {
        try
        {
            string targetDir = VirtualCameraLayout.GetInstallDirectory();
            string companyDir = VirtualCameraLayout.GetCompanyDirectory();
            string dllPath = VirtualCameraLayout.GetDllPath();
            string oldPath = VirtualCameraLayout.GetOldDllPath(dllPath);
            var warnings = new List<string>();

            VirtualCameraProbe before = VirtualCameraInventory.Probe();
            bool dirExists = Directory.Exists(targetDir);
            if (!before.DllPresent && !before.InProcKeyPresent && !File.Exists(oldPath) && !dirExists)
            {
                SetupLog.Info("Virtual camera is not installed; nothing to remove");
                return new VirtualCameraOperationResult(true, false, false, null);
            }

            progress?.Report(Loc.T("step.cameraUnregister"));
            if (before.DllPresent)
            {
                string regsvr32 = VirtualCameraLayout.GetRegsvr32Path();
                IReadOnlyList<string> args = VirtualCameraLayout.BuildUnregisterArguments(dllPath);
                SetupLog.Info("Running: " + VirtualCameraLayout.FormatCommand(regsvr32, args));
                ProcessResult result = ProcessRunner.Run(regsvr32, args, 30000);
                SetupLog.Info(
                    $"regsvr32 unregister exit={result.ExitCode}{(result.TimedOut ? " (timeout)" : string.Empty)}: " +
                    result.Combined);
                if (result.ExitCode != 0)
                    warnings.Add($"regsvr32 /s /u exit {result.ExitCode}");
            }
            else if (before.InProcKeyPresent)
            {
                SetupLog.Info("Virtual camera DLL is missing; cleaning COM registration key directly");
            }

            VirtualCameraProbe afterUnregisterProbe = VirtualCameraInventory.Probe();
            VirtualCameraSnapshot afterUnregister = VirtualCameraClassifier.Evaluate(afterUnregisterProbe);
            if (afterUnregisterProbe.InProcKeyPresent || afterUnregister.ComRegistered)
            {
                bool pointsToOurs = VirtualCameraLayout.PathsEqual(before.RegisteredServerPath, dllPath) ||
                                    afterUnregister.RegisteredServerPath is null;
                if (!pointsToOurs)
                {
                    warnings.Add("virtual camera COM key points to another path; left untouched");
                    SetupLog.Warn("Virtual camera COM key points to another path; not deleting it");
                }
                else
                {
                    try
                    {
                        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                        using RegistryKey? clsidKey = baseKey.OpenSubKey(@"Software\Classes\CLSID", writable: true);
                        clsidKey?.DeleteSubKeyTree(SetupConstants.VirtualCameraClsid, throwOnMissingSubKey: false);
                        SetupLog.Info("Virtual camera CLSID key removed via registry fallback");
                    }
                    catch (Exception ex)
                    {
                        warnings.Add("failed to delete CLSID key: " + ex.Message);
                    }
                }
            }

            progress?.Report(Loc.T("step.cameraRemove"));
            if (File.Exists(dllPath))
            {
                try
                {
                    File.Delete(dllPath);
                    SetupLog.Info("Virtual camera DLL removed: " + dllPath);
                }
                catch (Exception ex)
                {
                    warnings.Add("virtual camera DLL is in use: " + ex.Message);
                    SetupLog.Warn("Virtual camera DLL delete failed: " + ex.Message);
                }
            }
            if (File.Exists(oldPath))
            {
                try
                {
                    File.Delete(oldPath);
                }
                catch (Exception ex)
                {
                    warnings.Add("old virtual camera DLL is still in use: " + ex.Message);
                    SetupLog.Warn("Old virtual camera DLL delete failed: " + ex.Message);
                }
            }

            try
            {
                if (Directory.Exists(targetDir) && Directory.GetFileSystemEntries(targetDir).Length == 0)
                {
                    Directory.Delete(targetDir, false);
                    SetupLog.Info("Virtual camera directory removed: " + targetDir);
                }
            }
            catch (Exception ex)
            {
                SetupLog.Warn("Virtual camera directory cleanup failed: " + ex.Message);
            }
            try
            {
                if (Directory.Exists(companyDir) && Directory.GetFileSystemEntries(companyDir).Length == 0)
                    Directory.Delete(companyDir, false);
            }
            catch
            {
                // Leave non-empty or locked parent directory.
            }

            VirtualCameraSnapshot after = VirtualCameraInventory.Query();
            bool oldLeft = File.Exists(oldPath);
            if (!after.DllPresent && !after.ComRegistered && after.Status == VirtualCameraState.NotFound &&
                !oldLeft && warnings.Count == 0)
            {
                SetupLog.Info($"Virtual camera uninstalled: dllPresent={after.DllPresent}, comRegistered={after.ComRegistered}");
                progress?.Report(Loc.T("step.cameraRemoved"));
                return new VirtualCameraOperationResult(true, false, false, null);
            }

            string detail = warnings.Count > 0
                ? string.Join("; ", warnings)
                : DescribeState(after) + (oldLeft ? "; old DLL file remains" : string.Empty);
            SetupLog.Warn("Virtual camera uninstall incomplete: " + detail);
            progress?.Report(Loc.Format("step.cameraWarning", detail));
            return new VirtualCameraOperationResult(false, after.DllPresent, after.ComRegistered, detail);
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Virtual camera uninstall failed with exception: " + ex.Message);
            progress?.Report(Loc.Format("step.cameraWarning", ex.Message));
            VirtualCameraSnapshot after = VirtualCameraInventory.Query();
            return new VirtualCameraOperationResult(false, after.DllPresent, after.ComRegistered, ex.Message);
        }
    }

    private static bool EnsureDll(
        string sourcePath,
        string targetPath,
        string targetDir,
        List<string> warnings,
        out bool copied)
    {
        copied = false;
        try
        {
            if (!File.Exists(sourcePath))
            {
                warnings.Add("staged virtual camera DLL not found");
                return false;
            }

            string sourceHash = ResourceVerifier.ComputeFileSha256(sourcePath);
            if (!string.Equals(sourceHash, SetupConstants.VirtualCameraDllSha256, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("staged virtual camera DLL SHA-256 mismatch");
                return false;
            }

            Directory.CreateDirectory(targetDir);
            if (File.Exists(targetPath))
            {
                string existingHash = ResourceVerifier.ComputeFileSha256(targetPath);
                if (string.Equals(existingHash, sourceHash, StringComparison.OrdinalIgnoreCase))
                {
                    SetupLog.Info("Virtual camera DLL is already up to date: " + targetPath);
                    return true;
                }
            }

            string tempPath = targetPath + ".new";
            try
            {
                File.Copy(sourcePath, tempPath, overwrite: true);
            }
            catch (Exception ex)
            {
                warnings.Add("copy to target folder failed: " + ex.Message);
                TryDeleteFile(tempPath);
                return false;
            }

            try
            {
                File.Move(tempPath, targetPath, overwrite: true);
                copied = true;
            }
            catch (IOException ex)
            {
                SetupLog.Warn($"Virtual camera DLL is in use ({ex.Message}); trying rename of old file");
                string oldPath = VirtualCameraLayout.GetOldDllPath(targetPath);
                try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }
                try
                {
                    if (File.Exists(targetPath))
                        File.Move(targetPath, oldPath);
                    File.Move(tempPath, targetPath);
                    copied = true;
                    try
                    {
                        if (File.Exists(oldPath))
                            File.Delete(oldPath);
                    }
                    catch
                    {
                        SetupLog.Warn("Old virtual camera DLL is still locked; left as " + oldPath);
                    }
                }
                catch (Exception ex2)
                {
                    warnings.Add("virtual camera DLL is in use and could not be replaced: " + ex2.Message);
                    TryDeleteFile(tempPath);
                    return false;
                }
            }
            catch (Exception ex)
            {
                warnings.Add("copy failed: " + ex.Message);
                TryDeleteFile(tempPath);
                return false;
            }

            string installedHash = ResourceVerifier.ComputeFileSha256(targetPath);
            if (!string.Equals(installedHash, SetupConstants.VirtualCameraDllSha256, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add("installed virtual camera DLL SHA-256 mismatch");
                return false;
            }

            SetupLog.Info("Virtual camera DLL copied: " + targetPath);
            return true;
        }
        catch (Exception ex)
        {
            warnings.Add("copy failed: " + ex.Message);
            return false;
        }
    }

    private static bool RegisterCom(string dllPath, List<string> warnings)
    {
        string regsvr32 = VirtualCameraLayout.GetRegsvr32Path();
        IReadOnlyList<string> args = VirtualCameraLayout.BuildRegisterArguments(dllPath);
        SetupLog.Info("Running: " + VirtualCameraLayout.FormatCommand(regsvr32, args));
        ProcessResult result = ProcessRunner.Run(regsvr32, args, 30000);
        SetupLog.Info(
            $"regsvr32 register exit={result.ExitCode}{(result.TimedOut ? " (timeout)" : string.Empty)}: " +
            result.Combined);
        if (result.ExitCode == 0 && VirtualCameraInventory.Query().ComRegistered)
            return true;

        if (result.ExitCode != 0)
            warnings.Add($"regsvr32 /s exit {result.ExitCode}{(result.TimedOut ? " (timeout)" : string.Empty)}");

        SetupLog.Warn("regsvr32 did not confirm virtual camera COM registration; writing HKLM registry keys directly");
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? inproc = baseKey.CreateSubKey(SetupConstants.VirtualCameraRegInProcServer32Path);
            if (inproc is null)
            {
                warnings.Add("failed to create InprocServer32 key");
                return false;
            }
            inproc.SetValue(string.Empty, dllPath, RegistryValueKind.String);
            inproc.SetValue("ThreadingModel", SetupConstants.VirtualCameraThreadingModel, RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            warnings.Add("registry fallback failed: " + ex.Message);
            return false;
        }

        if (VirtualCameraInventory.Query().ComRegistered)
        {
            SetupLog.Info("Virtual camera COM server registered via registry fallback");
            return true;
        }

        warnings.Add("COM registration verification failed after registry fallback");
        return false;
    }

    private static string DescribeState(VirtualCameraSnapshot snapshot)
    {
        var parts = new List<string> { $"status={snapshot.Status}" };
        if (!snapshot.DllPresent)
            parts.Add("DLL missing");
        else if (!snapshot.DllValid)
            parts.Add("DLL hash mismatch");
        if (!snapshot.ComRegistered)
            parts.Add("COM registration missing or mismatched");
        return string.Join("; ", parts);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
