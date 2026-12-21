namespace MicBridge.Core.Video;

/// <summary>Состояние строки «Виртуальная камера» в панели.</summary>
public enum VirtualCameraPanelState
{
    Waiting,
    Streaming,
    SetupRequired,
    Unsupported,
    CameraUnavailable,
}

public static class VirtualCameraUiStateResolver
{
    public static VirtualCameraPanelState Resolve(
        VirtualCameraHostState? hostState,
        bool phoneConnected,
        bool publisherAvailable,
        bool videoActive)
    {
        if (!phoneConnected)
            return VirtualCameraPanelState.Waiting;
        if (hostState == VirtualCameraHostState.NeedsSetup)
            return VirtualCameraPanelState.SetupRequired;
        if (hostState == VirtualCameraHostState.Unsupported)
            return VirtualCameraPanelState.Unsupported;
        if (!publisherAvailable)
            return VirtualCameraPanelState.CameraUnavailable;
        if (videoActive)
            return VirtualCameraPanelState.Streaming;
        return VirtualCameraPanelState.Waiting;
    }
}
