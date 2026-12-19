using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using MicBridge.Setup.Core.Native;

namespace MicBridge.Setup.Core;

public static class DeviceInventory
{
    public static InventoryProbe Query()
    {
        var devices = new List<DeviceRecord>();
        IntPtr deviceInfoSet = SetupApiNative.SetupDiGetClassDevsW(
            IntPtr.Zero,
            null,
            IntPtr.Zero,
            SetupApiNative.DIGCF_PRESENT | SetupApiNative.DIGCF_ALLCLASSES);

        if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
        {
            int error = Marshal.GetLastWin32Error();
            SetupLog.Warn($"SetupDiGetClassDevs failed: Win32 {error} ({ErrorText(error)})");
        }
        else
        {
            try
            {
                uint index = 0;
                while (true)
                {
                    var data = new SetupApiNative.SP_DEVINFO_DATA
                    {
                        cbSize = (uint)Marshal.SizeOf<SetupApiNative.SP_DEVINFO_DATA>()
                    };
                    if (!SetupApiNative.SetupDiEnumDeviceInfo(deviceInfoSet, index, ref data))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error != SetupApiNative.ERROR_NO_MORE_ITEMS)
                            SetupLog.Warn($"SetupDiEnumDeviceInfo failed at index {index}: Win32 {error} ({ErrorText(error)})");
                        break;
                    }
                    index++;

                    List<string> hardwareIds = GetMultiStringProperty(deviceInfoSet, ref data, SetupApiNative.SPDRP_HARDWAREID);
                    if (!hardwareIds.Any(id => string.Equals(id, SetupConstants.HardwareId, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    DeviceRecord record = ReadDeviceRecord(deviceInfoSet, ref data);
                    devices.Add(record);
                }
            }
            finally
            {
                SetupApiNative.SetupDiDestroyDeviceInfoList(deviceInfoSet);
            }
        }

        ServiceState service = ReadServiceInfo();
        IReadOnlyList<string> unitraOemInfs = FindUnitraOemInfs();

        DeviceRecord? primary = devices.FirstOrDefault(d => d.IsUnitra) ?? devices.FirstOrDefault();
        return new InventoryProbe(
            DevicePresent: devices.Count > 0,
            DeviceIsUnitra: devices.Any(d => d.IsUnitra),
            InstanceId: primary?.InstanceId,
            Started: primary?.Started ?? false,
            ProblemCode: primary?.ProblemCode ?? 0,
            ServicePresent: service.Present,
            ServiceIsUnitra: service.IsUnitra,
            ServiceImagePath: service.ImagePath,
            Devices: devices,
            UnitraOemInfs: unitraOemInfs);
    }

    public static IReadOnlyList<string> FindUnitraOemInfs()
    {
        var result = new List<string>();
        try
        {
            string infDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF");
            if (!Directory.Exists(infDir))
                return result;

            foreach (string file in Directory.EnumerateFiles(infDir, "oem*.inf"))
            {
                try
                {
                    if (EndpointMatcher.IsUnitraInfText(ReadInfText(file)))
                        result.Add(file);
                }
                catch
                {
                    // Ignore unreadable OEM INF files.
                }
            }
        }
        catch (Exception ex)
        {
            SetupLog.Warn("Enumerating OEM INF files failed: " + ex.Message);
        }

        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    private static DeviceRecord ReadDeviceRecord(IntPtr deviceInfoSet, ref SetupApiNative.SP_DEVINFO_DATA data)
    {
        string instanceId = GetInstanceId(deviceInfoSet, ref data) ?? string.Empty;
        string? serviceName = GetStringProperty(deviceInfoSet, ref data, SetupApiNative.SPDRP_SERVICE);
        string? driverKey = GetStringProperty(deviceInfoSet, ref data, SetupApiNative.SPDRP_DRIVER);
        string? mfg = GetStringProperty(deviceInfoSet, ref data, SetupApiNative.SPDRP_MFG);
        string? deviceDesc = GetStringProperty(deviceInfoSet, ref data, SetupApiNative.SPDRP_DEVICEDESC);
        string? friendlyName = GetStringProperty(deviceInfoSet, ref data, SetupApiNative.SPDRP_FRIENDLYNAME);

        string? providerName = null;
        string? driverDesc = null;
        string? infName = null;
        if (!string.IsNullOrWhiteSpace(driverKey))
        {
            try
            {
                using RegistryKey? classKey = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Class\" + driverKey);
                if (classKey is not null)
                {
                    providerName = classKey.GetValue("ProviderName") as string;
                    driverDesc = classKey.GetValue("DriverDesc") as string;
                    infName = classKey.GetValue("InfPath") as string;
                }
            }
            catch
            {
                // Device metadata is best effort.
            }
        }

        bool isUnitra =
            EndpointMatcher.ContainsUnitraBrand(providerName) ||
            EndpointMatcher.ContainsUnitraBrand(driverDesc) ||
            EndpointMatcher.ContainsUnitraBrand(mfg) ||
            EndpointMatcher.ContainsUnitraBrand(deviceDesc) ||
            EndpointMatcher.ContainsUnitraBrand(friendlyName) ||
            EndpointMatcher.IsUnitraInfText(ReadInfForDevice(infName));

        bool started = false;
        uint problemCode = 0;
        if (!string.IsNullOrEmpty(instanceId))
            ReadDevNodeStatus(instanceId, out started, out problemCode);

        return new DeviceRecord(instanceId, serviceName, isUnitra, started, problemCode, infName, mfg);
    }

    private static string? ReadInfForDevice(string? infName)
    {
        if (string.IsNullOrWhiteSpace(infName))
            return null;

        try
        {
            string path = Path.IsPathRooted(infName)
                ? infName
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", infName);
            return File.Exists(path) ? ReadInfText(path) : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? ReadInfText(string path)
    {
        try
        {
            using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch
        {
            return null;
        }
    }

    private static ServiceState ReadServiceInfo()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\" + SetupConstants.ServiceName);
            if (key is null)
                return new ServiceState(false, false, null);

            string? displayName = key.GetValue("DisplayName") as string;
            string? description = key.GetValue("Description") as string;
            string? imagePath = key.GetValue("ImagePath") as string;
            bool isUnitra = EndpointMatcher.ContainsUnitraBrand(displayName) ||
                            EndpointMatcher.ContainsUnitraBrand(description);

            if (!isUnitra)
            {
                string? resolved = ResolveServiceImagePath(imagePath);
                if (resolved is not null && File.Exists(resolved))
                {
                    try
                    {
                        string hash = ResourceVerifier.ComputeFileSha256(resolved);
                        isUnitra = string.Equals(hash, SetupConstants.SysSha256, StringComparison.OrdinalIgnoreCase);
                    }
                    catch
                    {
                        // Ignore unreadable driver binary.
                    }
                }
            }

            return new ServiceState(true, isUnitra, imagePath);
        }
        catch
        {
            return new ServiceState(false, false, null);
        }
    }

    private static string? ResolveServiceImagePath(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        string path = imagePath.Trim().Trim('"');
        const string ntPrefix = @"\??\";
        if (path.StartsWith(ntPrefix, StringComparison.Ordinal))
            path = path[ntPrefix.Length..];

        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        const string systemRoot = @"\SystemRoot\";
        if (path.StartsWith(systemRoot, StringComparison.OrdinalIgnoreCase))
            return Path.Combine(windows, path[systemRoot.Length..]);

        if (Path.IsPathRooted(path))
            return path;

        if (path.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(@"system32\", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(windows, path);

        return Path.Combine(windows, "System32", path);
    }

    private static void ReadDevNodeStatus(string instanceId, out bool started, out uint problemCode)
    {
        started = false;
        problemCode = 0;
        try
        {
            int cr = SetupApiNative.CM_Locate_DevNodeW(out uint devInst, instanceId, 0);
            if (cr != 0)
                return;

            cr = SetupApiNative.CM_Get_DevNode_Status(out uint status, out uint problem, devInst, 0);
            if (cr == 0)
            {
                started = (status & 0x00000001) != 0;
                problemCode = problem;
            }
        }
        catch
        {
            // Best effort.
        }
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

    private static string? GetStringProperty(IntPtr deviceInfoSet, ref SetupApiNative.SP_DEVINFO_DATA data, uint property)
    {
        byte[] bytes = GetPropertyBytes(deviceInfoSet, ref data, property);
        if (bytes.Length == 0)
            return null;
        return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
    }

    private static List<string> GetMultiStringProperty(IntPtr deviceInfoSet, ref SetupApiNative.SP_DEVINFO_DATA data, uint property)
    {
        byte[] bytes = GetPropertyBytes(deviceInfoSet, ref data, property);
        if (bytes.Length == 0)
            return new List<string>();

        string text = Encoding.Unicode.GetString(bytes);
        return text
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }

    private static byte[] GetPropertyBytes(IntPtr deviceInfoSet, ref SetupApiNative.SP_DEVINFO_DATA data, uint property)
    {
        int capacity = 512;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var buffer = new byte[capacity];
            bool ok = SetupApiNative.SetupDiGetDeviceRegistryPropertyW(
                deviceInfoSet,
                ref data,
                property,
                out _,
                buffer,
                (uint)buffer.Length,
                out uint required);
            if (ok)
            {
                int length = (int)Math.Min(required, (uint)buffer.Length);
                return length == buffer.Length ? buffer : buffer[..length];
            }

            int error = Marshal.GetLastWin32Error();
            if (error == SetupApiNative.ERROR_INSUFFICIENT_BUFFER && required > capacity)
            {
                capacity = (int)Math.Min(required, 65536);
                continue;
            }
            return Array.Empty<byte>();
        }
        return Array.Empty<byte>();
    }

    private static string ErrorText(int error)
    {
        if (error == 0)
            return string.Empty;
        try { return new System.ComponentModel.Win32Exception(error).Message; }
        catch { return string.Empty; }
    }

    private sealed record ServiceState(bool Present, bool IsUnitra, string? ImagePath);
}
