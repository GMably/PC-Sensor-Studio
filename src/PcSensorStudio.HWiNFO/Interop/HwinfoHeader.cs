using System.Buffers.Binary;

namespace PcSensorStudio.HWiNFO.Interop;

/// <summary>Résultat de la validation d'un en-tête.</summary>
internal enum HeaderValidation
{
    Valid,

    /// <summary>La signature n'est pas « HWiS » : HWiNFO ne partage pas (ou plus) ses données.</summary>
    Inactive,

    /// <summary>Les tailles ou positions annoncées sont incohérentes ou trop petites pour être lues.</summary>
    Unsupported,

    /// <summary>Les sections annoncées dépassent la zone disponible.</summary>
    OutOfBounds,
}

/// <summary>
/// En-tête de la mémoire partagée de HWiNFO.
/// </summary>
internal readonly record struct HwinfoHeader(
    uint Signature,
    uint Version,
    uint Revision,
    long PollTimeUnixSeconds,
    uint SensorOffset,
    uint SensorSize,
    uint SensorCount,
    uint ReadingOffset,
    uint ReadingSize,
    uint ReadingCount,
    uint PollingPeriodMs)
{
    public bool IsActive => Signature == HwinfoLayout.ActiveSignature;

    /// <summary>Nombre d'octets à copier pour obtenir l'en-tête et les deux sections.</summary>
    public long RequiredLength => Math.Max(
        Math.Max(SensorOffset + ((long)SensorSize * SensorCount), ReadingOffset + ((long)ReadingSize * ReadingCount)),
        HwinfoLayout.Header.MinimumLength);

    /// <summary>Version lisible de l'interface, par exemple « 2.1 ».</summary>
    public string InterfaceVersion => $"{Version}.{Revision}";

    /// <summary>
    /// Lit l'en-tête. <paramref name="data"/> doit contenir au moins <see cref="HwinfoLayout.Header.MinimumLength"/> octets.
    /// </summary>
    public static HwinfoHeader Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < HwinfoLayout.Header.MinimumLength)
        {
            throw new ArgumentException("Zone trop courte pour contenir l'en-tête HWiNFO.", nameof(data));
        }

        var sensorOffset = U32(data, HwinfoLayout.Header.SensorOffset);
        var readingOffset = U32(data, HwinfoLayout.Header.ReadingOffset);

        // La période de relevé n'existe que si l'en-tête est assez long, ce que révèle la position des sections.
        var headerHasPollingPeriod =
            data.Length >= HwinfoLayout.Header.LengthWithPollingPeriod
            && Math.Min(sensorOffset, readingOffset) >= HwinfoLayout.Header.LengthWithPollingPeriod;

        return new HwinfoHeader(
            Signature: U32(data, HwinfoLayout.Header.Signature),
            Version: U32(data, HwinfoLayout.Header.Version),
            Revision: U32(data, HwinfoLayout.Header.Revision),
            PollTimeUnixSeconds: BinaryPrimitives.ReadInt64LittleEndian(data[HwinfoLayout.Header.PollTime..]),
            SensorOffset: sensorOffset,
            SensorSize: U32(data, HwinfoLayout.Header.SensorSize),
            SensorCount: U32(data, HwinfoLayout.Header.SensorCount),
            ReadingOffset: readingOffset,
            ReadingSize: U32(data, HwinfoLayout.Header.ReadingSize),
            ReadingCount: U32(data, HwinfoLayout.Header.ReadingCount),
            PollingPeriodMs: headerHasPollingPeriod ? U32(data, HwinfoLayout.Header.PollingPeriod) : 0);
    }

    /// <summary>Vérifie que l'en-tête est exploitable, sans jamais supposer de valeur.</summary>
    /// <param name="availableLength">Taille de la zone de mémoire partagée accessible.</param>
    public HeaderValidation Validate(long availableLength)
    {
        if (!IsActive)
        {
            return HeaderValidation.Inactive;
        }

        if (SensorCount > HwinfoLayout.MaxElementCount || ReadingCount > HwinfoLayout.MaxElementCount)
        {
            return HeaderValidation.Unsupported;
        }

        if ((SensorCount > 0 && SensorSize < HwinfoLayout.Sensor.MinimumSize)
            || (ReadingCount > 0 && ReadingSize < HwinfoLayout.Reading.MinimumSize))
        {
            return HeaderValidation.Unsupported;
        }

        if (SensorOffset < HwinfoLayout.Header.MinimumLength || ReadingOffset < HwinfoLayout.Header.MinimumLength)
        {
            return HeaderValidation.Unsupported;
        }

        if (RequiredLength > HwinfoLayout.MaxRegionLength)
        {
            return HeaderValidation.Unsupported;
        }

        return RequiredLength > availableLength ? HeaderValidation.OutOfBounds : HeaderValidation.Valid;
    }

    private static uint U32(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
}
