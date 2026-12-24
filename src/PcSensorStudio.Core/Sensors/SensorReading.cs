namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Valeur d'un capteur à un instant donné, avec les statistiques calculées par la source.
/// </summary>
/// <param name="Key">Identifiant stable du relevé.</param>
/// <param name="DeviceIndex">Position du composant parent dans <see cref="SensorSnapshot.Devices"/>.</param>
/// <param name="Type">Nature physique du relevé.</param>
/// <param name="Label">Libellé affiché.</param>
/// <param name="OriginalLabel">Libellé d'origine, enregistré dans les widgets.</param>
/// <param name="Unit">Unité telle que fournie par la source (par exemple « °C », « MHz », « Yes/No »).</param>
/// <param name="Category">Catégorie fonctionnelle.</param>
/// <param name="Value">Valeur actuelle.</param>
/// <param name="Minimum">Minimum depuis le démarrage de l'application.</param>
/// <param name="Maximum">Maximum depuis le démarrage de l'application.</param>
/// <param name="Average">Moyenne depuis le démarrage de l'application.</param>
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
