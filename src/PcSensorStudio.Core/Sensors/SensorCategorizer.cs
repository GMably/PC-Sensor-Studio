namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Déduit la catégorie d'un composant ou d'un relevé à partir des noms fournis par HWiNFO.
/// </summary>
/// <remarks>
/// HWiNFO n'expose pas de catégorie : elle est déduite des préfixes de noms qu'il utilise
/// (« CPU [#0]: », « GPU [#0]: », « S.M.A.R.T.: », « Drive: », « Network: »…).
/// Un composant non reconnu tombe dans <see cref="SensorCategory.Other"/> : il reste visible, rien n'est masqué.
/// </remarks>
public static class SensorCategorizer
{
    private static readonly string[] MotherboardMarkers =
    [
        "Nuvoton", "ITE IT", "Fintek", "Winbond", "SMSC", "Chipset", "Embedded Controller", "(EC)",
    ];

    private static readonly string[] SystemMemoryLabels =
    [
        "Physical Memory", "Virtual Memory", "Page File",
    ];

    /// <summary>Catégorie d'un composant d'après son nom (de préférence le nom d'origine).</summary>
    public static SensorCategory CategorizeDevice(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (StartsWith(name, "CPU [") || StartsWith(name, "CPU:"))
        {
            return SensorCategory.Cpu;
        }

        if (StartsWith(name, "GPU [") || StartsWith(name, "dGPU [") || StartsWith(name, "iGPU [") || StartsWith(name, "GPU:"))
        {
            return SensorCategory.Gpu;
        }

        if (StartsWith(name, "S.M.A.R.T.") || StartsWith(name, "Drive:"))
        {
            return SensorCategory.Storage;
        }

        if (StartsWith(name, "Network:"))
        {
            return SensorCategory.Network;
        }

        if (StartsWith(name, "DDR") || Contains(name, "DIMM") || StartsWith(name, "Memory Timings"))
        {
            return SensorCategory.Memory;
        }

        if (Contains(name, "Battery"))
        {
            return SensorCategory.Battery;
        }

        if (Contains(name, "PSU") || Contains(name, "Power Supply"))
        {
            return SensorCategory.PowerSupply;
        }

        if (StartsWith(name, "System:"))
        {
            return SensorCategory.System;
        }

        foreach (var marker in MotherboardMarkers)
        {
            if (Contains(name, marker))
            {
                return SensorCategory.Motherboard;
            }
        }

        return SensorCategory.Other;
    }

    /// <summary>Catégorie d'un relevé : celle de son composant, sauf cas particuliers.</summary>
    public static SensorCategory CategorizeReading(SensorCategory deviceCategory, SensorReadingType type, string label)
    {
        ArgumentNullException.ThrowIfNull(label);

        // Les ventilateurs sont rattachés à la carte mère, au GPU, etc. : on les regroupe dans leur propre catégorie.
        if (type == SensorReadingType.Fan)
        {
            return SensorCategory.Fans;
        }

        // Le composant « System » de HWiNFO porte l'utilisation de la mémoire vive.
        if (deviceCategory == SensorCategory.System)
        {
            foreach (var prefix in SystemMemoryLabels)
            {
                if (StartsWith(label, prefix))
                {
                    return SensorCategory.Memory;
                }
            }
        }

        return deviceCategory;
    }

    private static bool StartsWith(string text, string value) =>
        text.StartsWith(value, StringComparison.OrdinalIgnoreCase);

    private static bool Contains(string text, string value) =>
        text.Contains(value, StringComparison.OrdinalIgnoreCase);
}
