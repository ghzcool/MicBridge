using NAudio.CoreAudioApi;

namespace MicBridge.Setup.Core;

public static class AudioEndpointProbe
{
    public static EndpointProbe Query()
    {
        bool speaker = false;
        bool microphone = false;

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var renderDevices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (MMDevice device in renderDevices)
            {
                try
                {
                    if (EndpointMatcher.IsUnitraSpeaker(device.FriendlyName))
                        speaker = true;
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

            var captureDevices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
            foreach (MMDevice device in captureDevices)
            {
                try
                {
                    if (EndpointMatcher.IsUnitraMicrophone(device.FriendlyName))
                        microphone = true;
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
            SetupLog.Warn("Audio endpoint enumeration failed: " + ex.Message);
        }

        return new EndpointProbe(speaker, microphone);
    }
}
