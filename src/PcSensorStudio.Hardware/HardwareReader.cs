using System.Diagnostics;
using System.Reflection;
using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>Lit les capteurs du PC, sans autre logiciel, sans pilote à installer et sans droits administrateur.</summary>
/// <remarks>
/// <para>Les disques sont lus à part et moins souvent : l'un d'eux peut mettre plusieurs secondes à répondre.</para>
/// <para>Prévu pour être appelé par un seul fil à la fois.</para>
/// </remarks>
public sealed class HardwareReader : IDisposable
{
    private static readonly TimeSpan DiskInterval = TimeSpan.FromSeconds(10);

    private readonly Computer _computer = new();
    private readonly ProcessorCounters _processor = new();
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
        _capture = new HardwareCapture(onFailure);
        _computer.Open();

        // Activés un par un après l'ouverture : l'échec d'un composant n'empêche pas de détecter les suivants.
        _capture.Try("Processeur", () => _computer.IsCpuEnabled = true);
        _capture.Try("Carte graphique", () => _computer.IsGpuEnabled = true);
        _capture.Try("Mémoire", () => _computer.IsMemoryEnabled = true);
        _capture.Try("Réseau", () => _computer.IsNetworkEnabled = true);
        _capture.Try("Batterie", () => _computer.IsBatteryEnabled = true);

        // Demander aux cartes NVIDIA leur puissance en % de la limite prend plus de la moitié du temps processeur de toute la
        // lecture (28 ms sur 50), alors que les watts viennent d'ailleurs. LibreHardwareMonitor n'a pas de réglage pour s'en passer ;
        // si ce champ change de nom, la lecture marche toujours, en coûtant plus cher.
        foreach (var gpu in _computer.Hardware.Where(h => h.HardwareType == HardwareType.GpuNvidia))
        {
            gpu.GetType().GetField("_powers", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(gpu, null);
        }
    }

    /// <summary>Lit tous les capteurs. Les disques apparaissent dès que leur première lecture est terminée.</summary>
    public SensorSnapshot Read()
    {
        var started = Stopwatch.GetTimestamp();
        RefreshDisks();

        var devices = new List<RawDevice>();
        foreach (var hardware in _computer.Hardware)
        {
            _capture.Capture(hardware, devices);
        }

        var cpu = devices.FindIndex(d => d.Category == SensorCategory.Cpu);
        if (cpu >= 0)
        {
            devices[cpu] = devices[cpu] with { Sensors = [.. devices[cpu].Sensors, .. _processor.Read()] };
        }

        devices.AddRange(_disks);
        return _builder.Build(devices.OrderByDescending(Traffic), new SourceInfo(DateTimeOffset.Now, Stopwatch.GetElapsedTime(started)));
    }

    public void Dispose()
    {
        // Un disque qui ne répond pas ne doit pas empêcher l'arrêt.
        _diskRead?.Wait(TimeSpan.FromSeconds(1));
        _processor.Dispose();
        _capture.Try("Fermeture", _computer.Close);
    }

    /// <summary>Les cartes réseau passent en dernier, la plus utilisée d'abord : c'est elle qu'un nouveau widget choisit.</summary>
    private static double Traffic(RawDevice device) => device.Category != SensorCategory.Network
        ? double.PositiveInfinity
        : device.Sensors.Where(s => s.Type == SensorType.Data && double.IsFinite(s.Value)).Sum(s => s.Value);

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
            _diskRead = Task.Run(() =>
            {
                var disks = new List<RawDevice>();
                _capture.Try("Disques", () => disks = DiskReader.Read());
                return disks;
            });
        }
    }
}
