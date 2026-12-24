using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Consommation et fréquence du processeur, d'après les compteurs de performances de Windows : ni pilote ni droits administrateur.
/// Un compteur absent sur ce PC donne NaN.
/// </summary>
internal sealed partial class ProcessorCounters : IDisposable
{
    private const uint FormatDouble = 0x200;

    private readonly IntPtr _query;
    private readonly IntPtr _power;
    private readonly IntPtr _clock;

    public ProcessorCounters()
    {
        if (PdhOpenQuery(null, 0, out _query) != 0)
        {
            return;
        }

        // Noms anglais : ils marchent dans toutes les langues de Windows.
        _power = Add(@"\Energy Meter(RAPL_Package0_PKG)\Power");
        _clock = Add(@"\Processor Information(_Total)\Actual Frequency");

        // Ces compteurs mesurent entre deux relevés : celui-ci est le premier.
        _ = PdhCollectQueryData(_query);
    }

    public IEnumerable<RawSensor> Read()
    {
        var collected = _query != 0 && PdhCollectQueryData(_query) == 0;
        return
        [
            // Windows donne des milliwatts.
            new(SensorType.Power, 0, "CPU Package", collected ? Value(_power) / 1000 : double.NaN),
            new(SensorType.Clock, 0, "CPU Clock", collected ? Value(_clock) : double.NaN),
        ];
    }

    public void Dispose()
    {
        if (_query != 0)
        {
            _ = PdhCloseQuery(_query);
        }
    }

    private static double Value(IntPtr counter) =>
        counter != 0 && PdhGetFormattedCounterValue(counter, FormatDouble, out _, out var value) == 0 && value.Value > 0 ? value.Value : double.NaN;

    private IntPtr Add(string path) => PdhAddEnglishCounter(_query, path, 0, out var counter) == 0 ? counter : 0;

    [LibraryImport("pdh.dll", EntryPoint = "PdhOpenQueryW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int PdhOpenQuery(string? source, nint userData, out IntPtr query);

    [LibraryImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int PdhAddEnglishCounter(IntPtr query, string path, nint userData, out IntPtr counter);

    [LibraryImport("pdh.dll")]
    private static partial int PdhCollectQueryData(IntPtr query);

    [LibraryImport("pdh.dll")]
    private static partial int PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out CounterValue value);

    [LibraryImport("pdh.dll")]
    private static partial int PdhCloseQuery(IntPtr query);

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue
    {
        public uint Status;
        public double Value;
    }
}
