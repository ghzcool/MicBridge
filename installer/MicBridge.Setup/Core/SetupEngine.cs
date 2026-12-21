using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using MicBridge.Setup.Core.Native;

namespace MicBridge.Setup.Core;

public sealed class SetupEngine
{
    private const int EndpointsWaitSeconds = 20;
    private const int EndpointPollMilliseconds = 500;

    public DriverStatusSnapshot GetStatus(bool verifySignature = true)
    {
        ResourceReport resources = EmbeddedResources.Verify();
        return EvaluateCurrentStatus(verifySignature, resources);
    }

    public SetupOutcome Install(bool forceReinstall, IProgress<string>? progress = null)
    {
        try
        {
            SetupLog.Info($"Install requested (forceReinstall={forceReinstall})");
            if (!IsAdministrator())
                return Finish(SetupOutcome.Create(OutcomeKind.NotAdministrator), progress);

            Report(progress, Loc.T("step.verifyResources"));
            ResourceReport resources = EmbeddedResources.Verify();
            if (!resources.IsValid)
            {
                string error = resources.FirstError ?? "embedded resources are invalid";
                SetupLog.Error("Embedded resource verification failed: " + error);
                return Finish(SetupOutcome.Create(OutcomeKind.ResourceError, error), progress);
            }

            AudioDeviceInfo? previousDefault = DefaultAudioDevices.CapturePreviousDefault();

            Report(progress, Loc.T("step.status"));
            DriverStatusSnapshot status = EvaluateCurrentStatus(verifySignature: true, resources);
            SetupLog.Info(
                $"Status before install: installed={status.Installed}, conflict={status.Conflict}, " +
                $"devicePresent={status.DevicePresent}, deviceIsUnitra={status.DeviceIsUnitra}, " +
                $"endpoints={status.Endpoints.Pair}, resourcesValid={status.ResourcesValid}, " +
                $"signatureValid={status.SignatureValid}");

            InstallDecision decision = StatusClassifier.DecideInstall(status, forceReinstall);
            if (decision == InstallDecision.ResourceError)
                return Finish(SetupOutcome.Create(OutcomeKind.ResourceError, resources.FirstError), progress);
            if (decision == InstallDecision.Conflict)
            {
                Report(progress, Loc.T("step.conflict"));
                return Finish(SetupOutcome.Create(OutcomeKind.Conflict), progress);
            }

            Report(progress, Loc.T("step.extract"));
            StagingResult staging = PackageStager.Stage();
            if (!staging.Success || staging.Package is null)
            {
                string error = staging.Error ?? "staging embedded resources failed";
                SetupLog.Error("Staging embedded resources failed: " + error);
                return Finish(SetupOutcome.Create(OutcomeKind.ResourceError, error), progress);
            }

            using (StagedPackage package = staging.Package)
            {
                SetupLog.Info(
                    $"Staged package at {package.DirectoryPath}; " +
                    $"inf={package.ActualHashes[SetupConstants.InfFileName]}, " +
                    $"sys={package.ActualHashes[SetupConstants.SysFileName]}, " +
                    $"cat={package.ActualHashes[SetupConstants.CatFileName]}, " +
                    $"camera={package.ActualHashes[SetupConstants.VirtualCameraDllFileName]}");

                if (decision == InstallDecision.AlreadyInstalled)
                {
                    Report(progress, Loc.T("step.alreadyInstalled"));
                    string? cameraWarning = InstallCamera(package, progress);
                    ApplyDefaultPlaybackGuard(previousDefault, progress);
                    SetupOutcome already = SetupOutcome.Create(OutcomeKind.AlreadyInstalled) with { Warning = cameraWarning };
                    return Finish(already, progress);
                }

                Report(progress, Loc.T("step.signature"));
                if (package.SignatureValid)
                {
                    SetupLog.Info("WinVerifyTrust confirmed catalog and driver signatures");
                }
                else
                {
                    SetupLog.Warn(
                        "WinVerifyTrust did not confirm the package signature; continuing with pinned SHA-256: " +
                        package.SignatureDetail);
                }

                SetupOutcome outcome = InstallStaged(package, status, forceReinstall, previousDefault, progress);
                return Finish(outcome, progress);
            }
        }
        catch (Exception ex)
        {
            SetupLog.Error("Install failed with exception", ex);
            return Finish(SetupOutcome.Create(OutcomeKind.InstallError, ex.Message), progress);
        }
    }

    public SetupOutcome Uninstall(IProgress<string>? progress = null)
    {
        try
        {
            SetupLog.Info("Uninstall requested");
            if (!IsAdministrator())
                return Finish(SetupOutcome.Create(OutcomeKind.NotAdministrator), progress);

            Report(progress, Loc.T("step.status"));
            DriverStatusSnapshot status = EvaluateCurrentStatus(verifySignature: false, resources: null);
            SetupLog.Info(
                $"Status before uninstall: installed={status.Installed}, conflict={status.Conflict}, " +
                $"devicePresent={status.DevicePresent}, deviceIsUnitra={status.DeviceIsUnitra}, " +
                $"unitraPackagePresent={status.UnitraPackagePresent}, oemInfs={status.UnitraOemInfs.Count}, " +
                $"cameraStatus={status.VirtualCamera.Status}, cameraDll={status.VirtualCamera.DllPresent}, " +
                $"cameraCom={status.VirtualCamera.ComRegistered}");

            UninstallDecision decision = StatusClassifier.DecideUninstall(status);
            if (decision == UninstallDecision.Conflict)
            {
                Report(progress, Loc.T("step.conflict"));
                return Finish(SetupOutcome.Create(OutcomeKind.Conflict), progress);
            }

            // Best-effort cleanup of the HKCU Run value created by the Windows application.
            // Missing value or access errors are logged and never change the uninstall result.
            AutoStartCleanup.Remove();

            bool cameraPresent = status.VirtualCamera.DllPresent ||
                                 status.VirtualCamera.ComRegistered ||
                                 Directory.Exists(VirtualCameraLayout.GetInstallDirectory());
            if (decision == UninstallDecision.NothingInstalled && !cameraPresent)
                return Finish(SetupOutcome.Create(OutcomeKind.UninstallNotInstalled), progress);

            SetupOutcome? audioOutcome = decision == UninstallDecision.Proceed
                ? UninstallAudio(status, progress)
                : null;

            VirtualCameraOperationResult cameraResult = VirtualCameraManager.Uninstall(progress);
            string? cameraWarning = null;
            if (!cameraResult.Success)
            {
                string detail = cameraResult.WarningDetail ?? "virtual camera removal failed";
                SetupLog.Warn("Virtual camera warning: " + detail);
                cameraWarning = Loc.Format("msg.camera.warning", detail);
            }

            SetupOutcome outcome = audioOutcome ?? SetupOutcome.Create(OutcomeKind.UninstallSuccess);
            if (cameraWarning is not null)
                outcome = outcome with { Warning = cameraWarning };
            return Finish(outcome, progress);
        }
        catch (Exception ex)
        {
            SetupLog.Error("Uninstall failed with exception", ex);
            return Finish(SetupOutcome.Create(OutcomeKind.UninstallError, ex.Message), progress);
        }
    }

    private SetupOutcome UninstallAudio(DriverStatusSnapshot status, IProgress<string>? progress)
    {
        InventoryProbe inventory = DeviceInventory.Query();
        List<DeviceRecord> targets = inventory.Devices.Where(d => d.IsUnitra).ToList();
        if (targets.Count == 0 && (status.Installed || status.DeviceIsUnitra))
            targets = inventory.Devices.ToList();

        bool anyAccepted = false;
        bool reboot = false;
        var errors = new List<string>();

        foreach (DeviceRecord device in targets)
        {
            if (string.IsNullOrWhiteSpace(device.InstanceId))
                continue;

            Report(progress, Loc.Format("step.removeDevice", device.InstanceId));
            bool removed = RemoveDevice(device.InstanceId, out bool deviceReboot, out string removeError);
            if (removed)
            {
                reboot |= deviceReboot;
            }
            else
            {
                errors.Add(removeError);
            }
            anyAccepted |= removed;
        }

        IReadOnlyList<string> oemInfs = inventory.UnitraOemInfs.Count > 0
            ? inventory.UnitraOemInfs
            : DeviceInventory.FindUnitraOemInfs();

        foreach (string infPath in oemInfs)
        {
            string fileName = Path.GetFileName(infPath);
            Report(progress, Loc.Format("step.deletePackage", fileName));

            bool deleted = SetupApiNative.SetupUninstallOEMInfW(fileName, SetupApiNative.SUOI_FORCEDELETE, IntPtr.Zero);
            int infError = deleted ? 0 : Marshal.GetLastWin32Error();
            string infErrorText = infError == 0 ? string.Empty : ErrorText(infError);
            SetupLog.Info($"SetupUninstallOEMInf {fileName}: ok={deleted}, win32={infError} ({infErrorText})");

            if (!deleted &&
                (infError == SetupApiNative.ERROR_FILE_NOT_FOUND ||
                 infError == 0 ||
                 !File.Exists(infPath)))
            {
                deleted = true;
            }

            if (!deleted)
            {
                ProcessResult result = RunPnputil("/delete-driver", fileName, "/uninstall", "/force");
                if (result.ExitCode == 0)
                {
                    deleted = true;
                    reboot |= result.MentionsReboot;
                }
                else
                {
                    errors.Add(
                        $"delete driver {fileName}: Win32 {infError} ({infErrorText}); " +
                        $"pnputil exit {result.ExitCode}: {FirstLine(result.Combined)}");
                }
            }
            anyAccepted |= deleted;
        }

        DriverStatusSnapshot after = EvaluateCurrentStatus(verifySignature: false, resources: null);
        IReadOnlyList<string> leftoverInfs = DeviceInventory.FindUnitraOemInfs();
        bool settled = true;
        int settleAttempts = 1;
        if (UninstallAudioResiduals.From(after, leftoverInfs.Count).AudioLeftovers)
        {
            int timeoutSeconds = UninstallAudioSettle.DefaultTimeoutMs / 1000;
            Report(progress, Loc.Format("step.waitRemoval", timeoutSeconds));
            SetupLog.Info(
                $"Audio leftovers are still visible immediately after removal; waiting up to {timeoutSeconds} s " +
                $"for endpoints/device to disappear (poll {UninstallAudioSettle.DefaultPollIntervalMs} ms)");
            SettleWaitResult<UninstallProbe> wait = UninstallAudioSettle.WaitUntilSettled(
                probe: () => new UninstallProbe(
                    EvaluateCurrentStatus(verifySignature: false, resources: null),
                    DeviceInventory.FindUnitraOemInfs()),
                hasLeftovers: p => UninstallAudioResiduals.From(p.Status, p.Infs.Count).AudioLeftovers);
            after = wait.Last.Status;
            leftoverInfs = wait.Last.Infs;
            settled = wait.Settled;
            settleAttempts = wait.Attempts;
        }

        UninstallAudioResiduals residuals = UninstallAudioResiduals.From(after, leftoverInfs.Count);
        bool serviceLeft = residuals.ServiceLeft;
        // A PnP kernel service entry can remain registered (and running) until reboot after the
        // device and its OEM package are removed. It is harmless and does not block reinstall,
        // so uninstall success is judged by endpoints, device and driver package removal.
        bool leftovers = residuals.AudioLeftovers;

        SetupLog.Info(
            $"Status after uninstall: installed={after.Installed}, conflict={after.Conflict}, " +
            $"devicePresent={after.DevicePresent}, deviceIsUnitra={after.DeviceIsUnitra}, " +
            $"oemInfs={leftoverInfs.Count}, serviceLeft={serviceLeft}, reboot={reboot}, " +
            $"anyAccepted={anyAccepted}, errors={errors.Count}, settled={settled}, settleAttempts={settleAttempts}");
        if (serviceLeft)
            SetupLog.Info($"Service entry {SetupConstants.ServiceName} remains registered until reboot; " +
                          "the device, endpoints and driver package are removed, so this is not an uninstall failure");

        if (!leftovers)
        {
            OutcomeKind kind = UninstallAudioSettle.DecideAudioUninstallOutcome(settled: true, reboot);
            return SetupOutcome.Create(kind);
        }

        if (reboot)
            return SetupOutcome.Create(OutcomeKind.UninstallRebootRequired);

        string detail = errors.Count > 0
            ? string.Join("; ", errors)
            : BuildLeftoverDetail(after, leftoverInfs, serviceLeft);
        return SetupOutcome.Create(OutcomeKind.UninstallError, detail);
    }

    private SetupOutcome InstallStaged(
        StagedPackage package,
        DriverStatusSnapshot before,
        bool forceReinstall,
        AudioDeviceInfo? previousDefault,
        IProgress<string>? progress)
    {
        Report(progress, Loc.T("step.copyInf"));
        bool copied = TryCopyOemInf(package.InfPath, out string? copiedTarget, out int copyError, out string copyErrorText);
        if (copied)
        {
            SetupLog.Info($"SetupCopyOEMInf succeeded: target={copiedTarget}");
        }
        else
        {
            SetupLog.Warn($"SetupCopyOEMInf failed: Win32 {copyError} ({copyErrorText})");
            ProcessResult addResult = RunPnputil("/add-driver", package.InfPath);
            if (addResult.ExitCode != 0)
            {
                IReadOnlyList<string> existing = DeviceInventory.FindUnitraOemInfs();
                if (existing.Count == 0)
                {
                    string detail =
                        $"SetupCopyOEMInf failed: Win32 {copyError} ({copyErrorText}); " +
                        $"pnputil /add-driver exit {addResult.ExitCode}: {FirstLine(addResult.Combined)}";
                    return SetupOutcome.Create(OutcomeKind.InstallError, detail);
                }
                SetupLog.Warn("pnputil /add-driver failed, but Unitra OEM INF is already present: " +
                              string.Join(", ", existing));
            }
        }

        InventoryProbe inventoryBefore = DeviceInventory.Query();
        DeviceRecord? targetDevice = inventoryBefore.Devices.FirstOrDefault(d => d.IsUnitra);
        if (targetDevice is null && before.Installed && inventoryBefore.Devices.Count == 1)
            targetDevice = inventoryBefore.Devices[0];

        ExistingDeviceAction deviceAction = DeviceRepairPolicy.DecideForExistingDevice(targetDevice);
        bool repairAttempted = deviceAction == ExistingDeviceAction.RemoveAndRecreate;
        if (deviceAction == ExistingDeviceAction.RemoveAndRecreate && targetDevice is not null)
        {
            Report(progress, Loc.Format("step.repairDevice", targetDevice.InstanceId));
            SetupLog.Warn(
                $"Existing device {targetDevice.InstanceId} is unhealthy " +
                $"(started={targetDevice.Started}, problem={targetDevice.ProblemCode}, service={targetDevice.ServiceName}); " +
                "removing and recreating it before driver binding");
            if (RemoveDevice(targetDevice.InstanceId, out _, out string removeError))
            {
                bool gone = WaitForDeviceGone(targetDevice.InstanceId);
                SetupLog.Info($"Unhealthy device {targetDevice.InstanceId} removed: gone={gone}");
                targetDevice = null;
            }
            else
            {
                SetupLog.Warn("Failed to remove unhealthy device; continuing with existing device: " + removeError);
            }
        }

        string? instanceId = targetDevice?.InstanceId;
        if (targetDevice is null)
        {
            Report(progress, Loc.T("step.createDevice"));
            CreateDeviceResult createResult = CreateRootDevice();
            if (!createResult.Success)
            {
                string detail =
                    $"failed to create root device {SetupConstants.HardwareId}: " +
                    $"Win32 {createResult.ErrorCode} ({createResult.ErrorText})";
                return SetupOutcome.Create(OutcomeKind.InstallError, detail);
            }
            instanceId = createResult.InstanceId;
            SetupLog.Info($"Root device created: instanceId={instanceId}");
        }
        else
        {
            SetupLog.Info(
                $"Existing device found: {targetDevice.InstanceId} (service={targetDevice.ServiceName}, " +
                $"started={targetDevice.Started}, problem={targetDevice.ProblemCode}, isUnitra={targetDevice.IsUnitra})");
        }

        BindDriverResult bind = BindDriver(package, instanceId, progress);
        Report(progress, Loc.Format("step.waitDevices", EndpointsWaitSeconds));
        bool endpointsOk = WaitForEndpoints(EndpointsWaitSeconds, out EndpointProbe lastEndpoints);
        SetupLog.Info(
            $"Endpoints after install: {SetupConstants.SpeakerFriendlyName}={lastEndpoints.Speaker}, " +
            $"{SetupConstants.MicrophoneFriendlyName}={lastEndpoints.Microphone}");

        if (endpointsOk)
            return CompleteInstallSuccess(package, before, forceReinstall, previousDefault, progress);

        InventoryProbe inventoryAfter = DeviceInventory.Query();
        DeviceRecord? deviceAfter = inventoryAfter.Devices.FirstOrDefault(d => d.IsUnitra)
                                    ?? inventoryAfter.Devices.FirstOrDefault();

        if (!bind.Reboot && !repairAttempted &&
            DeviceRepairPolicy.ShouldRetryAfterTimeout(deviceAfter, bind.Reboot) &&
            deviceAfter is not null)
        {
            repairAttempted = true;
            Report(progress, Loc.Format("step.repairDevice", deviceAfter.InstanceId));
            SetupLog.Warn(
                $"Endpoints did not appear and device {deviceAfter.InstanceId} is unhealthy " +
                $"(started={deviceAfter.Started}, problem={deviceAfter.ProblemCode}); " +
                "attempting one repair: remove and recreate");
            if (RemoveDevice(deviceAfter.InstanceId, out _, out string removeError))
            {
                bool gone = WaitForDeviceGone(deviceAfter.InstanceId);
                SetupLog.Info($"Unhealthy device {deviceAfter.InstanceId} removed for repair: gone={gone}");
                CreateDeviceResult recreate = CreateRootDevice();
                if (recreate.Success)
                {
                    SetupLog.Info($"Root device recreated: instanceId={recreate.InstanceId}");
                    bind = BindDriver(package, recreate.InstanceId, progress);
                    Report(progress, Loc.Format("step.waitDevices", EndpointsWaitSeconds));
                    endpointsOk = WaitForEndpoints(EndpointsWaitSeconds, out lastEndpoints);
                    SetupLog.Info(
                        $"Endpoints after repair: {SetupConstants.SpeakerFriendlyName}={lastEndpoints.Speaker}, " +
                        $"{SetupConstants.MicrophoneFriendlyName}={lastEndpoints.Microphone}");
                    if (endpointsOk)
                        return CompleteInstallSuccess(package, before, forceReinstall, previousDefault, progress);
                }
                else
                {
                    SetupLog.Warn(
                        $"Failed to recreate device during repair: Win32 {recreate.ErrorCode} ({recreate.ErrorText})");
                }
            }
            else
            {
                SetupLog.Warn("Failed to remove unhealthy device for repair: " + removeError);
            }

            inventoryAfter = DeviceInventory.Query();
            deviceAfter = inventoryAfter.Devices.FirstOrDefault(d => d.IsUnitra)
                          ?? inventoryAfter.Devices.FirstOrDefault();
        }

        string deviceInfo = deviceAfter is null
            ? "device not found"
            : $"device {deviceAfter.InstanceId}: started={deviceAfter.Started}, " +
              $"problem={deviceAfter.ProblemCode}, service={deviceAfter.ServiceName}";

        if (bind.Reboot)
        {
            SetupLog.Warn("Endpoints are not active yet; Windows requested a reboot. " + deviceInfo);
            string? cameraWarning = InstallCamera(package, progress);
            ApplyDefaultPlaybackGuard(previousDefault, progress);
            return SetupOutcome.Create(OutcomeKind.RebootRequired) with { Warning = cameraWarning };
        }

        string errorDetail = !bind.UpdateAccepted
            ? $"UpdateDriverForPlugAndPlayDevices failed: Win32 {bind.UpdateError} ({bind.UpdateErrorText}); {deviceInfo}"
            : $"Audio endpoints did not appear within {EndpointsWaitSeconds} s: {deviceInfo}";
        return SetupOutcome.Create(OutcomeKind.InstallError, errorDetail);
    }

    private static SetupOutcome CompleteInstallSuccess(
        StagedPackage package,
        DriverStatusSnapshot before,
        bool forceReinstall,
        AudioDeviceInfo? previousDefault,
        IProgress<string>? progress)
    {
        SetupLog.Info(
            $"Installation verified: {SetupConstants.SpeakerFriendlyName} and " +
            $"{SetupConstants.MicrophoneFriendlyName} are active");
        string? cameraWarning = InstallCamera(package, progress);
        ApplyDefaultPlaybackGuard(previousDefault, progress);
        SetupOutcome outcome = SetupOutcome.Create(before.Installed && forceReinstall
            ? OutcomeKind.AlreadyInstalled
            : OutcomeKind.Success);
        return outcome with { Warning = cameraWarning };
    }

    private static BindDriverResult BindDriver(
        StagedPackage package,
        string? instanceId,
        IProgress<string>? progress)
    {
        Report(progress, Loc.T("step.bindDriver"));
        bool updateOk = SetupApiNative.UpdateDriverForPlugAndPlayDevicesW(
            IntPtr.Zero,
            SetupConstants.HardwareId,
            package.InfPath,
            SetupApiNative.INSTALLFLAG_FORCE | SetupApiNative.INSTALLFLAG_NONINTERACTIVE,
            out int rebootInt);
        int updateError = updateOk ? 0 : Marshal.GetLastWin32Error();
        string updateErrorText = updateError == 0 ? string.Empty : ErrorText(updateError);
        bool reboot = rebootInt != 0;
        SetupLog.Info(
            $"UpdateDriverForPlugAndPlayDevices: ok={updateOk}, reboot={reboot}, " +
            $"win32={updateError} ({updateErrorText})");

        bool updateAccepted = updateOk;
        if (!updateAccepted)
        {
            ProcessResult pnpResult = RunPnputil("/add-driver", package.InfPath, "/install");
            if (pnpResult.ExitCode == 0)
            {
                updateAccepted = true;
                reboot |= pnpResult.MentionsReboot;
            }
            else if (!string.IsNullOrEmpty(instanceId))
            {
                bool difOk = CallDif(instanceId, SetupApiNative.DIF_INSTALLDEVICE, out int difError, out string difErrorText);
                SetupLog.Info($"DIF_INSTALLDEVICE {instanceId}: ok={difOk}, win32={difError} ({difErrorText})");
                if (difOk)
                    updateAccepted = true;
            }
        }

        return new BindDriverResult(updateAccepted, reboot, updateError, updateErrorText);
    }

    private static bool RemoveDevice(string instanceId, out bool reboot, out string errorDetail)
    {
        reboot = false;
        errorDetail = string.Empty;

        bool removed = CallDif(instanceId, SetupApiNative.DIF_REMOVE, out int difError, out string difErrorText);
        SetupLog.Info($"DIF_REMOVE {instanceId}: ok={removed}, win32={difError} ({difErrorText})");
        if (removed)
            return true;

        ProcessResult result = RunPnputil("/remove-device", instanceId);
        if (result.ExitCode == 0)
        {
            reboot = result.MentionsReboot;
            return true;
        }

        errorDetail =
            $"remove device {instanceId}: Win32 {difError} ({difErrorText}); " +
            $"pnputil exit {result.ExitCode}: {FirstLine(result.Combined)}";
        return false;
    }

    private static bool WaitForDeviceGone(string instanceId, int timeoutMs = 5000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (true)
        {
            InventoryProbe inventory = DeviceInventory.Query();
            bool stillPresent = inventory.Devices.Any(d =>
                string.Equals(d.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase));
            if (!stillPresent)
                return true;
            if (DateTime.UtcNow >= deadline)
                return false;
            Thread.Sleep(250);
        }
    }

    private static DriverStatusSnapshot EvaluateCurrentStatus(bool verifySignature, ResourceReport? resources)
    {
        ResourceReport report = resources ?? EmbeddedResources.Verify();
        bool? signatureValid = null;
        string? signatureDetail = null;
        if (verifySignature)
        {
            var signature = SignatureVerifier.VerifyEmbeddedCatalog();
            signatureValid = signature.Valid;
            signatureDetail = signature.Detail;
            SetupLog.Info("Embedded catalog signature: " + (signature.Valid ? "valid" : signature.Detail));
        }

        InventoryProbe inventory = DeviceInventory.Query();
        EndpointProbe endpoints = AudioEndpointProbe.Query();
        SystemProbe probe = new(
            DevicePresent: inventory.DevicePresent,
            DeviceIsUnitra: inventory.DeviceIsUnitra,
            DeviceInstanceId: inventory.InstanceId,
            DeviceStarted: inventory.Started,
            DeviceProblem: inventory.ProblemCode,
            ServicePresent: inventory.ServicePresent,
            ServiceIsUnitra: inventory.ServiceIsUnitra,
            ServiceImagePath: inventory.ServiceImagePath,
            SpeakerEndpoint: endpoints.Speaker,
            MicrophoneEndpoint: endpoints.Microphone,
            UnitraOemInfs: inventory.UnitraOemInfs);

        return StatusClassifier.Evaluate(probe, report, signatureValid, signatureDetail, VirtualCameraInventory.Query());
    }

    private static bool WaitForEndpoints(int seconds, out EndpointProbe last)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            last = AudioEndpointProbe.Query();
            if (last.Pair)
                return true;
            if (DateTime.UtcNow >= deadline)
                return false;
            Thread.Sleep(EndpointPollMilliseconds);
        }
    }

    private static CreateDeviceResult CreateRootDevice()
    {
        Guid mediaClass = SetupConstants.MediaClassGuid;
        IntPtr deviceInfoSet = SetupApiNative.SetupDiCreateDeviceInfoList(ref mediaClass, IntPtr.Zero);
        if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
        {
            int error = Marshal.GetLastWin32Error();
            return CreateDeviceResult.Fail(error);
        }

        try
        {
            var data = new SetupApiNative.SP_DEVINFO_DATA
            {
                cbSize = (uint)Marshal.SizeOf<SetupApiNative.SP_DEVINFO_DATA>()
            };

            // DICD_GENERATE_ID expects a root-enumerated device ID without the "ROOT\" prefix
            // (passing the full "ROOT\VirtualAudioDriver" fails with SPAPI_E_INVALID_DEVINST_NAME 0xE0000205).
            if (!SetupApiNative.SetupDiCreateDeviceInfoW(
                    deviceInfoSet,
                    SetupConstants.RootDeviceId,
                    ref mediaClass,
                    SetupConstants.PackageDescription,
                    IntPtr.Zero,
                    SetupApiNative.DICD_GENERATE_ID,
                    ref data))
            {
                return CreateDeviceResult.Fail(Marshal.GetLastWin32Error());
            }

            byte[] hardwareIdBytes = Encoding.Unicode.GetBytes(SetupConstants.HardwareId + "\0\0");
            if (!SetupApiNative.SetupDiSetDeviceRegistryPropertyW(
                    deviceInfoSet,
                    ref data,
                    SetupApiNative.SPDRP_HARDWAREID,
                    hardwareIdBytes,
                    (uint)hardwareIdBytes.Length))
            {
                return CreateDeviceResult.Fail(Marshal.GetLastWin32Error());
            }

            if (!SetupApiNative.SetupDiCallClassInstaller(
                    SetupApiNative.DIF_REGISTERDEVICE,
                    deviceInfoSet,
                    ref data))
            {
                return CreateDeviceResult.Fail(Marshal.GetLastWin32Error());
            }

            string? instanceId = GetInstanceId(deviceInfoSet, ref data);
            return new CreateDeviceResult(true, instanceId, 0, string.Empty);
        }
        finally
        {
            SetupApiNative.SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }

    private static bool CallDif(string instanceId, uint function, out int error, out string errorText)
    {
        error = 0;
        errorText = string.Empty;
        Guid mediaClass = SetupConstants.MediaClassGuid;
        IntPtr deviceInfoSet = SetupApiNative.SetupDiCreateDeviceInfoList(ref mediaClass, IntPtr.Zero);
        if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
        {
            error = Marshal.GetLastWin32Error();
            errorText = error == 0 ? string.Empty : ErrorText(error);
            return false;
        }

        try
        {
            var data = new SetupApiNative.SP_DEVINFO_DATA
            {
                cbSize = (uint)Marshal.SizeOf<SetupApiNative.SP_DEVINFO_DATA>()
            };
            if (!SetupApiNative.SetupDiOpenDeviceInfoW(deviceInfoSet, instanceId, IntPtr.Zero, 0, ref data))
            {
                error = Marshal.GetLastWin32Error();
                errorText = error == 0 ? string.Empty : ErrorText(error);
                return false;
            }

            if (function == SetupApiNative.DIF_REMOVE)
            {
                var parameters = new SetupApiNative.SP_REMOVEDEVICE_PARAMS
                {
                    ClassInstallHeader = new SetupApiNative.SP_CLASSINSTALL_HEADER
                    {
                        cbSize = (uint)Marshal.SizeOf<SetupApiNative.SP_CLASSINSTALL_HEADER>(),
                        InstallFunction = SetupApiNative.DIF_REMOVE
                    },
                    Scope = SetupApiNative.DI_REMOVEDEVICE_GLOBAL,
                    HwProfile = 0
                };

                if (!SetupApiNative.SetupDiSetClassInstallParamsW(
                        deviceInfoSet,
                        ref data,
                        ref parameters,
                        (uint)Marshal.SizeOf<SetupApiNative.SP_REMOVEDEVICE_PARAMS>()))
                {
                    error = Marshal.GetLastWin32Error();
                    errorText = error == 0 ? string.Empty : ErrorText(error);
                    return false;
                }
            }

            bool ok = SetupApiNative.SetupDiCallClassInstaller(function, deviceInfoSet, ref data);
            if (!ok)
            {
                error = Marshal.GetLastWin32Error();
                errorText = error == 0 ? string.Empty : ErrorText(error);
            }
            return ok;
        }
        finally
        {
            SetupApiNative.SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }

    private static bool TryCopyOemInf(string sourceInf, out string? targetInf, out int error, out string errorText)
    {
        targetInf = null;
        error = 0;
        errorText = string.Empty;

        int capacity = 520;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var target = new StringBuilder(capacity);
            var component = new StringBuilder(capacity);
            bool ok = SetupApiNative.SetupCopyOEMInfW(
                sourceInf,
                null,
                SetupApiNative.SPOST_PATH,
                0,
                target,
                (uint)capacity,
                out uint required,
                component);
            error = ok ? 0 : Marshal.GetLastWin32Error();
            if (!ok && error == SetupApiNative.ERROR_INSUFFICIENT_BUFFER && required > capacity)
            {
                capacity = (int)Math.Min(required + 2, 32768);
                continue;
            }

            if (ok)
            {
                targetInf = target.ToString();
                if (string.IsNullOrWhiteSpace(targetInf))
                {
                    string componentName = component.ToString();
                    if (!string.IsNullOrWhiteSpace(componentName))
                    {
                        targetInf = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                            "INF",
                            componentName);
                    }
                }
            }

            errorText = error == 0 ? string.Empty : ErrorText(error);
            return ok;
        }

        errorText = error == 0 ? string.Empty : ErrorText(error);
        return false;
    }

    private static string? GetInstanceId(IntPtr deviceInfoSet, ref SetupApiNative.SP_DEVINFO_DATA data)
    {
        var buffer = new StringBuilder(260);
        if (SetupApiNative.SetupDiGetDeviceInstanceIdW(
                deviceInfoSet, ref data, buffer, (uint)buffer.Capacity, out uint required))
        {
            return buffer.ToString();
        }

        if (required > buffer.Capacity)
        {
            buffer = new StringBuilder((int)required + 2);
            if (SetupApiNative.SetupDiGetDeviceInstanceIdW(
                    deviceInfoSet, ref data, buffer, (uint)buffer.Capacity, out _))
            {
                return buffer.ToString();
            }
        }
        return null;
    }

    private static ProcessResult RunPnputil(params string[] args)
    {
        string exe = ProcessRunner.PnputilPath;
        var list = new List<string>(args);
        SetupLog.Info("Running: " + exe + " " + string.Join(" ", args.Select(a => a.Contains(' ') ? $"\"{a}\"" : a)));
        ProcessResult result = ProcessRunner.Run(exe, list);
        SetupLog.Info(
            $"pnputil exit={result.ExitCode}{(result.TimedOut ? " (timeout)" : string.Empty)}: {result.Combined}");
        return result;
    }

    private static string BuildLeftoverDetail(
        DriverStatusSnapshot after,
        IReadOnlyList<string> leftoverInfs,
        bool serviceLeft)
    {
        var parts = new List<string>();
        if (after.Installed || after.Endpoints.Pair)
            parts.Add("Unitra audio endpoints are still active");
        if (after.DevicePresent && after.DeviceIsUnitra)
            parts.Add($"device {after.DeviceInstanceId ?? SetupConstants.HardwareId} is still present");
        if (leftoverInfs.Count > 0)
            parts.Add("driver packages still installed: " + string.Join(", ", leftoverInfs.Select(Path.GetFileName)));
        if (parts.Count == 0 && serviceLeft)
            parts.Add($"service {SetupConstants.ServiceName} is still registered");
        if (parts.Count == 0)
            parts.Add("driver remnants are still present");
        return string.Join("; ", parts);
    }

    private static string? InstallCamera(StagedPackage package, IProgress<string>? progress)
    {
        VirtualCameraOperationResult result = VirtualCameraManager.EnsureInstalled(package.CameraDllPath, progress);
        if (result.Success)
            return null;

        string detail = result.WarningDetail ?? "virtual camera registration failed";
        SetupLog.Warn("Virtual camera warning: " + detail);
        return Loc.Format("msg.camera.warning", detail);
    }

    private static void ApplyDefaultPlaybackGuard(AudioDeviceInfo? previousDefault, IProgress<string>? progress)
    {
        try
        {
            Report(progress, Loc.T("step.defaultGuard"));
            DefaultGuardResult result = DefaultAudioDevices.ApplyGuard(previousDefault);
            string oldName = result.OldDefault ?? "<none>";
            string newName = result.NewDefault ?? result.Target?.FriendlyName ?? "<none>";

            switch (result.Decision)
            {
                case DefaultPlaybackDecision.KeepCurrent:
                    progress?.Report(Loc.Format("step.defaultKept", newName));
                    break;
                case DefaultPlaybackDecision.SwitchToPrevious:
                case DefaultPlaybackDecision.SwitchToPhysical:
                    progress?.Report(Loc.Format("step.defaultSwitched", oldName, newName));
                    break;
                case DefaultPlaybackDecision.NoPhysicalCandidate:
                    progress?.Report(Loc.Format("step.defaultNoCandidate", oldName));
                    break;
                case DefaultPlaybackDecision.NoCurrentDevice:
                    SetupLog.Warn("Default playback guard: no default render device");
                    break;
            }

            SetupLog.Info(
                $"Default playback guard outcome: decision={result.Decision}, old='{oldName}', new='{newName}', " +
                $"applied={result.Applied}, verified={result.Verified}, error={result.Error ?? "<none>"}");
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Default playback guard wrapper failed: " + ex.Message);
        }
    }

    private static void Report(IProgress<string>? progress, string message)
    {
        SetupLog.Info("STEP: " + message);
        progress?.Report(message);
    }

    private static SetupOutcome Finish(SetupOutcome outcome, IProgress<string>? progress)
    {
        string detail = string.IsNullOrWhiteSpace(outcome.Detail) ? string.Empty : " | " + outcome.Detail;
        SetupLog.Info($"Outcome: {outcome.Kind} (exit code {outcome.Code}): {outcome.Message}{detail}");
        return outcome;
    }

    private static string FirstLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;
        int index = text.IndexOfAny(new[] { '\r', '\n' });
        return (index >= 0 ? text[..index] : text).Trim();
    }

    private static string ErrorText(int error)
    {
        if (error == 0)
            return string.Empty;
        try { return new Win32Exception(error).Message; }
        catch { return string.Empty; }
    }

    public static bool IsAdministrator()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private sealed record CreateDeviceResult(bool Success, string? InstanceId, int ErrorCode, string ErrorText)
    {
        public static CreateDeviceResult Fail(int error) =>
            new(false, null, error, SetupEngine.ErrorText(error));
    }

    private sealed record BindDriverResult(
        bool UpdateAccepted,
        bool Reboot,
        int UpdateError,
        string UpdateErrorText);

    private sealed record UninstallProbe(DriverStatusSnapshot Status, IReadOnlyList<string> Infs);
}
