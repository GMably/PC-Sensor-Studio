using System.Diagnostics;
using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>Lit les capteurs du PC, sans logiciel tiers à ouvrir.</summary>
/// <remarks>
/// <para>Les disques sont lus à part et moins souvent : un disque en veille peut mettre plusieurs secondes à répondre.
/// Windows réserve leur lecture aux administrateurs ; sans ces droits, ils restent absents.</para>
/// <para>Prévu pour être appelé par un seul fil à la fois.</para>
/// </remarks>
public sealed class HardwareReader : IDisposable
{
    private static readonly TimeSpan DiskInterval = TimeSpan.FromSeconds(10);
    private static readonly string Version = typeof(Computer).Assembly.GetName().Version?.ToString(3) ?? string.Empty;

    private readonly Computer _computer = new();
    private readonly SnapshotBuilder _builder = new();
    private readonly HardwareCapture _capture;
    private Task<List<RawDevice>>? _diskRead;
    private List<RawDevice> _disks = [];
    private long _diskReadStarted;

    /// <param name="onFailure">
    /// Prévenu quand un composant devient illisible (une seule fois par panne), éventuellement depuis un autre fil.
    /// </param>
    public HardwareReader(Action<string, Exception>? onFailure = null)
    {
        LowLevel = PawnIoProbe.Check();
        _capture = new HardwareCapture(LowLevel, onFailure);
        _computer.Open();

        // Activés un par un après l'ouverture : l'échec d'un composant n'empêche pas de détecter les suivants.
        _capture.Try("Processeur", () => _computer.IsCpuEnabled = true);
        _capture.Try("Carte graphique", () => _computer.IsGpuEnabled = true);
        _capture.Try("Mémoire", () => _computer.IsMemoryEnabled = true);
        _capture.Try("Réseau", () => _computer.IsNetworkEnabled = true);
        _capture.Try("Batterie", () => _computer.IsBatteryEnabled = true);
        if (LowLevel == LowLevelAccess.Available)
        {
            _capture.Try("Carte mère", () => _computer.IsMotherboardEnabled = true);
        }
    }

    /// <summary>Accès aux capteurs du processeur et de la carte mère, constaté à l'ouverture.</summary>
    public LowLevelAccess LowLevel { get; }

    /// <summary>Lit tous les capteurs. Les disques apparaissent dès que leur première lecture est terminée.</summary>
    public SensorSnapshot Read()
    {
        var started = Stopwatch.GetTimestamp();
        RefreshDisks();

        var devices = new List<RawDevice>();
        foreach (var hardware in _computer.Hardware.Where(h => h.HardwareType != HardwareType.Storage))
        {
            _capture.Capture(hardware, devices);
        }

        devices.AddRange(_disks);
        return _builder.Build(devices, new SourceInfo("LibreHardwareMonitor", Version, null, DateTimeOffset.Now, Stopwatch.GetElapsedTime(started)));
    }

    public void Dispose()
    {
        // Un disque qui ne répond pas ne doit pas empêcher l'arrêt.
        if (_diskRead?.Wait(TimeSpan.FromSeconds(5)) != false)
        {
            _capture.Try("Fermeture", _computer.Close);
        }
    }

    private void RefreshDisks()
    {
        if (_diskRead is { IsCompleted: false })
        {
            return;
        }

        _disks = _diskRead?.Result ?? _disks;
        if (_diskRead is null || Stopwatch.GetElapsedTime(_diskReadStarted) >= DiskInterval)
        {
            _diskReadStarted = Stopwatch.GetTimestamp();
            var previous = _disks;
            _diskRead = Task.Run(() => ReadDisks(previous));
        }
    }

    /// <summary>Ne lève jamais d'exception : en cas d'échec, les dernières valeurs connues sont renvoyées.</summary>
    private List<RawDevice> ReadDisks(List<RawDevice> previous)
    {
        var devices = new List<RawDevice>();
        return _capture.Try("Disques", () =>
        {
            _computer.IsStorageEnabled = true;
            foreach (var disk in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Storage))
            {
                _capture.Capture(disk, devices);
            }
        }) ? devices : previous;
    }
}
