using System.Diagnostics;
using System.Reflection;
using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.Hardware;

/// <summary>Lit les capteurs du PC, sans autre logiciel et sans droits administrateur.</summary>
/// <remarks>
/// <para>Ce que Windows ne donne pas (température du processeur, carte mère, ventilateurs) vient du service facultatif
/// <see cref="DriverService"/>, si l'utilisateur l'a installé.</para>
/// <para>Les disques sont lus à part : l'un d'eux peut mettre plusieurs secondes à répondre. Leur température et leur santé le sont
/// moins souvent.</para>
/// <para>Prévu pour être appelé par un seul fil à la fois.</para>
/// </remarks>
public sealed class HardwareReader : IDisposable
{
    private static readonly TimeSpan DiskInterval = TimeSpan.FromSeconds(10);

    /// <summary>Version de LibreHardwareMonitor livrée avec l'application (« 0.9.6 »).</summary>
    public static string LibraryVersion { get; } = typeof(Computer).Assembly.GetName().Version?.ToString(3) ?? string.Empty;

    /// <summary>Page du projet LibreHardwareMonitor.</summary>
    public static Uri LibraryUrl { get; } = new("https://github.com/LibreHardwareMonitor/LibreHardwareMonitor");

    private readonly Computer _computer = new();
    private readonly ProcessorCounters _processor = new();
    private readonly SnapshotBuilder _builder = new();
    private readonly HardwareCapture _capture;
    private readonly SensorServiceClient _service;
    private Task<List<(int Number, RawDevice Device)>>? _diskRead;
    private List<(int Number, RawDevice Device)> _disks = [];
    private long _diskReadStarted;
    private Task<Dictionary<(int, string), RawSensor[]>>? _activityRead;
    private Dictionary<(int, string), byte[]> _diskCounters = [];

    /// <param name="onFailure">
    /// Prévenu quand un composant devient illisible (une seule fois par panne), éventuellement depuis un autre fil.
    /// </param>
    public HardwareReader(Action<string, Exception>? onFailure = null)
        : this(new SensorServiceClient(onFailure), onFailure)
    {
    }

    /// <param name="service">Service de lecture, que l'appelant active ou non.</param>
    /// <param name="onFailure">Prévenu quand un composant devient illisible.</param>
    internal HardwareReader(SensorServiceClient service, Action<string, Exception>? onFailure)
    {
        _service = service;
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

    /// <summary>Lit tous les capteurs. Les disques et le service apparaissent dès que leur première lecture est terminée.</summary>
    /// <param name="interval">Temps entre deux lectures.</param>
    public SensorSnapshot Read(TimeSpan interval)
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

        var virtualMemory = devices.FindIndex(d => d is { Category: SensorCategory.Memory, Name: "Virtual Memory" });
        if (virtualMemory >= 0)
        {
            devices[virtualMemory] = devices[virtualMemory] with { Sensors = [.. devices[virtualMemory].Sensors, .. PageFile.Read()] };
        }

        Merge(devices, _service.Read(interval));

        var activity = ReadDiskActivity();
        devices.AddRange(_disks.Select(d => d.Device with
        {
            Sensors = [.. d.Device.Sensors, .. activity.GetValueOrDefault((d.Number, d.Device.Id)) ?? DiskReader.Activity(null, null)],
        }));
        return _builder.Build(devices.OrderByDescending(Traffic), new SourceInfo(DateTimeOffset.Now, Stopwatch.GetElapsedTime(started)));
    }

    /// <summary>
    /// Ajoute ce que le service a lu : au même composant s'il est déjà là (le processeur garde sa température avec son utilisation), à la
    /// suite sinon.
    /// </summary>
    internal static void Merge(List<RawDevice> devices, IReadOnlyList<RawDevice> others)
    {
        foreach (var other in others)
        {
            var index = devices.FindIndex(d => d.Id == other.Id && d.Category == other.Category);
            if (index >= 0)
            {
                devices[index] = devices[index] with { Sensors = [.. devices[index].Sensors, .. other.Sensors] };
            }
            else
            {
                devices.Add(other);
            }
        }
    }

    public void Dispose()
    {
        // Un disque qui ne répond pas ne doit pas empêcher l'arrêt.
        Task.WaitAll([_diskRead ?? Task.CompletedTask, _activityRead ?? Task.CompletedTask], TimeSpan.FromSeconds(1));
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
                var disks = new List<(int, RawDevice)>();
                _capture.Try("Disques", () => disks = DiskReader.Read());
                return disks;
            });
        }
    }

    /// <summary>
    /// Activité mesurée depuis la lecture précédente, sans l'attendre. Si un disque la bloque, elle devient inconnue plutôt que figée.
    /// </summary>
    private Dictionary<(int, string), RawSensor[]> ReadDiskActivity()
    {
        if (_activityRead is { IsCompleted: false })
        {
            return [];
        }

        var latest = _activityRead?.Result ?? [];
        var numbers = _disks.ConvertAll(d => d.Number);
        _activityRead = Task.Run(() =>
        {
            var before = _diskCounters;
            _diskCounters = [];
            _capture.Try("Activité des disques", () => _diskCounters = DiskReader.ReadCounters(numbers));
            return _diskCounters.ToDictionary(d => d.Key, d => DiskReader.Activity(before.GetValueOrDefault(d.Key), d.Value));
        });
        return latest;
    }
}
