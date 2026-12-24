using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32.SafeHandles;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Température, santé et activité des disques, demandées à Windows sans droits administrateur (le disque est ouvert sans accès à
/// son contenu).
/// </summary>
internal static partial class DiskReader
{
    private const int MaximumDisks = 32;
    private const double Gigabyte = 1 << 30;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint QueryProperty = 0x2D1400;
    private const int DeviceProperty = 0;
    private const int TemperatureProperty = 52;
    private const int ProtocolProperty = 50;
    private const uint Performance = 0x70020;
    private const int PerformanceLength = 88;

    /// <summary>Température et santé : c'est le disque qui répond, parfois après plusieurs secondes.</summary>
    public static List<(int Number, RawDevice Device)> Read() => ForEach(Enumerable.Range(0, MaximumDisks), (disk, number, description) =>
    {
        // Un disque en veille n'est pas réveillé pour répondre.
        var isAwake = !GetDevicePowerState(disk, out var isOn) || isOn;
        var health = isAwake ? Query(disk, HealthRequest()) : null;
        var temperatures = Temperatures(isAwake ? Query(disk, Property(TemperatureProperty)) : null);

        // Windows refuse la température de certains SSD NVMe (erreur 1117), alors que leur journal de santé la donne.
        return Describe(description, number, [.. double.IsNaN(temperatures[0].Value) ? LogTemperatures(health) : temperatures, .. Health(health)]);
    });

    /// <summary>Compteurs d'activité tenus par Windows pour les disques déjà trouvés : le disque lui-même n'est pas interrogé.</summary>
    public static Dictionary<(int Number, string Id), byte[]> ReadCounters(IEnumerable<int> numbers) => ForEach(numbers, (disk, number, description) =>
        (Id: Describe(description, number, []).Id, Counters: Ask(disk, Performance, [], PerformanceLength)))
        .Where(d => d.Item.Counters is { Length: PerformanceLength })
        .ToDictionary(d => (d.Number, d.Item.Id), d => d.Item.Counters!);

    /// <summary>Activité entre deux relevés des compteurs. NaN tant qu'il n'y en a pas deux.</summary>
    internal static RawSensor[] Activity(ReadOnlySpan<byte> before, ReadOnlySpan<byte> now)
    {
        // Compteurs remis à zéro (disque rebranché) : l'écart ne veut rien dire.
        var elapsed = Difference(before, now, 56);
        var isKnown = elapsed > 0 && Difference(before, now, 0) >= 0 && Difference(before, now, 8) >= 0;
        var ticks = isKnown ? elapsed : double.NaN;
        return
        [
            // Plusieurs demandes à la fois : leurs durées s'additionnent et peuvent dépasser le temps écoulé.
            new(SensorType.Load, 0, "Read Activity", Math.Clamp(Difference(before, now, 16) / ticks * 100, 0, 100)),
            new(SensorType.Load, 1, "Write Activity", Math.Clamp(Difference(before, now, 24) / ticks * 100, 0, 100)),
            new(SensorType.Load, 2, "Total Activity", Math.Clamp(100 - (Difference(before, now, 32) / ticks * 100), 0, 100)),
            new(SensorType.Throughput, 0, "Read Rate", Difference(before, now, 0) / ticks * TimeSpan.TicksPerSecond),
            new(SensorType.Throughput, 1, "Write Rate", Difference(before, now, 8) / ticks * TimeSpan.TicksPerSecond),
            new(SensorType.Data, 0, "Read Total", now.Length < PerformanceLength ? double.NaN : Counter(now, 0) / Gigabyte),
            new(SensorType.Data, 1, "Write Total", now.Length < PerformanceLength ? double.NaN : Counter(now, 8) / Gigabyte),
        ];
    }

    /// <summary>
    /// Journal de santé d'un SSD NVMe (page 2 de la norme NVMe). Les autres disques le réservent aux administrateurs : NaN.
    /// </summary>
    internal static RawSensor[] Health(ReadOnlySpan<byte> answer)
    {
        var log = HealthLog(answer);
        var isRead = log.Length > 0;
        return
        [
            new(SensorType.Level, 0, "Drive Remaining Life", isRead ? Math.Max(0, 100 - log[5]) : double.NaN),
            new(SensorType.Level, 1, "Drive Available Spare", isRead ? log[3] : double.NaN),
            new(SensorType.Factor, 0, "Drive Warning", isRead ? Math.Sign(log[0]) : double.NaN),

            // La norme compte par lots de 1 000 blocs de 512 octets.
            new(SensorType.Data, 2, "Total Host Writes", isRead ? BinaryPrimitives.ReadUInt64LittleEndian(log[48..]) * 512000.0 / Gigabyte : double.NaN),
            new(SensorType.Data, 3, "Total Host Reads", isRead ? BinaryPrimitives.ReadUInt64LittleEndian(log[32..]) * 512000.0 / Gigabyte : double.NaN),
        ];
    }

    /// <summary>
    /// Températures du journal de santé d'un SSD NVMe, avec les mêmes noms et numéros que <see cref="Temperatures"/> : les widgets
    /// gardent leurs capteurs quelle que soit la provenance.
    /// </summary>
    internal static List<RawSensor> LogTemperatures(ReadOnlySpan<byte> answer)
    {
        const int Chips = 8;
        var log = HealthLog(answer);
        var temperatures = new List<RawSensor> { new(SensorType.Temperature, 0, "Drive Temperature", log.Length > 0 ? Celsius(log[1..]) : double.NaN) };
        for (var index = 1; index <= Chips && log.Length > 0; index++)
        {
            // Zéro : le SSD n'a pas cette puce.
            var celsius = Celsius(log[(198 + (2 * index))..]);
            if (!double.IsNaN(celsius))
            {
                temperatures.Add(new RawSensor(SensorType.Temperature, index, $"Drive Temperature {index + 1}", celsius));
            }
        }

        return temperatures;

        // La norme compte en kelvins.
        static double Celsius(ReadOnlySpan<byte> field) => BinaryPrimitives.ReadUInt16LittleEndian(field) is var kelvin and not 0
            ? HardwareCapture.Clean(SensorType.Temperature, kelvin - 273)
            : double.NaN;
    }

    /// <summary>Journal de santé contenu dans la réponse d'un disque ; vide s'il n'y en a pas.</summary>
    private static ReadOnlySpan<byte> HealthLog(ReadOnlySpan<byte> answer)
    {
        const int Header = 8;
        const int LogLength = 512;
        if (answer.Length < Header + 24
            || BinaryPrimitives.ReadUInt32LittleEndian(answer[(Header + 16)..]) is var offset && offset > answer.Length - Header - LogLength)
        {
            return [];
        }

        // Sans température, le journal est vide : le disque a accepté la demande sans y répondre.
        var log = answer.Slice(Header + (int)offset, LogLength);
        return BinaryPrimitives.ReadUInt16LittleEndian(log[1..]) != 0 ? log : [];
    }

    /// <summary>Windows peut renuméroter les disques à chaque démarrage : leur numéro de série les identifie mieux.</summary>
    internal static RawDevice Describe(ReadOnlySpan<byte> description, int number, RawSensor[] sensors)
    {
        var name = $"{Text(description, 12)} {Text(description, 16)}".Trim();
        var serial = Text(description, 24);
        return new RawDevice(
            serial.Length == 0 ? $"/disk/{number}" : $"/disk/{name}/{serial}",
            name.Length == 0 ? $"Disk {number}" : name,
            SensorCategory.Storage,
            sensors);
    }

    /// <summary>La première température annoncée est celle de l'ensemble, les suivantes celles des puces du disque.</summary>
    internal static List<RawSensor> Temperatures(ReadOnlySpan<byte> answer)
    {
        const int First = 24;
        const int Length = 16;
        var temperatures = new List<RawSensor> { new(SensorType.Temperature, 0, "Drive Temperature", double.NaN) };
        var count = answer.Length < First ? 0 : BinaryPrimitives.ReadUInt16LittleEndian(answer[12..]);
        for (var i = 0; i < count && answer.Length >= First + (i * Length) + 4; i++)
        {
            var entry = answer[(First + (i * Length))..];
            var index = BinaryPrimitives.ReadUInt16LittleEndian(entry);
            var celsius = BinaryPrimitives.ReadInt16LittleEndian(entry[2..]);
            var value = celsius == short.MinValue ? double.NaN : HardwareCapture.Clean(SensorType.Temperature, celsius);
            if (i == 0)
            {
                temperatures[0] = temperatures[0] with { Value = value };
            }
            else if (temperatures.TrueForAll(t => t.Index != index))
            {
                temperatures.Add(new RawSensor(SensorType.Temperature, index, $"Drive Temperature {index + 1}", value));
            }
        }

        return temperatures;
    }

    private static long Counter(ReadOnlySpan<byte> counters, int field) => BinaryPrimitives.ReadInt64LittleEndian(counters[field..]);

    private static double Difference(ReadOnlySpan<byte> before, ReadOnlySpan<byte> now, int field) =>
        before.Length < PerformanceLength || now.Length < PerformanceLength ? double.NaN : Counter(now, field) - Counter(before, field);

    private static List<(int Number, T Item)> ForEach<T>(IEnumerable<int> numbers, Func<SafeFileHandle, int, byte[], T> read)
    {
        var items = new List<(int, T)>();
        foreach (var number in numbers)
        {
            using var disk = CreateFile($@"\\.\PhysicalDrive{number}", 0, ShareReadWrite, 0, OpenExisting, 0, 0);
            if (!disk.IsInvalid && Query(disk, Property(DeviceProperty)) is { } description)
            {
                items.Add((number, read(disk, number, description)));
            }
        }

        return items;
    }

    /// <summary>Texte dont la position est donnée à <paramref name="field"/> (0 : absent).</summary>
    private static string Text(ReadOnlySpan<byte> description, int field)
    {
        var start = description.Length >= field + 4 ? BinaryPrimitives.ReadUInt32LittleEndian(description[field..]) : 0;
        if (start == 0 || start >= description.Length)
        {
            return string.Empty;
        }

        var text = description[(int)start..];
        var end = text.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? text : text[..end]).Trim();
    }

    private static byte[] Property(int property)
    {
        var request = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(request, property);
        return request;
    }

    /// <summary>STORAGE_PROPERTY_QUERY suivi de STORAGE_PROTOCOL_SPECIFIC_DATA, comme dans la documentation de Microsoft.</summary>
    private static byte[] HealthRequest()
    {
        var request = new byte[48];
        ReadOnlySpan<(int Position, int Value)> fields =
        [
            (0, ProtocolProperty),
            (8, 3), // NVMe
            (12, 2), // journal
            (16, 2), // santé
            (24, 40), // position de la réponse
            (28, 512), // longueur de la réponse
        ];
        foreach (var (position, value) in fields)
        {
            BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(position), value);
        }

        return request;
    }

    private static byte[]? Query(SafeFileHandle disk, byte[] request) => Ask(disk, QueryProperty, request, 1024);

    private static byte[]? Ask(SafeFileHandle disk, uint code, byte[] request, int maximumLength)
    {
        var answer = new byte[maximumLength];
        return DeviceIoControl(disk, code, request, request.Length, answer, answer.Length, out var length, 0) ? answer[..length] : null;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputLength, [Out] byte[] output, int outputLength, out int length, nint overlapped);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDevicePowerState(SafeFileHandle device, [MarshalAs(UnmanagedType.Bool)] out bool isOn);
}
