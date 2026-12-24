using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Lit un composant de LibreHardwareMonitor sans qu'une panne n'arrête les autres, et écarte les valeurs qui n'en sont pas.
/// </summary>
/// <param name="onFailure">Prévenu quand un composant devient illisible, une seule fois par panne.</param>
internal sealed partial class HardwareCapture(Action<string, Exception>? onFailure)
{
    private readonly HashSet<string> _failing = [];

    /// <summary>Ajoute le composant à <paramref name="devices"/>.</summary>
    public void Capture(IHardware hardware, List<RawDevice> devices)
    {
        if (hardware.HardwareType == HardwareType.Network && HiddenAdapter().IsMatch(hardware.Name))
        {
            return;
        }

        // Une lecture en échec laisse les capteurs en place, sans valeur.
        var readable = Try(hardware.Name, hardware.Update);
        var sensors = new List<RawSensor>();
        foreach (var sensor in hardware.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
        {
            // LibreHardwareMonitor garde sinon 24 heures de valeurs par capteur en mémoire.
            sensor.ValuesTimeWindow = TimeSpan.Zero;

            // Puissance en % de la limite : plus relevée (voir HardwareReader), sa première valeur resterait figée.
            var isFrozen = sensor is { SensorType: SensorType.Load, Name: "GPU Power" or "GPU Board Power" };
            if (!isFrozen && IsTrusted(hardware.HardwareType, sensor.SensorType))
            {
                sensors.Add(new RawSensor(sensor.SensorType, sensor.Index, sensor.Name, readable ? Clean(sensor.SensorType, sensor.Value) : double.NaN));
            }
        }

        devices.Add(new RawDevice(hardware.Identifier.ToString(), hardware.Name, CategoryOf(hardware.HardwareType), sensors));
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
    /// Écarte les températures que LibreHardwareMonitor invente quand une lecture échoue : 0 °C, ou -273 °C pour une batterie.
    /// </summary>
    internal static double Clean(SensorType type, float? value) => value switch
    {
        null => double.NaN,
        0 or < -200 when type == SensorType.Temperature => double.NaN,
        { } read => read,
    };

    /// <summary>
    /// LibreHardwareMonitor lit le processeur avec un pilote, que l'application n'installe pas. Sans lui, il calcule quand même des
    /// valeurs (0 °C, 0 W, 1,55 V) : seule l'utilisation, fournie par Windows, est gardée.
    /// </summary>
    internal static bool IsTrusted(HardwareType hardware, SensorType sensor) => hardware != HardwareType.Cpu || sensor == SensorType.Load;

    private static SensorCategory CategoryOf(HardwareType type) => type switch
    {
        HardwareType.Cpu => SensorCategory.Cpu,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => SensorCategory.Gpu,
        HardwareType.Memory => SensorCategory.Memory,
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
