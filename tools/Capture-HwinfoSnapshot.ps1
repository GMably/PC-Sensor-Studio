<#
.SYNOPSIS
    Capture la mémoire partagée de HWiNFO (en-tête + sections) dans un fichier binaire.

.DESCRIPTION
    Sert à produire des données de référence réelles pour les tests, ou à diagnostiquer
    une configuration particulière. La lecture se fait en lecture seule.
    Les numéros de série des disques (texte entre parenthèses dans les noms « S.M.A.R.T.: » et « Drive: »)
    sont remplacés par des « X » de même longueur, sans changer la taille des champs.

.PARAMETER OutputPath
    Fichier de sortie.

.EXAMPLE
    ./tools/Capture-HwinfoSnapshot.ps1 -OutputPath tests/PcSensorStudio.HWiNFO.Tests/Fixtures/hwinfo-sm2-capture.bin
#>
param(
    [Parameter(Mandatory)]
    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'

$source = @'
using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public static class HwinfoCapture
{
    public static string Capture(string outputPath)
    {
        using var file = MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2", MemoryMappedFileRights.Read);
        using var view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);

        Mutex mutex = null;
        try { mutex = Mutex.OpenExisting(@"Global\HWiNFO_SM2_MUTEX"); } catch { }

        byte[] data;
        bool locked = false;
        try
        {
            if (mutex != null) { try { locked = mutex.WaitOne(200); } catch (AbandonedMutexException) { locked = true; } }

            uint offS = view.ReadUInt32(20), szS = view.ReadUInt32(24), nS = view.ReadUInt32(28);
            uint offE = view.ReadUInt32(32), szE = view.ReadUInt32(36), nE = view.ReadUInt32(40);
            long length = Math.Max(offS + (long)szS * nS, offE + (long)szE * nE);
            data = new byte[length];
            view.ReadArray(0, data, 0, data.Length);

            for (int i = 0; i < nS; i++)
            {
                int o = (int)(offS + i * szS);
                string orig = Encoding.ASCII.GetString(data, o + 8, 128).Split('\0')[0];
                if (!orig.StartsWith("S.M.A.R.T.") && !orig.StartsWith("Drive:")) continue;
                foreach (int field in new[] { 8, 136, 264 })
                {
                    if (field + 128 > szS) continue;
                    MaskParentheses(data, o + field, 128);
                }
            }
        }
        finally
        {
            if (locked) mutex.ReleaseMutex();
            mutex?.Dispose();
        }

        File.WriteAllBytes(outputPath, data);
        return string.Format("{0} octets écrits ; composants {1}x{2}, relevés {3}x{4}, interface {5}.{6}",
            data.Length, BitConverter.ToUInt32(data, 28), BitConverter.ToUInt32(data, 24),
            BitConverter.ToUInt32(data, 40), BitConverter.ToUInt32(data, 36),
            BitConverter.ToUInt32(data, 4), BitConverter.ToUInt32(data, 8));
    }

    private static void MaskParentheses(byte[] data, int start, int length)
    {
        bool inside = false;
        for (int i = start; i < start + length && data[i] != 0; i++)
        {
            if (data[i] == (byte)'(') { inside = true; continue; }
            if (data[i] == (byte)')') { inside = false; continue; }
            if (inside) data[i] = (byte)'X';
        }
    }
}
'@

Add-Type -TypeDefinition $source -Language CSharp
$full = [System.IO.Path]::GetFullPath($OutputPath, (Get-Location).Path)
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($full)) | Out-Null
[HwinfoCapture]::Capture($full)
