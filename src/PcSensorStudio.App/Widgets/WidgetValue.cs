using System.Globalization;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.History;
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
    private Brush? _accentOverride;
    private string _toolTip;
    private string _minimumText = ValueFormatter.Unavailable;
    private string _averageText = ValueFormatter.Unavailable;
    private string _maximumText = ValueFormatter.Unavailable;
    private double[]? _graphPoints;
    private string _graphTopText = string.Empty;
    private string _graphBottomText = string.Empty;
    private double? _capacity;
    private (string Label, string Unit, double Minimum, double Maximum)? _describedInToolTip;

    public WidgetValue(WidgetItem item)
    {
        Item = item;
        _label = item.Label ?? item.LabelHint ?? "Capteur";
        _toolTip = _label;
    }

    public WidgetItem Item { get; }

    /// <summary>Barre de remplissage dans un widget personnalisé.</summary>
    public bool IsBarDisplay => Item.Display == WidgetItemDisplay.Bar;

    /// <summary>Courbe dans un widget personnalisé.</summary>
    public bool IsGraphDisplay => Item.Display == WidgetItemDisplay.Graph;

    /// <summary>
    /// Toujours afficher une barre, quelle que soit l'unité (widget personnalisé). Sinon, barre seulement quand
    /// l'échelle est évidente (pourcentages, températures).
    /// </summary>
    public bool ForceBar { get; init; }

    /// <summary>Le minimum, la moyenne et le maximum sont affichés (sinon, leurs textes ne sont pas préparés).</summary>
    public bool ShowsStatistics { get; init; }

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

    /// <summary>Minimum relevé par HWiNFO (depuis son lancement ou sa dernière remise à zéro).</summary>
    public string MinimumText
    {
        get => _minimumText;
        private set => SetProperty(ref _minimumText, value);
    }

    /// <summary>Moyenne calculée par HWiNFO.</summary>
    public string AverageText
    {
        get => _averageText;
        private set => SetProperty(ref _averageText, value);
    }

    /// <summary>Maximum relevé par HWiNFO.</summary>
    public string MaximumText
    {
        get => _maximumText;
        private set => SetProperty(ref _maximumText, value);
    }

    /// <summary>Points de la courbe, entre 0 (bas) et 1 (haut) ; NaN : pas de mesure (trou dans la courbe).</summary>
    public double[]? GraphPoints
    {
        get => _graphPoints;
        private set => SetProperty(ref _graphPoints, value);
    }

    /// <summary>Valeur du haut de l'échelle de la courbe.</summary>
    public string GraphTopText
    {
        get => _graphTopText;
        private set => SetProperty(ref _graphTopText, value);
    }

    /// <summary>Valeur du bas de l'échelle de la courbe.</summary>
    public string GraphBottomText
    {
        get => _graphBottomText;
        private set => SetProperty(ref _graphBottomText, value);
    }

    /// <summary>Mémoire totale, quand le capteur est une quantité de mémoire (dans l'unité du relevé).</summary>
    public double? Capacity => _capacity;

    /// <summary>Bas et haut de la courbe choisis dans l'éditeur (vide : échelle automatique).</summary>
    public (double? Minimum, double? Maximum) ScaleOverride { get; set; }

    /// <summary>Bas et haut de la courbe affichée, dans l'unité de HWiNFO (null : pas encore de courbe).</summary>
    public (double Minimum, double Maximum)? GraphRange { get; private set; }

    /// <summary>Couleur d'accent imposée par l'apparence du widget (null : couleur de la catégorie).</summary>
    public void SetAccentOverride(Brush? accent)
    {
        _accentOverride = accent;
        if (accent is not null)
        {
            Accent = accent;
        }
        else if (Reading is { } reading)
        {
            Accent = Palette.ForCategory(reading.Category);
        }
    }

    /// <summary>Demande l'enregistrement de l'historique de ce capteur (s'il a été trouvé).</summary>
    public void RequestHistory(SensorHistory history)
    {
        if (_resolvedKey is { } key)
        {
            history.Request(key);
        }
    }

    /// <summary>Recalcule la courbe sur la durée choisie, à partir de l'historique enregistré par l'application.</summary>
    /// <param name="history">Historique des mesures.</param>
    /// <param name="now">Fin de la période affichée.</param>
    /// <param name="duration">Durée affichée.</param>
    /// <param name="points">Nombre de points de la courbe.</param>
    /// <param name="keepPeaks">
    /// Garde les pics au lieu de faire des moyennes, et relie les points de part et d'autre d'un intervalle isolé sans
    /// mesure (intervalle à peine plus long que la cadence des mesures). Une vraie interruption reste un trou.
    /// </param>
    public void UpdateGraph(SensorHistory history, DateTime now, TimeSpan duration, int points, bool keepPeaks = false)
    {
        var series = _resolvedKey is { } key ? history.Get(key) : null;
        var from = now - duration;
        if (series?.Range(from) is not { } range || Reading is not { } reading)
        {
            ClearGraph();
            return;
        }

        var values = series.Resample(from, now, points, keepPeaks);
        if (keepPeaks)
        {
            BridgeSingleGaps(values);
        }

        ShowGraph(values, reading, range.Minimum, range.Maximum);
    }

    /// <summary>Courbe de valeurs inventées : une étape par point (voir <see cref="SensorSimulator"/>).</summary>
    public void SimulateGraph(long step, int points)
    {
        if (Reading is not { } reading)
        {
            ClearGraph();
            return;
        }

        var values = SensorSimulator.Series(reading, _capacity, step, points);
        ShowGraph(values, reading, values.Min(), values.Max());
    }

    private void ClearGraph()
    {
        GraphPoints = null;
        GraphRange = null;
        GraphTopText = string.Empty;
        GraphBottomText = string.Empty;
    }

    private void ShowGraph(double[] values, SensorReading reading, double lowest, double highest)
    {
        var (minimum, maximum) = GraphScale.Override(
            GraphScale.For(reading.Unit, lowest, highest, _capacity),
            ScaleOverride.Minimum,
            ScaleOverride.Maximum);
        var span = maximum - minimum;
        for (var i = 0; i < values.Length; i++)
        {
            if (!double.IsNaN(values[i]))
            {
                values[i] = Math.Clamp((values[i] - minimum) / span, 0, 1);
            }
        }

        // Sur une longue durée, la courbe reste souvent la même plusieurs secondes : elle n'est alors pas redessinée.
        if (GraphPoints is not { } current || !current.AsSpan().SequenceEqual(values))
        {
            GraphPoints = values;
        }

        GraphRange = (minimum, maximum);
        var culture = CultureInfo.CurrentCulture;
        GraphTopText = FormatScale(maximum, reading.Unit, culture);
        GraphBottomText = FormatScale(minimum, reading.Unit, culture);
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
        Accent = _accentOverride ?? Palette.ForCategory(reading.Category);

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

        // Barre de remplissage : seulement quand l'échelle est évidente (0 à 100 % ou 0 à 100 °C),
        // sauf si le widget la demande (échelle alors déterminée comme pour une jauge).
        ShowBar = ForceBar || reading.Unit is "%" or "°C";
        var (barMinimum, barMaximum) = reading.Unit is "%" or "°C" ? (0.0, 100.0) : GaugeRange.For(reading, maximum: _capacity);
        Fraction = ShowBar ? GaugeRange.Fraction(reading.Value, barMinimum, barMaximum) : 0;

        if (ShowsStatistics)
        {
            MinimumText = FormatHumanized(reading.Minimum, reading.Unit, culture);
            AverageText = FormatHumanized(reading.Average, reading.Unit, culture);
            MaximumText = FormatHumanized(reading.Maximum, reading.Unit, culture);
        }

        // Le minimum et le maximum changent rarement : l'infobulle n'est réécrite que dans ce cas.
        var described = (reading.Label, reading.Unit, reading.Minimum, reading.Maximum);
        if (_describedInToolTip != described)
        {
            _describedInToolTip = described;
            ToolTip = string.Create(
                culture,
                $"{reading.Label}\nMin. {ValueFormatter.FormatValue(reading.Minimum, reading.Unit, culture)} · Max. {ValueFormatter.FormatValue(reading.Maximum, reading.Unit, culture)} {ValueFormatter.FormatUnit(reading.Unit)}");
        }
    }

    private static void BridgeSingleGaps(double[] values)
    {
        for (var i = 1; i < values.Length - 1; i++)
        {
            if (double.IsNaN(values[i]) && !double.IsNaN(values[i - 1]) && !double.IsNaN(values[i + 1]))
            {
                values[i] = (values[i - 1] + values[i + 1]) / 2;
            }
        }

        // Dernier intervalle, tout juste commencé : la courbe va quand même jusqu'au bord.
        if (values.Length > 1 && double.IsNaN(values[^1]))
        {
            values[^1] = values[^2];
        }
    }

    private SensorReading? Resolve(SensorSnapshot snapshot)
    {
        // Recherche complète seulement quand la liste des capteurs change ; sinon accès direct par identifiant.
        if (snapshot.LayoutVersion != _resolvedLayout)
        {
            _resolvedLayout = snapshot.LayoutVersion;
            var resolved = WidgetItemFactory.Resolve(snapshot, Item);
            _resolvedKey = resolved?.Key;
            _capacity = resolved is null ? null : MemoryCapacity.For(snapshot, resolved, VideoMemory.Megabytes);
        }

        return _resolvedKey is { } key && snapshot.TryGetReading(key, out var reading) ? reading : null;
    }

    private static string FormatHumanized(double value, string unit, CultureInfo culture)
    {
        var (converted, convertedUnit) = ValueFormatter.Humanize(value, unit);
        var text = ValueFormatter.FormatValue(converted, convertedUnit, culture);
        var unitText = ValueFormatter.FormatUnit(convertedUnit);
        return unitText.Length == 0 || text == ValueFormatter.Unavailable ? text : $"{text} {unitText}";
    }

    private static string FormatScale(double value, string unit, CultureInfo culture)
    {
        var (converted, convertedUnit) = ValueFormatter.Humanize(value, unit);
        var text = Math.Abs(converted - Math.Round(converted)) < 1e-9
            ? converted.ToString("N0", culture)
            : ValueFormatter.FormatValue(converted, convertedUnit, culture);
        var unitText = ValueFormatter.FormatUnit(convertedUnit);
        return unitText.Length == 0 ? text : $"{text} {unitText}";
    }

    private void SetUnavailable(string reason)
    {
        ValueText = ValueFormatter.Unavailable;
        MinimumText = ValueFormatter.Unavailable;
        AverageText = ValueFormatter.Unavailable;
        MaximumText = ValueFormatter.Unavailable;
        UnitText = string.Empty;
        IsAvailable = false;
        Fraction = 0;
        _describedInToolTip = null;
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
