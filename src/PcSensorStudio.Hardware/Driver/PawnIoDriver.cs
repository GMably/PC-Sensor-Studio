using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace PcSensorStudio.Hardware.Driver;

/// <summary>
/// Pilote PawnIO (https://pawnio.eu), libre et signé par Microsoft. Il n'est pas livré avec l'application : son installateur officiel
/// est téléchargé quand l'utilisateur le demande.
/// </summary>
public static partial class PawnIoDriver
{
    // Changer de version : reprendre la taille et l'empreinte (« digest ») données par GitHub pour ce fichier.
    public const long SetupSize = 3410960;
    public const string SetupSha256 = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";

    private const string Device = @"\\?\GLOBALROOT\Device\PawnIO";
    private const uint ReadWrite = 0xC0000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;

    public static Uri SetupUrl { get; } = new("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe");

    /// <summary>
    /// Inscrit parmi les applications installées. Des restes d'une ancienne installation (le pilote seul) ne suffisent pas à s'en servir.
    /// </summary>
    public static bool IsInstalled
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            return key?.GetValue("DisplayVersion") is string;
        }
    }

    /// <summary>Le pilote répond. Toujours faux sans droits administrateur.</summary>
    internal static bool IsReady()
    {
        using var device = CreateFile(Device, ReadWrite, ShareReadWrite, 0, OpenExisting, 0, 0);
        return !device.IsInvalid;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);
}
