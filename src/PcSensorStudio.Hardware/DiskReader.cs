using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32.SafeHandles;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>Température des disques, demandée à Windows sans droits administrateur (le disque est ouvert sans accès à son contenu).</summary>
internal static partial class DiskReader
{
    private const int MaximumDisks = 32;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint QueryProperty = 0x2D1400;
    private const int DeviceProperty = 0;
    private const int TemperatureProperty = 52;

    public static List<RawDevice> Read()
    {
        var devices = new List<RawDevice>();
        for (var number = 0; number < MaximumDisks; number++)
        {
            using var disk = CreateFile($@"\\.\PhysicalDrive{number}", 0, ShareReadWrite, 0, OpenExisting, 0, 0);
            if (disk.IsInvalid || Query(disk, DeviceProperty) is not { } description)
            {
                continue;
            }

            // Un disque en veille n'est pas réveillé pour lire sa température.
            var isAwake = !GetDevicePowerState(disk, out var isOn) || isOn;
            var temperature = isAwake && Query(disk, TemperatureProperty) is { } answer ? Temperature(answer) : double.NaN;
            devices.Add(Describe(description, number, temperature));
        }

        return devices;
    }

    /// <summary>Windows peut renuméroter les disques à chaque démarrage : leur numéro de série les identifie mieux.</summary>
    internal static RawDevice Describe(ReadOnlySpan<byte> description, int number, double temperature)
    {
        var name = $"{Text(description, 12)} {Text(description, 16)}".Trim();
        var serial = Text(description, 24);
        return new RawDevice(
            serial.Length == 0 ? $"/disk/{number}" : $"/disk/{name}/{serial}",
            name.Length == 0 ? $"Disk {number}" : name,
            SensorCategory.Storage,
            [new RawSensor(SensorType.Temperature, 0, "Drive Temperature", temperature)]);
    }

    /// <summary>Première température annoncée par le disque : celle de l'ensemble, les suivantes étant celles de ses puces.</summary>
    internal static double Temperature(ReadOnlySpan<byte> answer)
    {
        if (answer.Length < 28 || BinaryPrimitives.ReadUInt16LittleEndian(answer[12..]) == 0)
        {
            return double.NaN;
        }

        var celsius = BinaryPrimitives.ReadInt16LittleEndian(answer[26..]);
        return celsius == short.MinValue ? double.NaN : HardwareCapture.Clean(SensorType.Temperature, celsius);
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

    private static byte[]? Query(SafeFileHandle disk, int property)
    {
        var request = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(request, property);
        var answer = new byte[1024];
        return DeviceIoControl(disk, QueryProperty, request, request.Length, answer, answer.Length, out var length, 0) ? answer[..length] : null;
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
