namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Composant matériel exposé par la source (processeur, carte graphique, disque, puce de la carte mère…).
/// </summary>
/// <param name="Index">Position dans l'instantané courant. Peut changer d'un instantané à l'autre.</param>
/// <param name="Key">Identifiant stable.</param>
/// <param name="Name">Nom affiché (éventuellement renommé par l'utilisateur dans HWiNFO).</param>
/// <param name="OriginalName">Nom d'origine fourni par HWiNFO.</param>
/// <param name="Category">Catégorie déduite du nom.</param>
public sealed record SensorDevice(
    int Index,
    DeviceKey Key,
    string Name,
    string OriginalName,
    SensorCategory Category);
