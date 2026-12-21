using System.Runtime.InteropServices;

namespace PcSensorStudio.App.Windowing;

/// <summary>Interfaces audio de Windows (Core Audio) utilisées par le widget de volume.</summary>
/// <remarks>
/// Reprises de <c>mmdeviceapi.h</c> et <c>endpointvolume.h</c> (SDK Windows 10.0.26100). L'ordre des méthodes est celui de
/// Windows : celles qui ne servent pas sont déclarées sans détail, pour garder leur place.
/// </remarks>
internal static class CoreAudio
{
    /// <summary>Sorties audio (EDataFlow.eRender).</summary>
    public const int Render = 0;

    /// <summary>Rôle de la sortie par défaut réglée par l'icône de volume de Windows (ERole.eConsole).</summary>
    public const int Console = 0;

    public const uint ClsCtxInprocServer = 1;

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    public class DeviceEnumerator;

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints();

        [PreserveSig]
        int GetDefaultAudioEndpoint(int flow, int role, out IDevice? device);

        [PreserveSig]
        int GetDevice();

        [PreserveSig]
        int RegisterEndpointNotificationCallback(IDeviceEvents events);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IDeviceEvents events);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDevice
    {
        [PreserveSig]
        int Activate(in Guid interfaceId, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object? instance);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IEndpointVolume
    {
        [PreserveSig]
        int RegisterControlChangeNotify(IVolumeEvents events);

        [PreserveSig]
        int UnregisterControlChangeNotify(IVolumeEvents events);

        [PreserveSig]
        int GetChannelCount();

        [PreserveSig]
        int SetMasterVolumeLevel();

        [PreserveSig]
        int SetMasterVolumeLevelScalar(float level, IntPtr eventContext);

        [PreserveSig]
        int GetMasterVolumeLevel();

        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float level);

        [PreserveSig]
        int SetChannelVolumeLevel();

        [PreserveSig]
        int SetChannelVolumeLevelScalar();

        [PreserveSig]
        int GetChannelVolumeLevel();

        [PreserveSig]
        int GetChannelVolumeLevelScalar();

        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, IntPtr eventContext);

        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
    }

    [ComImport]
    [Guid("657804FA-D6AD-4496-8A60-352752AF4F89")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IVolumeEvents
    {
        [PreserveSig]
        int OnNotify(IntPtr data);
    }

    [ComImport]
    [Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDeviceEvents
    {
        [PreserveSig]
        int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, uint state);

        [PreserveSig]
        int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string deviceId);

        [PreserveSig]
        int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string deviceId);

        [PreserveSig]
        int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? deviceId);

        [PreserveSig]
        int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, PropertyKey key);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey
    {
        public Guid FormatId;
        public uint PropertyId;
    }
}
