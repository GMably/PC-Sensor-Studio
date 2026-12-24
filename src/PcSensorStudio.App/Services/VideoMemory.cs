using System.IO;
using System.Security;
using Microsoft.Win32;
using PcSensorStudio.App.Infrastructure;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Quantité de mémoire de chaque carte graphique, lue une seule fois dans la description que Windows en garde.
/// Toutes les cartes donnent la mémoire vidéo utilisée, mais pas toujours la mémoire totale.
/// </summary>
internal static class VideoMemory
{
    private const string AdaptersKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    private static readonly Lazy<IReadOnlyList<(string Name, double Megabytes)>> Adapters = new(Read);

    /// <summary>Mémoire en Mo de la carte dont le nom figure dans <paramref name="deviceName"/> (« NVIDIA GeForce RTX 4070 »), ou <c>null</c>.</summary>
    public static double? Megabytes(string deviceName)
    {
        foreach (var (name, megabytes) in Adapters.Value)
        {
            if (deviceName.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return megabytes;
            }
        }

        return null;
    }

    private static List<(string Name, double Megabytes)> Read()
    {
        var result = new List<(string Name, double Megabytes)>();
        try
        {
            using var adapters = Registry.LocalMachine.OpenSubKey(AdaptersKey);
            foreach (var number in adapters?.GetSubKeyNames().Where(n => n.All(char.IsAsciiDigit)) ?? [])
            {
                using var adapter = adapters!.OpenSubKey(number);
                if (adapter?.GetValue("DriverDesc") is string { Length: > 0 } name && adapter.GetValue("HardwareInformation.qwMemorySize") is long and > 0 and var bytes)
                {
                    result.Add((name, bytes / 1024.0 / 1024.0));
                }
            }
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            AppLog.Error("Mémoire des cartes graphiques illisible : l'échelle des courbes de mémoire vidéo suivra les valeurs relevées.", ex);
        }

        // Le nom le plus long d'abord : « RTX 4070 Ti » ne doit pas être pris pour « RTX 4070 ».
        return result.OrderByDescending(a => a.Name.Length).ToList();
    }
}
