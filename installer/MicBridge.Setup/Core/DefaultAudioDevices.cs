using System.ComponentModel;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace MicBridge.Setup.Core;

public sealed record DefaultGuardResult(
    DefaultPlaybackDecision Decision,
    AudioDeviceInfo? Target,
    string? OldDefault,
    string? NewDefault,
    bool Applied,
    bool Verified,
    string? Error);

public static class DefaultAudioDevices
{
    private const int RoleConsole = 0;
    private const int RoleMultimedia = 1;
    private const int RoleCommunications = 2;

    public static AudioDeviceInfo? CapturePreviousDefault()
    {
        try
        {
            AudioDeviceInfo? current = GetDefaultRender(Role.Multimedia);
            if (current is null)
            {
                SetupLog.Info("Default playback before install: none");
                return null;
            }

            bool isVirtual = DefaultPlaybackGuard.IsVirtualMicRender(current.FriendlyName);
            SetupLog.Info(
                $"Default playback before install: '{current.FriendlyName}' ({current.Id}), " +
                $"virtualMicRender={isVirtual}, remembered={!isVirtual}");
            return isVirtual ? null : current;
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Reading default playback before install failed: " + ex.Message);
            return null;
        }
    }

    public static DefaultGuardResult ApplyGuard(AudioDeviceInfo? previousDefault)
    {
        AudioDeviceInfo? current = null;
        try
        {
            current = GetDefaultRender(Role.Multimedia);
            IReadOnlyList<AudioDeviceInfo> active = GetActiveRenders();
            DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(current, active, previousDefault);
            string oldName = current?.FriendlyName ?? "<none>";
            string targetName = plan.Target?.FriendlyName ?? "<none>";

            SetupLog.Info(
                $"Default playback guard: current='{oldName}', previous='{previousDefault?.FriendlyName ?? "<none>"}', " +
                $"decision={plan.Decision}, target='{targetName}'");

            switch (plan.Decision)
            {
                case DefaultPlaybackDecision.NoCurrentDevice:
                    SetupLog.Warn("Default playback guard: no default render device found");
                    return new DefaultGuardResult(plan.Decision, null, null, null, false, false, "no default render device");

                case DefaultPlaybackDecision.KeepCurrent:
                    SetupLog.Info($"Default playback guard: keeping physical default '{oldName}'");
                    return new DefaultGuardResult(plan.Decision, null, oldName, oldName, false, true, null);

                case DefaultPlaybackDecision.NoPhysicalCandidate:
                    SetupLog.Warn(
                        $"Default playback guard: default '{oldName}' is a virtual microphone render, " +
                        "but no physical playback candidate is available");
                    return new DefaultGuardResult(
                        plan.Decision, null, oldName, oldName, false, false, "no physical playback candidate");

                case DefaultPlaybackDecision.SwitchToPrevious:
                case DefaultPlaybackDecision.SwitchToPhysical:
                    if (plan.Target is null)
                    {
                        SetupLog.Warn("Default playback guard: switch requested without target");
                        return new DefaultGuardResult(
                            DefaultPlaybackDecision.NoPhysicalCandidate, null, oldName, oldName, false, false, "no target");
                    }

                    return ApplySwitch(plan, oldName, targetName);

                default:
                    return new DefaultGuardResult(plan.Decision, plan.Target, oldName, oldName, false, false, "unknown decision");
            }
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Default playback guard failed: " + ex.Message);
            return new DefaultGuardResult(
                DefaultPlaybackDecision.NoCurrentDevice,
                null,
                current?.FriendlyName,
                current?.FriendlyName,
                false,
                false,
                ex.Message);
        }
    }

    private static DefaultGuardResult ApplySwitch(DefaultPlaybackPlan plan, string oldName, string targetName)
    {
        AudioDeviceInfo target = plan.Target!;
        bool allRolesOk = true;
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                foreach ((int role, string roleName) in new[]
                         {
                             (RoleConsole, "eConsole"),
                             (RoleMultimedia, "eMultimedia"),
                             (RoleCommunications, "eCommunications")
                         })
                {
                    int hr = policy.SetDefaultEndpoint(target.Id, role);
                    if (hr == 0)
                    {
                        SetupLog.Info($"IPolicyConfig.SetDefaultEndpoint({roleName}={role}) -> '{target.FriendlyName}' hr=0");
                    }
                    else
                    {
                        allRolesOk = false;
                        SetupLog.Warn(
                            $"IPolicyConfig.SetDefaultEndpoint({roleName}={role}) failed: " +
                            $"hr=0x{unchecked((uint)hr):X8} ({DescribeHResult(hr)})");
                    }
                }
            }
            finally
            {
                try { Marshal.ReleaseComObject(policy); } catch { }
            }
        }
        catch (Exception ex)
        {
            allRolesOk = false;
            SetupLog.Warn("IPolicyConfig.SetDefaultEndpoint failed: " + ex.Message);
        }

        AudioDeviceInfo? after = null;
        bool verified = false;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            Thread.Sleep(100);
            after = GetDefaultRender(Role.Multimedia);
            verified = after is not null && string.Equals(after.Id, target.Id, StringComparison.OrdinalIgnoreCase);
            if (verified)
                break;
        }
        string newName = after?.FriendlyName ?? target.FriendlyName;
        SetupLog.Info(
            $"Default playback guard: old='{oldName}', new='{newName}', target='{target.FriendlyName}', " +
            $"allRolesOk={allRolesOk}, verified={verified}");

        return new DefaultGuardResult(
            plan.Decision,
            target,
            oldName,
            newName,
            allRolesOk,
            verified,
            allRolesOk && verified ? null : "default endpoint switch not fully confirmed");
    }

    public static AudioDeviceInfo? GetDefaultRender(Role role)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            if (!enumerator.HasDefaultAudioEndpoint(DataFlow.Render, role))
                return null;
            using MMDevice device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, role);
            return new AudioDeviceInfo(device.ID, device.FriendlyName);
        }
        catch (Exception ex)
        {
            SetupLog.Warn($"Reading default render device ({role}) failed: {ex.Message}");
            return null;
        }
    }

    public static IReadOnlyList<AudioDeviceInfo> GetActiveRenders()
    {
        var result = new List<AudioDeviceInfo>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (MMDevice device in devices)
            {
                try
                {
                    result.Add(new AudioDeviceInfo(device.ID, device.FriendlyName));
                }
                catch
                {
                    // Ignore a single broken endpoint.
                }
                finally
                {
                    device.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Enumerating active render devices failed: " + ex.Message);
        }
        return result;
    }

    private static string DescribeHResult(int hr)
    {
        try
        {
            return new Win32Exception(hr).Message;
        }
        catch
        {
            return string.Empty;
        }
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClient
    {
    }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string p, out IntPtr f);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, out IntPtr f);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p, IntPtr a, IntPtr b);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, out long a, out long c);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string p, ref long a);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string p, out IntPtr m);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string p, IntPtr m);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, IntPtr k, out IntPtr v);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, IntPtr k, IntPtr v);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string p, int r);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool v);
    }
}
