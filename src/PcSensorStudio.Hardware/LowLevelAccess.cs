using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Accès aux capteurs qui passent par le pilote PawnIO : températures, tensions, fréquences et consommation du processeur,
/// carte mère et ventilateurs, barrettes de mémoire. Les autres capteurs se lisent sans lui.
/// </summary>
public enum LowLevelAccess
{
    /// <summary>Le pilote répond : tous les capteurs sont accessibles.</summary>
    Available,

    /// <summary>Le pilote PawnIO n'est pas installé ou pas démarré.</summary>
    DriverMissing,

    /// <summary>Le pilote est là, mais Windows en réserve l'accès aux administrateurs.</summary>
    AdministratorRequired,
}

internal static partial class PawnIoProbe
{
    private const string Device = @"\\?\GLOBALROOT\Device\PawnIO";
    private const uint ReadWrite = 3;
    private const uint OpenExisting = 3;
    private const int ErrorAccessDenied = 5;

    /// <summary>Essaie d'ouvrir le pilote comme le fait LibreHardwareMonitor, qui ne signale pas un échec.</summary>
    public static LowLevelAccess Check()
    {
        using var device = CreateFile(Device, ReadWrite, ReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        var error = Marshal.GetLastPInvokeError();
        return !device.IsInvalid ? LowLevelAccess.Available
            : error == ErrorAccessDenied ? LowLevelAccess.AdministratorRequired
            : LowLevelAccess.DriverMissing;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
}
