using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace PcSensorStudio.Hardware;

/// <summary>Taille et remplissage du fichier d'échange de Windows (de tous, s'il y en a plusieurs).</summary>
internal static partial class PageFile
{
    private delegate int Callback(nint context, in Info info, nint name);

    public static RawSensor[] Read()
    {
        nuint total = 0;
        nuint used = 0;
        var isRead = EnumPageFiles(
            (nint _, in Info info, nint _) =>
            {
                total += info.Total;
                used += info.Used;
                return 1;
            },
            0);
        return Describe(isRead ? total : 0, used, Environment.SystemPageSize);
    }

    /// <summary>Windows compte en pages. Sans fichier d'échange, rien n'est lu.</summary>
    internal static RawSensor[] Describe(double total, double used, int pageSize)
    {
        var megabytes = total > 0 ? pageSize / 1048576.0 : double.NaN;
        return
        [
            new(SensorType.Load, 0, "Page File Usage", used / total * 100),
            new(SensorType.SmallData, 0, "Page File Used", used * megabytes),
            new(SensorType.SmallData, 0, "Page File Total", total * megabytes),
        ];
    }

    [LibraryImport("kernel32.dll", EntryPoint = "K32EnumPageFilesW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumPageFiles(Callback callback, nint context);

    [StructLayout(LayoutKind.Sequential)]
    private struct Info
    {
        public uint Size;
        public uint Reserved;
        public nuint Total;
        public nuint Used;
        public nuint Peak;
    }
}
