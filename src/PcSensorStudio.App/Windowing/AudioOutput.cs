using System.Runtime.InteropServices;

namespace PcSensorStudio.App.Windowing;

/// <summary>Sortie audio dont on lit et règle le volume.</summary>
internal interface IAudioOutput : IDisposable
{
    /// <summary>Le volume ou la sortie par défaut a changé (déclenché sur un fil de Windows).</summary>
    event EventHandler? Changed;

    /// <summary>Lit le volume (0 à 1) et la coupure du son. Faux : aucune sortie audio.</summary>
    bool TryRead(out double level, out bool isMuted);

    void SetLevel(double level);

    void SetMuted(bool isMuted);
}

/// <summary>
/// Sortie audio par défaut de Windows. Elle est suivie quand elle change (casque branché, autre sortie choisie).
/// </summary>
/// <remarks>
/// Toutes les méthodes sont appelées depuis le fil de l'interface. Windows prévient depuis ses propres fils : ces appels ne
/// font que noter le changement, la lecture se fait ensuite sur le fil de l'interface.
/// </remarks>
internal sealed class AudioOutput : IAudioOutput, CoreAudio.IVolumeEvents, CoreAudio.IDeviceEvents
{
    private CoreAudio.IDeviceEnumerator? _devices;
    private CoreAudio.IEndpointVolume? _volume;
    private volatile bool _deviceChanged;

    public event EventHandler? Changed;

    public bool TryRead(out double level, out bool isMuted)
    {
        // Second essai : la sortie connue a pu disparaître sans prévenir (mise en veille, pilote redémarré).
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (Open() is { } volume
                && volume.GetMasterVolumeLevelScalar(out var scalar) >= 0
                && volume.GetMute(out isMuted) >= 0)
            {
                level = scalar;
                return true;
            }

            CloseVolume();
        }

        (level, isMuted) = (0, false);
        return false;
    }

    public void SetLevel(double level) => Open()?.SetMasterVolumeLevelScalar((float)level, IntPtr.Zero);

    public void SetMuted(bool isMuted) => Open()?.SetMute(isMuted, IntPtr.Zero);

    public void Dispose()
    {
        Changed = null;
        CloseVolume();
        if (_devices is { } devices)
        {
            _devices = null;
            devices.UnregisterEndpointNotificationCallback(this);
            Marshal.ReleaseComObject(devices);
        }
    }

    int CoreAudio.IVolumeEvents.OnNotify(IntPtr data)
    {
        Changed?.Invoke(this, EventArgs.Empty);
        return 0;
    }

    int CoreAudio.IDeviceEvents.OnDefaultDeviceChanged(int flow, int role, string? deviceId)
    {
        if (flow == CoreAudio.Render && role == CoreAudio.Console)
        {
            _deviceChanged = true;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return 0;
    }

    int CoreAudio.IDeviceEvents.OnDeviceStateChanged(string deviceId, uint state) => 0;

    int CoreAudio.IDeviceEvents.OnDeviceAdded(string deviceId) => 0;

    int CoreAudio.IDeviceEvents.OnDeviceRemoved(string deviceId) => 0;

    int CoreAudio.IDeviceEvents.OnPropertyValueChanged(string deviceId, CoreAudio.PropertyKey key) => 0;

    private CoreAudio.IEndpointVolume? Open()
    {
        if (_deviceChanged)
        {
            _deviceChanged = false;
            CloseVolume();
        }

        if (_volume is not null)
        {
            return _volume;
        }

        try
        {
            if (_devices is null)
            {
                _devices = (CoreAudio.IDeviceEnumerator)new CoreAudio.DeviceEnumerator();
                _devices.RegisterEndpointNotificationCallback(this);
            }

            if (_devices.GetDefaultAudioEndpoint(CoreAudio.Render, CoreAudio.Console, out var device) < 0 || device is null)
            {
                return null;
            }

            var result = device.Activate(typeof(CoreAudio.IEndpointVolume).GUID, CoreAudio.ClsCtxInprocServer, IntPtr.Zero, out var instance);
            Marshal.ReleaseComObject(device);
            if (result < 0 || instance is not CoreAudio.IEndpointVolume volume)
            {
                return null;
            }

            volume.RegisterControlChangeNotify(this);
            _volume = volume;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            // Service audio de Windows arrêté ou absent : le widget l'indique, et réessaie au prochain survol.
            return null;
        }

        return _volume;
    }

    private void CloseVolume()
    {
        if (_volume is { } volume)
        {
            _volume = null;
            volume.UnregisterControlChangeNotify(this);
            Marshal.ReleaseComObject(volume);
        }
    }
}
