using System.Collections.ObjectModel;
using System.Globalization;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Contenu d'un widget affiché sur le bureau. Chaque type de widget a son modèle et son modèle visuel
/// (voir <c>Widgets/WidgetTemplates.xaml</c>).
/// </summary>
public abstract class WidgetViewModel : ObservableObject
{
    private WidgetDefinition _definition;
    private bool _isEditMode;
    private string? _statusText;

    protected WidgetViewModel(WidgetDefinition definition)
    {
        _definition = definition;
    }

    public WidgetDefinition Definition => _definition;

    public Guid Id => _definition.Id;

    public string Name => _definition.Name;

    public double Scale => _definition.Scale;

    public double WidgetOpacity => _definition.Opacity;

    public bool IsLocked => _definition.IsLocked;

    /// <summary>Mode édition global : contour, poignée de redimensionnement, déplacement à la souris.</summary>
    public bool IsEditMode
    {
        get => _isEditMode;
        set
        {
            if (SetProperty(ref _isEditMode, value))
            {
                OnPropertyChanged(nameof(CanResize));
            }
        }
    }

    public bool CanResize => _isEditMode && !_definition.IsLocked;

    /// <summary>Message affiché quand les données de HWiNFO sont indisponibles (null quand tout va bien).</summary>
    public string? StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>Aucun capteur n'est configuré.</summary>
    public abstract bool IsEmpty { get; }

    /// <summary>Applique une nouvelle définition (nom, échelle, capteurs…).</summary>
    public void ApplyDefinition(WidgetDefinition definition)
    {
        var itemsChanged = !ReferenceEquals(_definition.Items, definition.Items);
        _definition = definition;
        if (itemsChanged)
        {
            RebuildItems();
        }

        OnPropertyChanged(string.Empty);
    }

    /// <summary>Met à jour les valeurs à partir du dernier instantané de HWiNFO.</summary>
    public void Refresh(SensorSnapshot? snapshot, SourceStatus status)
    {
        var reason = status.IsLive ? null : status.Message;
        StatusText = snapshot is null || !status.IsLive ? Palette.ShortTextOf(status.State) : null;
        if (status.State == SourceState.Starting)
        {
            StatusText = "Connexion à HWiNFO…";
        }

        RefreshValues(snapshot, reason);
    }

    /// <summary>Appelé chaque seconde (horloge).</summary>
    public virtual void Tick(DateTime now)
    {
    }

    protected abstract void RebuildItems();

    protected abstract void RefreshValues(SensorSnapshot? snapshot, string? unavailableReason);

    protected static IEnumerable<WidgetItem> SensorItems(WidgetDefinition definition) =>
        definition.Items.Where(i => i.Kind == WidgetItemKind.Sensor);
}

/// <summary>Barre panoramique : heure, puis plusieurs capteurs côte à côte.</summary>
public sealed class PanoramicWidgetViewModel : WidgetViewModel
{
    public PanoramicWidgetViewModel(WidgetDefinition definition)
        : base(definition)
    {
        RebuildItems();
    }

    public ClockValue? Clock { get; private set; }

    public ObservableCollection<WidgetValue> Values { get; } = [];

    public override bool IsEmpty => Clock is null && Values.Count == 0;

    public override void Tick(DateTime now) => Clock?.Update(now);

    protected override void RebuildItems()
    {
        Clock = Definition.Items.Any(i => i.Kind == WidgetItemKind.Clock) ? new ClockValue() : null;
        Clock?.Update(DateTime.Now);
        Values.Clear();
        foreach (var item in SensorItems(Definition))
        {
            Values.Add(new WidgetValue(item));
        }
    }

    protected override void RefreshValues(SensorSnapshot? snapshot, string? unavailableReason)
    {
        foreach (var value in Values)
        {
            value.Update(snapshot, unavailableReason);
        }
    }
}

/// <summary>Valeurs texte minimalistes, empilées.</summary>
public sealed class TextWidgetViewModel : WidgetViewModel
{
    public TextWidgetViewModel(WidgetDefinition definition)
        : base(definition)
    {
        RebuildItems();
    }

    public ObservableCollection<WidgetValue> Values { get; } = [];

    public override bool IsEmpty => Values.Count == 0;

    protected override void RebuildItems()
    {
        Values.Clear();
        foreach (var item in SensorItems(Definition))
        {
            Values.Add(new WidgetValue(item));
        }
    }

    protected override void RefreshValues(SensorSnapshot? snapshot, string? unavailableReason)
    {
        foreach (var value in Values)
        {
            value.Update(snapshot, unavailableReason);
        }
    }
}

/// <summary>Jauge circulaire d'un capteur (le premier capteur du widget).</summary>
public sealed class GaugeWidgetViewModel : WidgetViewModel
{
    private WidgetValue? _value;
    private double _fraction;
    private string _minimumText = string.Empty;
    private string _maximumText = string.Empty;

    public GaugeWidgetViewModel(WidgetDefinition definition)
        : base(definition)
    {
        RebuildItems();
    }

    public WidgetValue? Value
    {
        get => _value;
        private set => SetProperty(ref _value, value);
    }

    /// <summary>Remplissage de l'arc, entre 0 et 1.</summary>
    public double Fraction
    {
        get => _fraction;
        private set => SetProperty(ref _fraction, value);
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

    public override bool IsEmpty => _value is null;

    protected override void RebuildItems()
    {
        Value = SensorItems(Definition).FirstOrDefault() is { } item ? new WidgetValue(item) : null;
    }

    protected override void RefreshValues(SensorSnapshot? snapshot, string? unavailableReason)
    {
        if (_value is null)
        {
            return;
        }

        _value.Update(snapshot, unavailableReason);
        if (_value.Reading is { } reading && _value.IsAvailable)
        {
            var (minimum, maximum) = GaugeRange.For(reading, Definition.GaugeMinimum, Definition.GaugeMaximum);
            Fraction = GaugeRange.Fraction(reading.Value, minimum, maximum);
            var culture = CultureInfo.CurrentCulture;
            MinimumText = FormatBound(minimum, reading.Unit, culture);
            MaximumText = FormatBound(maximum, reading.Unit, culture);
        }
        else
        {
            Fraction = 0;
            MinimumText = string.Empty;
            MaximumText = string.Empty;
        }
    }

    /// <summary>Bornes de l'échelle : « 0 » et « 100 » plutôt que « 0,0 » et « 100,0 ».</summary>
    private static string FormatBound(double value, string unit, CultureInfo culture) =>
        Math.Abs(value - Math.Round(value)) < 1e-9
            ? value.ToString("N0", culture)
            : ValueFormatter.FormatValue(value, unit, culture);
}