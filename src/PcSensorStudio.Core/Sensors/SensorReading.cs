namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Valeur d'un capteur à un instant donné, avec les statistiques calculées par la source.
/// </summary>
/// <param name="Key">Identifiant stable du relevé.</param>
/// <param name="DeviceIndex">Position du composant parent dans <see cref="SensorSnapshot.Devices"/>.</param>
/// <param name="Type">Nature physique du relevé.</param>
/// <param name="Label">Libellé affiché (éventuellement renommé par l'utilisateur dans HWiNFO).</param>
/// <param name="OriginalLabel">Libellé d'origine fourni par HWiNFO.</param>
/// <param name="Unit">Unité telle que fournie par la source (par exemple « °C », « MHz », « Yes/No »).</param>
/// <param name="Category">Catégorie fonctionnelle.</param>
/// <param name="Value">Valeur actuelle.</param>
/// <param name="Minimum">Minimum depuis le démarrage ou la remise à zéro dans HWiNFO.</param>
/// <param name="Maximum">Maximum depuis le démarrage ou la remise à zéro dans HWiNFO.</param>
/// <param name="Average">Moyenne depuis le démarrage ou la remise à zéro dans HWiNFO.</param>
public sealed record SensorReading(
    ReadingKey Key,
    int DeviceIndex,
    SensorReadingType Type,
    string Label,
    string OriginalLabel,
    string Unit,
    SensorCategory Category,
    double Value,
    double Minimum,
    double Maximum,
    double Average);
