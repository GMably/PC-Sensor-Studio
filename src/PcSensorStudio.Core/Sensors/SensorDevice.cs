namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Composant matériel (processeur, carte graphique, disque…).
/// </summary>
/// <param name="Index">Position dans l'instantané courant. Peut changer d'un instantané à l'autre.</param>
/// <param name="Key">Identifiant stable.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="OriginalName">Nom d'origine, enregistré dans les widgets.</param>
/// <param name="Category">Catégorie du composant.</param>
public sealed record SensorDevice(
    int Index,
    DeviceKey Key,
    string Name,
    string OriginalName,
    SensorCategory Category);
