using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PcSensorStudio.Hardware.Driver;

/// <summary>Mesures envoyées par le service à l'application : la longueur sur quatre octets, puis du JSON.</summary>
/// <param name="Version">Version de ce format. L'application se met à jour sans le service, qui peut donc être plus ancien.</param>
/// <param name="IsDriverReady">PawnIO répond.</param>
/// <param name="Devices">Composants lus.</param>
internal sealed record ServiceAnswer(int Version, bool IsDriverReady, IReadOnlyList<RawDevice> Devices)
{
    /// <summary>À augmenter quand l'application a besoin d'un service plus récent : elle propose alors de le mettre à jour.</summary>
    public const int CurrentVersion = 1;

    private const int MaximumLength = 1 << 20;

    // Les noms plutôt que les numéros : ceux de LibreHardwareMonitor peuvent changer d'une version à l'autre.
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public byte[] ToBytes()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(this, Options);
        var bytes = new byte[sizeof(int) + json.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, json.Length);
        json.CopyTo(bytes, sizeof(int));
        return bytes;
    }

    /// <exception cref="InvalidDataException">La réponse n'a pas le format attendu.</exception>
    public static async Task<ServiceAnswer> ReadAsync(Stream stream, CancellationToken token)
    {
        var header = new byte[sizeof(int)];
        await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is <= 0 or > MaximumLength)
        {
            throw new InvalidDataException($"Longueur annoncée par le service : {length} octets.");
        }

        var json = new byte[length];
        await stream.ReadExactlyAsync(json, token).ConfigureAwait(false);
        try
        {
            return JsonSerializer.Deserialize<ServiceAnswer>(json, Options) ?? throw new InvalidDataException("Réponse vide du service.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Réponse illisible du service.", ex);
        }
    }
}
