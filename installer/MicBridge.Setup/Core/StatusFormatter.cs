using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicBridge.Setup.Core;

public static class StatusFormatter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string ToJson(DriverStatusSnapshot status)
    {
        var payload = new StatusJson
        {
            App = SetupConstants.AppName,
            Version = SetupConstants.Version,
            Installed = status.Installed,
            Conflict = status.Conflict,
            DevicePresent = status.DevicePresent,
            DeviceIsUnitra = status.DeviceIsUnitra,
            DeviceInstanceId = status.DeviceInstanceId,
            DeviceStarted = status.DeviceStarted,
            DeviceProblem = status.DeviceProblem,
            ServicePresent = status.ServicePresent,
            Endpoints = new EndpointsJson
            {
                UnitraSpeaker = status.Endpoints.UnitraSpeaker,
                UnitraMicrophone = status.Endpoints.UnitraMicrophone
            },
            UnitraOemInfs = status.UnitraOemInfs,
            RepairNeeded = status.RepairNeeded,
            ResourcesValid = status.ResourcesValid,
            SignatureValid = status.SignatureValid,
            VirtualCameraDllPresent = status.VirtualCamera.DllPresent,
            VirtualCameraDllPath = status.VirtualCamera.DllPath,
            VirtualCameraDllValid = status.VirtualCamera.DllValid,
            VirtualCameraComRegistered = status.VirtualCamera.ComRegistered,
            VirtualCameraClsid = status.VirtualCamera.Clsid,
            VirtualCameraStatus = status.VirtualCamera.Status.ToString(),
            VirtualCameraWarning = status.VirtualCamera.Warning,
            Package = new PackageJson
            {
                Name = status.PackageName,
                Version = status.PackageVersion,
                Signer = status.Signer,
                Hashes = new HashesJson
                {
                    Sys = SetupConstants.SysSha256,
                    Inf = SetupConstants.InfSha256,
                    Cat = SetupConstants.CatSha256
                }
            }
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    public static string ToText(DriverStatusSnapshot status)
    {
        string yesNo(bool value) => Loc.T(value ? "cli.status.yes" : "cli.status.no");
        string presentAbsent(bool value) => Loc.T(value ? "cli.status.present" : "cli.status.absent");
        string validInvalid(bool value) => Loc.T(value ? "cli.status.valid" : "cli.status.invalid");
        string signature = status.SignatureValid switch
        {
            true => validInvalid(true),
            false => validInvalid(false),
            null => "-"
        };

        var lines = new List<string>
        {
            Loc.Format("cli.status.header", SetupConstants.Version, SetupConstants.PackageVersion),
            Loc.Format("cli.status.installed", yesNo(status.Installed)),
            Loc.Format("cli.status.conflict", yesNo(status.Conflict)),
            Loc.Format("cli.status.device", status.DevicePresent
                ? (status.DeviceInstanceId ?? "present")
                : Loc.T("status.deviceNotFound")),
            Loc.Format("cli.status.endpoints", yesNo(status.Endpoints.UnitraSpeaker), yesNo(status.Endpoints.UnitraMicrophone)),
            Loc.Format("cli.status.service", presentAbsent(status.ServicePresent)),
            Loc.Format("cli.status.package", status.PackageName, status.PackageVersion, status.Signer),
            Loc.Format("cli.status.resources", validInvalid(status.ResourcesValid)),
            Loc.Format("cli.status.signature", signature),
            Loc.Format(
                "cli.status.camera",
                VirtualCameraClassifier.StatusText(status.VirtualCamera),
                status.VirtualCamera.DllPath)
        };

        if (status.UnitraOemInfs.Count > 0)
            lines.Add("Driver packages: " + string.Join(", ", status.UnitraOemInfs.Select(Path.GetFileName)));
        if (status.DeviceProblem != 0)
            lines.Add(Loc.Format("status.deviceProblem", status.DeviceProblem));

        return string.Join(Environment.NewLine, lines);
    }

    private sealed class StatusJson
    {
        public string App { get; set; } = "";
        public string Version { get; set; } = "";
        public bool Installed { get; set; }
        public bool Conflict { get; set; }
        public bool DevicePresent { get; set; }
        public bool DeviceIsUnitra { get; set; }
        public string? DeviceInstanceId { get; set; }
        public bool DeviceStarted { get; set; }
        public uint DeviceProblem { get; set; }
        public bool ServicePresent { get; set; }
        public EndpointsJson Endpoints { get; set; } = new();
        public IReadOnlyList<string> UnitraOemInfs { get; set; } = Array.Empty<string>();
        public bool RepairNeeded { get; set; }
        public bool ResourcesValid { get; set; }
        public bool? SignatureValid { get; set; }
        public bool VirtualCameraDllPresent { get; set; }
        public string VirtualCameraDllPath { get; set; } = "";
        public bool VirtualCameraDllValid { get; set; }
        public bool VirtualCameraComRegistered { get; set; }
        public string VirtualCameraClsid { get; set; } = "";
        public string VirtualCameraStatus { get; set; } = "";
        public string? VirtualCameraWarning { get; set; }
        public PackageJson Package { get; set; } = new();
    }

    private sealed class EndpointsJson
    {
        public bool UnitraSpeaker { get; set; }
        public bool UnitraMicrophone { get; set; }
    }

    private sealed class PackageJson
    {
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Signer { get; set; } = "";
        public HashesJson Hashes { get; set; } = new();
    }

    private sealed class HashesJson
    {
        public string Sys { get; set; } = "";
        public string Inf { get; set; } = "";
        public string Cat { get; set; } = "";
    }
}
