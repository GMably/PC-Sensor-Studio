using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Lit un composant de LibreHardwareMonitor sans qu'une panne n'arrête les autres, et écarte les valeurs qui n'en sont pas.
/// </summary>
/// <param name="access">Accès au pilote PawnIO.</param>
/// <param name="onFailure">Prévenu quand un composant devient illisible, une seule fois par panne.</param>
internal sealed partial class HardwareCapture(LowLevelAccess access, Action<string, Exception>? onFailure)
{
    private readonly HashSet<string> _failing = [];

    /// <summary>Ajoute à <paramref name="devices"/> le composant et ses sous-composants (les puces d'une carte mère).</summary>
    public void Capture(IHardware hardware, List<RawDevice> devices, string? parent = null)
    {
        if (hardware.HardwareType == HardwareType.Network && HiddenAdapter().IsMatch(hardware.Name))
        {
            return;
        }

        var name = parent is null ? hardware.Name : $"{parent} ({hardware.Name})";

        // Une lecture en échec laisse les capteurs en place, sans valeur.
        var readable = Try(name, hardware.Update);
        var disk = hardware as StorageDevice;
        var countersReadable = disk is null || disk.Storage.Smart?.SmartAttributes?.Count > 0;
        var sensors = new List<RawSensor>();
        foreach (var sensor in hardware.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
        {
            // LibreHardwareMonitor garde sinon 24 heures de valeurs par capteur en mémoire.
            sensor.ValuesTimeWindow = TimeSpan.Zero;
            sensors.Add(new RawSensor(
                sensor.SensorType,
                sensor.Index,
                sensor.Name,
                readable ? Clean(sensor.SensorType, sensor.Value, countersReadable) : double.NaN));
        }

        devices.Add(new RawDevice(
            StableId(hardware, disk),
            name,
            CategoryOf(hardware.HardwareType),
            hardware.HardwareType == HardwareType.Cpu ? TrustedCpu(sensors, access) : sensors));

        foreach (var child in hardware.SubHardware)
        {
            Capture(child, devices, hardware.Name);
        }
    }

    /// <summary>Exécute une lecture et signale son échec ; renvoie faux si elle a échoué.</summary>
    public bool Try(string component, Action action)
    {
        try
        {
            action();
            lock (_failing)
            {
                _failing.Remove(component);
            }

            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            bool isNew;
            lock (_failing)
            {
                isNew = _failing.Add(component);
            }

            if (isNew)
            {
                onFailure?.Invoke(component, ex);
            }

            return false;
        }
    }

    /// <summary>
    /// Écarte les valeurs que LibreHardwareMonitor invente quand une lecture échoue : une température de 0 °C (ou -273 °C pour une
    /// batterie), et le nombre d'heures ou de démarrages d'un disque dont l'état SMART est inaccessible.
    /// </summary>
    internal static double Clean(SensorType type, float? value, bool countersReadable = true) => value switch
    {
        null => double.NaN,
        0 or < -200 when type == SensorType.Temperature => double.NaN,
        _ when type == SensorType.Factor && !countersReadable => double.NaN,
        { } read => read,
    };

    /// <summary>
    /// Sans réponse du pilote, LibreHardwareMonitor calcule quand même des valeurs pour le processeur (0 °C, 0 W, 1,55 V) : seule
    /// son utilisation, fournie par Windows, est alors gardée.
    /// </summary>
    internal static List<RawSensor> TrustedCpu(List<RawSensor> sensors, LowLevelAccess access) =>
        access == LowLevelAccess.Available && sensors.Any(s => s.Type == SensorType.Temperature && double.IsFinite(s.Value))
            ? sensors
            : [.. sensors.Where(s => s.Type == SensorType.Load)];

    /// <summary>Windows peut renuméroter les disques à chaque démarrage : leur numéro de série les identifie mieux.</summary>
    private static string StableId(IHardware hardware, StorageDevice? disk) =>
        string.IsNullOrWhiteSpace(disk?.Storage.SerialNumber)
            ? hardware.Identifier.ToString()
            : $"/disk/{disk.Storage.Model}/{disk.Storage.SerialNumber.Trim()}";

    private static SensorCategory CategoryOf(HardwareType type) => type switch
    {
        HardwareType.Cpu => SensorCategory.Cpu,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => SensorCategory.Gpu,
        HardwareType.Memory => SensorCategory.Memory,
        HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController => SensorCategory.Motherboard,
        HardwareType.Storage => SensorCategory.Storage,
        HardwareType.Network => SensorCategory.Network,
        HardwareType.Battery => SensorCategory.Battery,
        _ => SensorCategory.Other,
    };

    /// <summary>
    /// Cartes internes de Windows (« Connexion au réseau local* 8 ») et filtres (« Ethernet-QoS Packet Scheduler-0000 »), qui
    /// répètent le débit d'une vraie carte.
    /// </summary>
    [GeneratedRegex(@"\*|-\d{4}$")]
    private static partial Regex HiddenAdapter();
}
