using System.Buffers.Binary;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.HWiNFO.Interop;

/// <summary>
/// Convertit une copie de la mémoire partagée en composants et relevés.
/// </summary>
/// <remarks>
/// Le parseur garde la copie précédente : si la partie descriptive d'un élément (identifiants, textes) n'a pas
/// changé d'octet, les objets et les textes déjà décodés sont réutilisés. En fonctionnement normal, seule la
/// valeur des relevés change d'une seconde à l'autre : on évite ainsi de redécoder plus de 1 000 textes par lecture.
/// Cette classe n'est pas prévue pour être utilisée par plusieurs fils en même temps.
/// </remarks>
internal sealed class HwinfoParser
{
    private byte[] _previous = [];
    private HwinfoHeader _previousHeader;
    private SensorDevice[] _previousDevices = [];
    private SensorReading[] _previousReadings = [];
    private long _layoutVersion;

    /// <summary>Version de structure du dernier résultat (voir <see cref="SensorSnapshot.LayoutVersion"/>).</summary>
    public long LayoutVersion => _layoutVersion;

    /// <summary>Oublie la copie précédente (après une reconnexion par exemple).</summary>
    public void Reset()
    {
        _previous = [];
        _previousHeader = default;
        _previousDevices = [];
        _previousReadings = [];
    }

    /// <summary>
    /// Analyse <paramref name="region"/>, qui doit commencer à l'en-tête et avoir été validée avec <paramref name="header"/>.
    /// </summary>
    public (SensorDevice[] Devices, SensorReading[] Readings) Parse(ReadOnlySpan<byte> region, HwinfoHeader header)
    {
        if (region.Length < header.RequiredLength)
        {
            throw new ArgumentException("La zone copiée est plus courte que ce qu'annonce l'en-tête.", nameof(region));
        }

        var sameLayout = SameLayout(header, _previousHeader) && _previous.Length >= header.RequiredLength;
        var structureChanged = !sameLayout;

        var devices = new SensorDevice[header.SensorCount];
        for (var i = 0; i < devices.Length; i++)
        {
            var offset = (int)(header.SensorOffset + ((long)i * header.SensorSize));
            var element = region.Slice(offset, (int)header.SensorSize);

            if (sameLayout && element.SequenceEqual(_previous.AsSpan(offset, element.Length)))
            {
                devices[i] = _previousDevices[i];
                continue;
            }

            devices[i] = ParseDevice(i, element);
            structureChanged = true;
        }

        // Si un composant a changé, ses relevés doivent être réanalysés (clé et catégorie en dépendent).
        var canReuseReadings = sameLayout && !structureChanged;

        var readings = new SensorReading[header.ReadingCount];
        for (var i = 0; i < readings.Length; i++)
        {
            var offset = (int)(header.ReadingOffset + ((long)i * header.ReadingSize));
            var element = region.Slice(offset, (int)header.ReadingSize);

            if (canReuseReadings && DescriptionUnchanged(element, _previous.AsSpan(offset, element.Length)))
            {
                var previous = _previousReadings[i];
                readings[i] = previous with
                {
                    Value = F64(element, HwinfoLayout.Reading.Value),
                    Minimum = F64(element, HwinfoLayout.Reading.Minimum),
                    Maximum = F64(element, HwinfoLayout.Reading.Maximum),
                    Average = F64(element, HwinfoLayout.Reading.Average),
                };
                continue;
            }

            readings[i] = ParseReading(element, devices);
            structureChanged = true;
        }

        if (structureChanged)
        {
            _layoutVersion++;
        }

        // Garde une copie pour la prochaine comparaison (réutilise le tableau si possible).
        var length = (int)header.RequiredLength;
        if (_previous.Length < length)
        {
            _previous = new byte[length];
        }

        region[..length].CopyTo(_previous);
        _previousHeader = header;
        _previousDevices = devices;
        _previousReadings = readings;

        return (devices, readings);
    }

    private static SensorDevice ParseDevice(int index, ReadOnlySpan<byte> element)
    {
        var id = U32(element, HwinfoLayout.Sensor.Id);
        var instance = U32(element, HwinfoLayout.Sensor.Instance);
        var original = HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Sensor.NameOriginal, HwinfoLayout.StringLength));

        var name = element.Length >= HwinfoLayout.Sensor.SizeWithUtf8Name
            ? HwinfoTextDecoder.DecodeUtf8(element.Slice(HwinfoLayout.Sensor.NameUserUtf8, HwinfoLayout.StringLength))
            : HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Sensor.NameUser, HwinfoLayout.StringLength));

        if (string.IsNullOrWhiteSpace(name))
        {
            name = original;
        }

        // Le nom d'origine sert à la catégorisation : un renommage par l'utilisateur ne la change pas.
        var category = SensorCategorizer.CategorizeDevice(original);
        if (category == SensorCategory.Other)
        {
            category = SensorCategorizer.CategorizeDevice(name);
        }

        return new SensorDevice(index, new DeviceKey(id, instance), name, original, category);
    }

    private static SensorReading ParseReading(ReadOnlySpan<byte> element, SensorDevice[] devices)
    {
        var rawType = U32(element, HwinfoLayout.Reading.Type);
        var sensorIndex = U32(element, HwinfoLayout.Reading.SensorIndex);
        var readingId = U32(element, HwinfoLayout.Reading.Id);

        var originalLabel = HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Reading.LabelOriginal, HwinfoLayout.StringLength));

        var label = element.Length >= HwinfoLayout.Reading.SizeWithUtf8Label
            ? HwinfoTextDecoder.DecodeUtf8(element.Slice(HwinfoLayout.Reading.LabelUserUtf8, HwinfoLayout.StringLength))
            : HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Reading.LabelUser, HwinfoLayout.StringLength));

        if (string.IsNullOrWhiteSpace(label))
        {
            label = originalLabel;
        }

        var unit = element.Length >= HwinfoLayout.Reading.SizeWithUtf8Unit
            ? HwinfoTextDecoder.DecodeUtf8(element.Slice(HwinfoLayout.Reading.UnitUtf8, HwinfoLayout.UnitLength))
            : HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Reading.Unit, HwinfoLayout.UnitLength));

        var type = MapType(rawType);

        // Un relevé qui pointe vers un composant inexistant reste visible, sans composant (-1).
        var deviceIndex = sensorIndex < (uint)devices.Length ? (int)sensorIndex : -1;
        var device = deviceIndex >= 0 ? devices[deviceIndex] : null;
        var deviceCategory = device?.Category ?? SensorCategory.Other;
        var key = new ReadingKey(device?.Key.SensorId ?? 0, device?.Key.SensorInstance ?? 0, readingId);

        return new SensorReading(
            key,
            deviceIndex,
            type,
            label,
            originalLabel,
            unit,
            SensorCategorizer.CategorizeReading(deviceCategory, type, originalLabel),
            F64(element, HwinfoLayout.Reading.Value),
            F64(element, HwinfoLayout.Reading.Minimum),
            F64(element, HwinfoLayout.Reading.Maximum),
            F64(element, HwinfoLayout.Reading.Average));
    }

    /// <summary>Compare un relevé à sa version précédente en ignorant les quatre valeurs numériques.</summary>
    private static bool DescriptionUnchanged(ReadOnlySpan<byte> current, ReadOnlySpan<byte> previous) =>
        current[..HwinfoLayout.Reading.Value].SequenceEqual(previous[..HwinfoLayout.Reading.Value])
        && current[HwinfoLayout.Reading.MinimumSize..].SequenceEqual(previous[HwinfoLayout.Reading.MinimumSize..]);

    private static bool SameLayout(HwinfoHeader a, HwinfoHeader b) =>
        a.SensorOffset == b.SensorOffset && a.SensorSize == b.SensorSize && a.SensorCount == b.SensorCount
        && a.ReadingOffset == b.ReadingOffset && a.ReadingSize == b.ReadingSize && a.ReadingCount == b.ReadingCount;

    private static SensorReadingType MapType(uint raw) => (HwinfoLayout.ReadingType)raw switch
    {
        HwinfoLayout.ReadingType.Temperature => SensorReadingType.Temperature,
        HwinfoLayout.ReadingType.Voltage => SensorReadingType.Voltage,
        HwinfoLayout.ReadingType.Fan => SensorReadingType.Fan,
        HwinfoLayout.ReadingType.Current => SensorReadingType.Current,
        HwinfoLayout.ReadingType.Power => SensorReadingType.Power,
        HwinfoLayout.ReadingType.Clock => SensorReadingType.Clock,
        HwinfoLayout.ReadingType.Usage => SensorReadingType.Usage,
        HwinfoLayout.ReadingType.Other => SensorReadingType.Other,
        _ => SensorReadingType.None,
    };

    private static uint U32(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);

    private static double F64(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadDoubleLittleEndian(data[offset..]);
}
