using System.Collections.Frozen;

namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Image en lecture seule de tous les capteurs à un instant donné.
/// Un nouvel instantané est produit à chaque lecture ; il n'est jamais modifié ensuite,
/// ce qui permet de le partager sans verrou entre le fil de lecture et l'interface.
/// </summary>
public sealed class SensorSnapshot
{
    private readonly Lazy<FrozenDictionary<ReadingKey, SensorReading>> _byKey;

    public SensorSnapshot(
        IReadOnlyList<SensorDevice> devices,
        IReadOnlyList<SensorReading> readings,
        long layoutVersion,
        SourceInfo source)
    {
        Devices = devices;
        Readings = readings;
        LayoutVersion = layoutVersion;
        Source = source;
        _byKey = new Lazy<FrozenDictionary<ReadingKey, SensorReading>>(BuildIndex);
    }

    /// <summary>Composants détectés.</summary>
    public IReadOnlyList<SensorDevice> Devices { get; }

    /// <summary>Tous les relevés, dans l'ordre fourni par la source.</summary>
    public IReadOnlyList<SensorReading> Readings { get; }

    /// <summary>
    /// Change dès que la structure change (composant ou relevé ajouté, retiré, renommé).
    /// Reste identique quand seules les valeurs évoluent : l'interface peut alors se contenter
    /// de mettre à jour les valeurs sans reconstruire ses listes.
    /// </summary>
    public long LayoutVersion { get; }

    /// <summary>Informations sur la lecture.</summary>
    public SourceInfo Source { get; }

    /// <summary>Recherche un relevé par son identifiant stable.</summary>
    public bool TryGetReading(ReadingKey key, out SensorReading reading)
    {
        if (_byKey.Value.TryGetValue(key, out var found))
        {
            reading = found;
            return true;
        }

        reading = null!;
        return false;
    }

    private FrozenDictionary<ReadingKey, SensorReading> BuildIndex()
    {
        var map = new Dictionary<ReadingKey, SensorReading>(Readings.Count);
        foreach (var reading in Readings)
        {
            // Une clé en double ne devrait pas exister ; si c'est le cas, la première occurrence est retenue.
            map.TryAdd(reading.Key, reading);
        }

        return map.ToFrozenDictionary();
    }
}

/// <summary>
/// Informations sur la lecture qui a produit un instantané.
/// </summary>
/// <param name="Timestamp">Date du relevé.</param>
/// <param name="ReadDuration">Temps passé à lire les capteurs.</param>
public sealed record SourceInfo(DateTimeOffset Timestamp, TimeSpan ReadDuration);
