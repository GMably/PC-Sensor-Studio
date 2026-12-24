using System.Globalization;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Sensors;

/// <summary>Ligne de la liste des relevés. Les textes ne notifient l'interface que s'ils changent réellement.</summary>
public sealed class ReadingItem : ObservableObject
{
    private readonly string _rawUnit;
    private string _valueText = ValueFormatter.Unavailable;
    private string _minimumText = ValueFormatter.Unavailable;
    private string _maximumText = ValueFormatter.Unavailable;
    private string _averageText = ValueFormatter.Unavailable;
    private (double Value, double Minimum, double Maximum, double Average)? _shown;

    public ReadingItem(SensorReading reading, SensorDevice? device)
    {
        Key = reading.Key;
        DeviceKey = device?.Key;
        DeviceName = device?.Name ?? L.T("Composant inconnu");
        Label = reading.Label;
        Category = reading.Category;
        CategoryName = Palette.NameOf(reading.Category);
        Unit = ValueFormatter.FormatUnit(reading.Unit);
        _rawUnit = reading.Unit;

        var original = reading.OriginalLabel != reading.Label ? "\n" + L.T("Nom d'origine : {0}", reading.OriginalLabel) : string.Empty;
        Details = $"{reading.Label}\n{DeviceName}{original}\n{L.T("Catégorie : {0}", CategoryName)}\n{L.T("Identifiant : {0}", reading.Key)}";

        Update(reading);
    }

    public ReadingKey Key { get; }

    public DeviceKey? DeviceKey { get; }

    public string DeviceName { get; }

    public string Label { get; }

    public SensorCategory Category { get; }

    public string CategoryName { get; }

    public string Unit { get; }

    /// <summary>Texte de l'infobulle.</summary>
    public string Details { get; }

    public string ValueText
    {
        get => _valueText;
        private set => SetProperty(ref _valueText, value);
    }

    public string MinimumText
    {
        get => _minimumText;
        private set => SetProperty(ref _minimumText, value);
    }

    public string MaximumText
    {
        get => _maximumText;
        private set => SetProperty(ref _maximumText, value);
    }

    public string AverageText
    {
        get => _averageText;
        private set => SetProperty(ref _averageText, value);
    }

    public void Update(SensorReading reading)
    {
        // La plupart des relevés ne changent pas d'une seconde à l'autre : rien à reformater.
        var values = (reading.Value, reading.Minimum, reading.Maximum, reading.Average);
        if (_shown == values)
        {
            return;
        }

        _shown = values;
        var culture = CultureInfo.CurrentCulture;
        ValueText = ValueFormatter.FormatValue(reading.Value, _rawUnit, culture);
        MinimumText = ValueFormatter.FormatValue(reading.Minimum, _rawUnit, culture);
        MaximumText = ValueFormatter.FormatValue(reading.Maximum, _rawUnit, culture);
        AverageText = ValueFormatter.FormatValue(reading.Average, _rawUnit, culture);
    }
}

/// <summary>Composant dans la liste de gauche (ou l'entrée « Tous les composants »).</summary>
public sealed class DeviceItem
{
    private DeviceItem(DeviceKey? key, string name, SensorCategory? category, int readingCount)
    {
        Key = key;
        Name = name;
        Category = category ?? SensorCategory.Other;
        ReadingCount = readingCount;
    }

    public DeviceKey? Key { get; }

    public string Name { get; }

    public SensorCategory Category { get; }

    public int ReadingCount { get; }

    public bool IsAll => Key is null;

    public static DeviceItem All(int readingCount) => new(null, L.T("Tous les composants"), null, readingCount);

    public static DeviceItem For(SensorDevice device, int readingCount) =>
        new(device.Key, device.Name, device.Category, readingCount);
}

/// <summary>Filtre par catégorie (ou « Toutes »).</summary>
public sealed class CategoryFilter : ObservableObject
{
    private readonly Action<CategoryFilter> _onSelected;
    private bool _isSelected;

    public CategoryFilter(SensorCategory? category, int count, Action<CategoryFilter> onSelected)
    {
        Category = category;
        Count = count;
        Name = category is { } c ? Palette.NameOf(c) : L.T("Toutes");
        _onSelected = onSelected;
    }

    public SensorCategory? Category { get; }

    public string Name { get; }

    public int Count { get; }

    public bool IsAll => Category is null;

    public SensorCategory ColorCategory => Category ?? SensorCategory.Other;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                _onSelected(this);
            }
        }
    }
}
