using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware.Driver;

/// <summary>Côté service : lit avec PawnIO les capteurs que Windows ne donne pas, et seulement ceux-là.</summary>
/// <remarks>Prévu pour être appelé par un seul fil à la fois. Lecture seule : aucun réglage de ventilateur n'est modifié.</remarks>
internal sealed class DriverReader(Action<string, Exception>? onFailure = null) : IDisposable
{
    private readonly HardwareCapture _capture = new(onFailure);
    private readonly HashSet<(string Device, int Index)> _spinning = [];
    private Computer? _computer;

    public ServiceAnswer Read()
    {
        // Sans pilote, LibreHardwareMonitor invente des valeurs (1,55 V, 0 W) : il n'est même pas ouvert.
        if (_computer is null && !PawnIoDriver.IsReady())
        {
            return new ServiceAnswer(ServiceAnswer.CurrentVersion, IsDriverReady: false, []);
        }

        var devices = new List<RawDevice>();
        foreach (var hardware in (_computer ??= Open()).Hardware)
        {
            switch (hardware.HardwareType)
            {
                case HardwareType.Cpu:
                    Add(hardware, hardware.Name, SensorCategory.Cpu, devices);
                    break;

                case HardwareType.Memory when hardware.Identifier.ToString().StartsWith("/memory/dimm/", StringComparison.Ordinal):
                    Add(hardware, hardware.Name, SensorCategory.Memory, devices);
                    break;

                case HardwareType.Motherboard:
                    _capture.Try(hardware.Name, hardware.Update);
                    foreach (var chip in hardware.SubHardware)
                    {
                        Add(chip, hardware.Name, SensorCategory.Motherboard, devices);
                    }

                    break;
            }
        }

        return new ServiceAnswer(ServiceAnswer.CurrentVersion, IsDriverReady: true, devices);
    }

    public void Dispose()
    {
        if (_computer is { } computer)
        {
            _capture.Try("Fermeture", computer.Close);
        }
    }

    /// <summary>Capteurs gardés, corrigés si besoin. NaN : illisible.</summary>
    /// <param name="category">Catégorie du composant.</param>
    /// <param name="device">Nom du composant (celui de la carte mère pour ses puces).</param>
    /// <param name="id">Identifiant du composant.</param>
    /// <param name="sensors">Capteurs tels que lus.</param>
    /// <param name="spinning">Ventilateurs déjà vus en train de tourner, complété au passage.</param>
    internal static List<RawSensor> Keep(SensorCategory category, string device, string id, IEnumerable<RawSensor> sensors, HashSet<(string Device, int Index)> spinning)
    {
        var all = sensors.ToList();
        spinning.UnionWith(all.Where(s => s is { Type: SensorType.Fan, Value: > 0 }).Select(s => (id, s.Index)));
        return [.. all.Where(IsUseful).Select(Correct)];

        bool IsUseful(RawSensor sensor) => category switch
        {
            SensorCategory.Cpu => IsUsefulForCpu(sensor),

            // Les autres « températures » d'une barrette sont ses limites, et ses délais ceux du catalogue, pas ceux réglés.
            SensorCategory.Memory => sensor is { Type: SensorType.Temperature, Index: 0 },
            _ => sensor.Type switch
            {
                // Prise vide : un ventilateur qui n'a jamais tourné n'est pas montré, ni sa commande.
                SensorType.Fan or SensorType.Control => spinning.Contains((id, sensor.Index)),
                SensorType.Voltage => !IsWrongVoltage(device, sensor.Name),
                SensorType.Temperature => true,
                _ => false,
            },
        };

        RawSensor Correct(RawSensor sensor) => sensor with
        {
            Value = sensor.Type switch
            {
                // Sonde non branchée : la puce annonce souvent une valeur impossible.
                SensorType.Temperature when sensor.Value is not (> 0 and < 125) => double.NaN,
                SensorType.Voltage when sensor.Value <= 0 => double.NaN,
                SensorType.Voltage when IsDoubledVoltage(device, sensor.Name) => sensor.Value / 2,
                _ => sensor.Value,
            },
        };
    }

    /// <summary>Windows donne déjà l'utilisation, la fréquence et la consommation du processeur et de ses cœurs.</summary>
    private static bool IsUsefulForCpu(RawSensor sensor) => sensor.Type switch
    {
        SensorType.Temperature => !sensor.Name.Contains("TjMax", StringComparison.Ordinal),

        // Tension demandée par cœur : LibreHardwareMonitor 0.9.6 la calcule comme sur les anciens Ryzen (0,43 V au lieu de 1,14 V).
        SensorType.Voltage => !sensor.Name.EndsWith("VID", StringComparison.Ordinal),
        SensorType.Current => true,
        SensorType.Clock => sensor.Name is "Fabric" or "Uncore" or "Memory",
        SensorType.Power => !sensor.Name.EndsWith("Package", StringComparison.Ordinal) && !sensor.Name.Contains('#'),
        _ => false,
    };

    // Relevé sur cette carte (BIOS 4.21), comparé à HWiNFO : LibreHardwareMonitor 0.9.6 donne le double de « Vcore » (2,19 V au lieu de
    // 1,10 V), et la moitié de « CPU Termination ». Ses autres tensions sont justes. À revérifier en changeant de version.
    private static bool IsDoubledVoltage(string device, string name) => device == "ASRock B850M Steel Legend WiFi" && name == "Vcore";

    private static bool IsWrongVoltage(string device, string name) => device == "ASRock B850M Steel Legend WiFi" && name == "CPU Termination";

    private Computer Open()
    {
        var computer = new Computer();
        computer.Open();
        _capture.Try("Processeur", () => computer.IsCpuEnabled = true);
        _capture.Try("Carte mère", () => computer.IsMotherboardEnabled = true);
        _capture.Try("Mémoire", () => computer.IsMemoryEnabled = true);
        return computer;
    }

    private void Add(IHardware hardware, string name, SensorCategory category, List<RawDevice> devices)
    {
        // Une lecture en échec laisse les capteurs en place, sans valeur.
        var readable = _capture.Try(hardware.Identifier.ToString(), hardware.Update);
        var sensors = new List<RawSensor>();
        foreach (var sensor in hardware.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
        {
            // LibreHardwareMonitor garde sinon 24 heures de valeurs par capteur en mémoire.
            sensor.ValuesTimeWindow = TimeSpan.Zero;
            sensors.Add(new RawSensor(sensor.SensorType, sensor.Index, sensor.Name, readable ? sensor.Value ?? double.NaN : double.NaN));
        }

        var id = hardware.Identifier.ToString();
        devices.Add(new RawDevice(id, name, category, Keep(category, name, id, sensors, _spinning)));
    }
}
