using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Transforme les valeurs lues en <see cref="SensorSnapshot"/> : clés stables, unités de l'application, minimum, maximum et
/// moyenne depuis le démarrage.
/// </summary>
/// <remarks>
/// Un capteur jamais lu reste absent ; un capteur qui devient illisible garde sa place avec la valeur NaN, affichée « — ».
/// </remarks>
internal sealed class SnapshotBuilder
{
    private readonly Dictionary<(string Device, SensorType Type, int Index, string Name), Statistics> _statistics = [];
    private SensorDevice[] _devices = [];
    private (ReadingKey Key, string Label)[] _layout = [];
    private long _layoutVersion;

    public SensorSnapshot Build(IEnumerable<RawDevice> rawDevices, SourceInfo source)
    {
        var devices = new List<SensorDevice>();
        var readings = new List<SensorReading>();
        var ids = new HashSet<string>();
        foreach (var found in rawDevices)
        {
            // Deux boîtiers USB identiques annoncent parfois le même numéro de série.
            var raw = found;
            while (!ids.Add(raw.Id))
            {
                raw = raw with { Id = raw.Id + "#" };
            }

            var key = KeyOf(raw);
            var first = readings.Count;
            foreach (var sensor in raw.Sensors)
            {
                if (Read(raw, key, sensor, devices.Count) is { } reading)
                {
                    readings.Add(reading);
                }
            }

            if (readings.Count > first)
            {
                devices.Add(new SensorDevice(devices.Count, key, raw.Name, raw.Name, raw.Category));
            }
        }

        var layout = readings.Select(r => (r.Key, r.Label)).ToArray();
        if (!layout.AsSpan().SequenceEqual(_layout) || !devices.SequenceEqual(_devices))
        {
            _layoutVersion++;
            _layout = layout;
            _devices = [.. devices];
        }

        return new SensorSnapshot(devices, readings, _layoutVersion, source);
    }

    /// <summary>
    /// SHA-256 plutôt que <see cref="string.GetHashCode()"/>, qui change à chaque lancement : la clé est enregistrée dans les
    /// widgets et les profils.
    /// </summary>
    internal static DeviceKey KeyOf(RawDevice device)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(device.Id));
        return new DeviceKey(BinaryPrimitives.ReadUInt32LittleEndian(hash), BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(4)));
    }

    /// <remarks>
    /// Le nom fait partie de la clé, car LibreHardwareMonitor donne parfois le même numéro à deux capteurs (« GPU Bus » et
    /// « GPU Memory » d'une carte NVIDIA). Sauf pour une batterie : ses capteurs changent de nom entre la charge et la décharge.
    /// </remarks>
    internal static ReadingKey KeyOf(DeviceKey device, SensorCategory category, RawSensor sensor)
    {
        var id = $"{sensor.Type}/{sensor.Index}" + (category == SensorCategory.Battery ? string.Empty : "/" + sensor.Name);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(id));
        return new ReadingKey(device.SensorId, device.SensorInstance, BinaryPrimitives.ReadUInt32LittleEndian(hash));
    }

    /// <summary>Nature, unité attendue par l'application et facteur de conversion.</summary>
    internal static (SensorReadingType Type, string Unit, double Factor) Describe(SensorType type) => type switch
    {
        SensorType.Voltage => (SensorReadingType.Voltage, "V", 1),
        SensorType.Current => (SensorReadingType.Current, "A", 1),
        SensorType.Power => (SensorReadingType.Power, "W", 1),
        SensorType.Clock => (SensorReadingType.Clock, "MHz", 1),
        SensorType.Frequency => (SensorReadingType.Clock, "Hz", 1),
        SensorType.Temperature => (SensorReadingType.Temperature, "°C", 1),
        SensorType.Fan => (SensorReadingType.Fan, "RPM", 1),
        SensorType.Load or SensorType.Control or SensorType.Level => (SensorReadingType.Usage, "%", 1),
        SensorType.Data => (SensorReadingType.Other, "GB", 1),
        SensorType.SmallData => (SensorReadingType.Other, "MB", 1),
        SensorType.Throughput => (SensorReadingType.Other, "KB/s", 1 / 1024.0),
        SensorType.TimeSpan => (SensorReadingType.Other, "s", 1),
        SensorType.Timing => (SensorReadingType.Other, "ns", 1),
        SensorType.Energy => (SensorReadingType.Other, "mWh", 1),
        SensorType.Flow => (SensorReadingType.Other, "L/h", 1),
        SensorType.Noise => (SensorReadingType.Other, "dBA", 1),
        SensorType.Conductivity => (SensorReadingType.Other, "µS/cm", 1),
        SensorType.Humidity => (SensorReadingType.Other, "%", 1),
        _ => (SensorReadingType.Other, string.Empty, 1),
    };

    private SensorReading? Read(RawDevice device, DeviceKey deviceKey, RawSensor sensor, int deviceIndex)
    {
        var id = (device.Id, sensor.Type, sensor.Index, sensor.Name);
        if (!_statistics.TryGetValue(id, out var statistics))
        {
            _statistics[id] = statistics = new Statistics(KeyOf(deviceKey, device.Category, sensor));
        }

        var (type, unit, factor) = Describe(sensor.Type);
        var value = sensor.Value * factor;
        statistics.Add(value);
        return statistics.Count == 0 ? null : new SensorReading(
            statistics.Key,
            deviceIndex,
            type,
            sensor.Name,
            sensor.Name,
            unit,
            SensorCategorizer.CategorizeReading(device.Category, type, sensor.Name),
            value,
            statistics.Minimum,
            statistics.Maximum,
            statistics.Sum / statistics.Count);
    }

    private sealed class Statistics(ReadingKey key)
    {
        public ReadingKey Key { get; } = key;

        public long Count { get; private set; }

        public double Sum { get; private set; }

        public double Minimum { get; private set; } = double.PositiveInfinity;

        public double Maximum { get; private set; } = double.NegativeInfinity;

        public void Add(double value)
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            Count++;
            Sum += value;
            Minimum = Math.Min(Minimum, value);
            Maximum = Math.Max(Maximum, value);
        }
    }
}
