using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Consommation, fréquence et rendement du processeur et de ses cœurs, d'après les compteurs de performances de Windows : ni pilote ni droits administrateur.
/// Un compteur absent sur ce PC donne NaN.
/// </summary>
internal sealed partial class ProcessorCounters : IDisposable
{
    private const uint FormatDouble = 0x200;
    private const int MoreData = unchecked((int)0x800007D2);
    private const uint NewData = 1;

    private readonly IntPtr _query;
    private readonly IntPtr _power;
    private readonly IntPtr _clock;
    private readonly IntPtr _utility;
    private readonly IntPtr _performance;

    public ProcessorCounters()
    {
        if (PdhOpenQuery(null, 0, out _query) != 0)
        {
            return;
        }

        // Noms anglais : ils marchent dans toutes les langues de Windows.
        _power = Add(@"\Energy Meter(*)\Power");
        _clock = Add(@"\Processor Information(*)\Actual Frequency");
        _utility = Add(@"\Processor Information(_Total)\% Processor Utility");
        _performance = Add(@"\Processor Information(_Total)\% Processor Performance");

        // Ces compteurs mesurent entre deux relevés : celui-ci est le premier.
        _ = PdhCollectQueryData(_query);
    }

    public IEnumerable<RawSensor> Read()
    {
        var isRead = _query != 0 && PdhCollectQueryData(_query) == 0;
        return Describe(
            isRead ? Values(_power) : [],
            isRead ? Values(_clock) : [],
            isRead ? Values(_utility) : [],
            isRead ? Values(_performance) : []);
    }

    /// <param name="power">Milliwatts, par zone (« RAPL_Package0_PKG », « RAPL_Package0_Core0_CORE »).</param>
    /// <param name="clock">Fréquence hors repos, par processeur logique (« 0,11 ») et en moyenne (« _Total »).</param>
    /// <param name="utility">Travail fourni, en % de la fréquence nominale, repos compris.</param>
    /// <param name="performance">Vitesse, en % de la fréquence nominale, hors repos.</param>
    internal static List<RawSensor> Describe(
        Dictionary<string, double> power, Dictionary<string, double> clock, Dictionary<string, double> utility, Dictionary<string, double> performance)
    {
        const string Total = "_Total";
        var averageClock = clock.GetValueOrDefault(Total, double.NaN);
        var totalUtility = utility.GetValueOrDefault(Total, double.NaN);
        List<RawSensor> sensors =
        [
            new(SensorType.Power, 0, "CPU Package", power.GetValueOrDefault("RAPL_Package0_PKG", double.NaN) / 1000),
            new(SensorType.Clock, 0, "CPU Clock", averageClock),

            // Le rapport des deux pourcentages est la part du temps passée à travailler.
            new(SensorType.Clock, 0, "Average Effective Clock", averageClock * totalUtility / performance.GetValueOrDefault(Total, double.NaN)),
            new(SensorType.Load, 0, "Total CPU Utility", totalUtility),
        ];

        var threads = clock.Keys
            .Select(name => (Name: name, Match: LogicalProcessor().Match(name)))
            .Where(t => t.Match.Success)
            .OrderBy(t => Number(t.Match.Groups[1]))
            .ThenBy(t => Number(t.Match.Groups[2]));
        sensors.AddRange(threads.Select((t, i) => new RawSensor(SensorType.Clock, i + 1, $"CPU Thread #{i + 1} Clock", clock[t.Name])));

        var cores = power.Keys.Select(name => (Name: name, Match: Core().Match(name))).Where(c => c.Match.Success).OrderBy(c => Number(c.Match.Groups[1]));
        sensors.AddRange(cores.Select(c => new RawSensor(SensorType.Power, Number(c.Match.Groups[1]) + 1, $"Core {Number(c.Match.Groups[1])} Power", power[c.Name] / 1000)));
        return sensors;
    }

    public void Dispose()
    {
        if (_query != 0)
        {
            _ = PdhCloseQuery(_query);
        }
    }

    private static int Number(Group digits) => int.Parse(digits.ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(\d{1,4}),(\d{1,4})$")]
    private static partial Regex LogicalProcessor();

    [GeneratedRegex(@"^RAPL_Package0_Core(\d{1,4})_CORE$")]
    private static partial Regex Core();

    /// <summary>Valeur de chaque instance d'un compteur. Zéro veut dire « non mesuré » : aucune de ces grandeurs n'est nulle.</summary>
    private static Dictionary<string, double> Values(IntPtr counter)
    {
        var values = new Dictionary<string, double>();
        uint size = 0;
        if (counter == 0 || PdhGetFormattedCounterArray(counter, FormatDouble, ref size, out _, 0) != MoreData)
        {
            return values;
        }

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, FormatDouble, ref size, out var count, buffer) == 0)
            {
                for (var i = 0; i < count; i++)
                {
                    var item = Marshal.PtrToStructure<CounterItem>(buffer + (i * Marshal.SizeOf<CounterItem>()));
                    if (Marshal.PtrToStringUni(item.Name) is { } name)
                    {
                        values[name] = item.Status <= NewData && item.Value > 0 ? item.Value : double.NaN;
                    }
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return values;
    }

    private IntPtr Add(string path) => PdhAddEnglishCounter(_query, path, 0, out var counter) == 0 ? counter : 0;

    [LibraryImport("pdh.dll", EntryPoint = "PdhOpenQueryW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int PdhOpenQuery(string? source, nint userData, out IntPtr query);

    [LibraryImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int PdhAddEnglishCounter(IntPtr query, string path, nint userData, out IntPtr counter);

    [LibraryImport("pdh.dll")]
    private static partial int PdhCollectQueryData(IntPtr query);

    [LibraryImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static partial int PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);

    [LibraryImport("pdh.dll")]
    private static partial int PdhCloseQuery(IntPtr query);

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public IntPtr Name;
        public uint Status;
        public double Value;
    }
}
