using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Identifiant stable d'un relevé : composant (identifiant + instance) et identifiant du relevé.
/// Contrairement à la position dans la liste, il ne change pas quand des capteurs apparaissent,
/// disparaissent ou sont réordonnés. C'est lui qui est enregistré dans les widgets et les profils.
/// </summary>
public readonly record struct ReadingKey(uint SensorId, uint SensorInstance, uint ReadingId)
{
    /// <summary>Clé du composant auquel appartient le relevé.</summary>
    public DeviceKey Device => new(SensorId, SensorInstance);

    /// <summary>Forme texte : <c>F0000300:0:07000000</c>.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{SensorId:X8}:{SensorInstance}:{ReadingId:X8}");

    public static bool TryParse([NotNullWhen(true)] string? text, out ReadingKey key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split(':');
        if (parts.Length != 3
            || !uint.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sensorId)
            || !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var instance)
            || !uint.TryParse(parts[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var readingId))
        {
            return false;
        }

        key = new ReadingKey(sensorId, instance, readingId);
        return true;
    }
}

/// <summary>
/// Identifiant stable d'un composant (un « capteur » au sens de HWiNFO : CPU, GPU, disque…).
/// </summary>
public readonly record struct DeviceKey(uint SensorId, uint SensorInstance)
{
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{SensorId:X8}:{SensorInstance}");
}
