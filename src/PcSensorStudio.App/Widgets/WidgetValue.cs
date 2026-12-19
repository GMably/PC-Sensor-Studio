using System.Globalization;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Valeur affichée dans un widget pour un capteur. N'affiche que ce que HWiNFO fournit : si le capteur est
/// introuvable ou si HWiNFO ne répond plus, la valeur est remplacée par « — » et l'infobulle explique pourquoi.
/// </summary>
public sealed class WidgetValue : ObservableObject
{
    private long _resolvedLayout = -1;
    private ReadingKey? _resolvedKey;
    private string _label;
    private string _valueText = ValueFormatter.Unavailable;
    private string _unitText = string.Empty;
    private double _fraction;
    private bool _showBar;
    private bool _isAvailable;
    private Brush _accent = Palette.ForCategory(SensorCategory.Other);
    private string _toolTip;

    public WidgetValue(WidgetItem item)
    {
        Item = item;
        _label = item.Label ?? item.LabelHint ?? "Capteur";
        _toolTip = _label;
    }

    public WidgetItem Item { get; }

    /// <summary>Relevé trouvé lors de la dernière mise à jour (null s'il est introuvable).</summary>
    public SensorReading? Reading { get; private set; }

    public string Label
    {
        get => _label;
        private set => SetProperty(ref _label, value);
    }

    public string ValueText
    {
        get => _valueText;
        private set => SetProperty(ref _valueText, value);
    }

    public string UnitText
    {
        get => _unitText;
        private set => SetProperty(ref _unitText, value);
    }

    /// <summary>Remplissage de la petite barre (pourcentages et températures), entre 0 et 1.</summary>
    public double Fraction
    {
        get => _fraction;
        private set => SetProperty(ref _fraction, value);
    }

    public bool ShowBar
    {
        get => _showBar;
        private set => SetProperty(ref _showBar, value);
    }

    public bool IsAvailable
    {
        get => _isAvailable;
        private set => SetProperty(ref _isAvailable, value);
    }

    /// <summary>Couleur de la catégorie du capteur.</summary>
    public Brush Accent
    {
        get => _accent;
        private set => SetProperty(ref _accent, value);
    }

    public string ToolTip
    {
        get => _toolTip;
        private set => SetProperty(ref _toolTip, value);
    }

    /// <summary>Met à jour la valeur. <paramref name="unavailableReason"/> non vide : données HWiNFO indisponibles.</summary>
    public void Update(SensorSnapshot? snapshot, string? unavailableReason)
    {
        Reading = snapshot is null ? null : Resolve(snapshot);

        if (Reading is not { } reading)
        {
            SetUnavailable(snapshot is null
                ? unavailableReason ?? "En attente des données de HWiNFO."
                : $"Capteur introuvable dans HWiNFO : {Item.LabelHint ?? Item.Sensor}.");
            return;
        }

        Label = Item.Label ?? reading.Label;
        Accent = Palette.ForCategory(reading.Category);

        if (unavailableReason is not null)
        {
            SetUnavailable(unavailableReason);
            return;
        }

        var culture = CultureInfo.CurrentCulture;
        var (value, unit) = ValueFormatter.Humanize(reading.Value, reading.Unit);
        ValueText = ValueFormatter.FormatValue(value, unit, culture);
        UnitText = ValueFormatter.FormatUnit(unit);
        IsAvailable = double.IsFinite(reading.Value);

        // Barre de remplissage : seulement quand l'échelle est évidente (0 à 100 % ou 0 à 100 °C).
        ShowBar = reading.Unit is "%" or "°C";
        Fraction = ShowBar ? GaugeRange.Fraction(reading.Value, 0, 100) : 0;

        ToolTip = string.Create(
            culture,
            $"{reading.Label}\nMin. {ValueFormatter.FormatValue(reading.Minimum, reading.Unit, culture)} · Max. {ValueFormatter.FormatValue(reading.Maximum, reading.Unit, culture)} {ValueFormatter.FormatUnit(reading.Unit)}");
    }

    private SensorReading? Resolve(SensorSnapshot snapshot)
    {
        // Recherche complète seulement quand la liste des capteurs change ; sinon accès direct par identifiant.
        if (snapshot.LayoutVersion != _resolvedLayout)
        {
            _resolvedLayout = snapshot.LayoutVersion;
            _resolvedKey = WidgetItemFactory.Resolve(snapshot, Item)?.Key;
        }

        return _resolvedKey is { } key && snapshot.TryGetReading(key, out var reading) ? reading : null;
    }

    private void SetUnavailable(string reason)
    {
        ValueText = ValueFormatter.Unavailable;
        UnitText = string.Empty;
        IsAvailable = false;
        Fraction = 0;
        ToolTip = $"{Label}\n{reason}";
    }
}

/// <summary>Heure et date affichées dans un widget.</summary>
public sealed class ClockValue : ObservableObject
{
    private string _time = string.Empty;
    private string _date = string.Empty;

    public string Time
    {
        get => _time;
        private set => SetProperty(ref _time, value);
    }

    public string Date
    {
        get => _date;
        private set => SetProperty(ref _date, value);
    }

    public void Update(DateTime now)
    {
        var culture = CultureInfo.CurrentCulture;
        Time = now.ToString("HH:mm", culture);
        var date = now.ToString("ddd d MMM", culture);
        Date = date.Length > 0 ? char.ToUpper(date[0], culture) + date[1..] : date;
    }
}
