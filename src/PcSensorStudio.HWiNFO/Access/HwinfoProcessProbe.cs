using System.Diagnostics;

namespace PcSensorStudio.HWiNFO.Access;

/// <summary>Indique si HWiNFO est en cours d'exécution.</summary>
internal interface IProcessProbe
{
    bool IsHwinfoRunning();
}

/// <summary>
/// Recherche les processus HWiNFO par nom. Fonctionne même si HWiNFO tourne en administrateur :
/// seul le nom du processus est lu.
/// </summary>
internal sealed class HwinfoProcessProbe : IProcessProbe
{
    // HWiNFO64 (x64), HWiNFO32 (x86), HWiNFOA64 (ARM64).
    private static readonly string[] ProcessNames = ["HWiNFO64", "HWiNFO32", "HWiNFOA64"];

    public bool IsHwinfoRunning()
    {
        foreach (var name in ProcessNames)
        {
            var processes = Process.GetProcessesByName(name);
            var found = processes.Length > 0;
            foreach (var process in processes)
            {
                process.Dispose();
            }

            if (found)
            {
                return true;
            }
        }

        return false;
    }
}
