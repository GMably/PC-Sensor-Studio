using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.History;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Contenu d'un widget affiché sur le bureau. Chaque type de widget a son modèle et son modèle visuel
/// (voir <c>Widgets/WidgetTemplates.xaml</c>).
/// </summary>
public abstract class WidgetViewModel : ObservableObject
{
    /// <summary>Nombre de points d'une courbe (un point tous les deux pixels environ).</summary>
    protected const int GraphResolution = 120;

    private WidgetDefinition _definition;
    private bool _isEditMode;
    private WidgetNotice? _notice;
    private Brush? _accentOverride;
    private Brush? _backgroundBrush;

    protected WidgetViewModel(WidgetDefinition definition)
    {
        _definition = definition;
        _accentOverride = BrushFor(definition.Appearance.Accent);
        _backgroundBrush = BrushFor(definition.Appearance.BackgroundColor);
        RebuildItems();
    }

    public WidgetDefinition Definition => _definition;

    public Guid Id => _definition.Id;

    public string Name => _definition.Name;

    public double Scale => _definition.Scale;

    public double WidgetOpacity => _definition.Opacity;

    public bool IsLocked => _definition.IsLocked;

    /// <summary>Thème propre au widget (Auto : celui de l'application).</summary>
    public WidgetTheme Theme => _definition.Appearance.Theme;

    /// <summary>Densité du fond de verre.</summary>
    public double BackgroundOpacity => _definition.Appearance.BackgroundOpacity;

    public CornerRadius Corner => new(_definition.Appearance.CornerRadius);

    /// <summary>Arrondi du contour du mode édition, un peu plus grand que celui du widget.</summary>
    public double EditRadius => (_definition.Appearance.CornerRadius * _definition.Scale) + 2;

    public Thickness BorderThickness => _definition.Appearance.ShowBorder ? new Thickness(1) : new Thickness(0);

    public FontFamily WidgetFont => FontLibrary.Resolve(_definition.Appearance.FontFamily);

    /// <summary>Couleur du fond choisie (null : fond du thème).</summary>
    public Brush? BackgroundBrush => _backgroundBrush;

    public bool HasBackgroundBrush => _backgroundBrush is not null;

    /// <summary>Le widget est un fond, à garder derrière tous les autres.</summary>
    public bool IsBackdrop => _definition.Kind == WidgetKind.Backdrop;

    /// <summary>Le widget est posé dans la barre des tâches de Windows.</summary>
    public bool IsInTaskbar => _definition.Kind == WidgetKind.Taskbar;

    /// <summary>Relit la police (celle de l'application ou la liste des polices a changé).</summary>
    internal virtual void RefreshFont() => OnPropertyChanged(nameof(WidgetFont));

    /// <summary>Durée affichée par les courbes, en texte (« 5 min »).</summary>
    public string HistoryText => DurationText(_definition.HistorySeconds);

    /// <summary>Heure, si le widget l'affiche.</summary>
    public ClockValue? Clock { get; private set; }

    /// <summary>Capteurs du widget, dans l'ordre.</summary>
    public ObservableCollection<WidgetValue> Values { get; } = [];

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

    /// <summary>
    /// Message affiché quand les capteurs sont illisibles (null : tout va bien, ou le widget n'a aucun capteur).
    /// </summary>
    public WidgetNotice? Notice
    {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    /// <summary>Aucun capteur n'est configuré.</summary>
    public virtual bool IsEmpty => Clock is null && Values.Count == 0;

    /// <summary>Texte « durée » lisible : 60 → « 1 min », 3600 → « 1 h ».</summary>
    public static string DurationText(int seconds) => seconds >= 3600 && seconds % 3600 == 0
        ? L.T("{0} h", seconds / 3600)
        : L.T("{0} min", Math.Max(1, seconds / 60));

    /// <summary>Pinceau d'une couleur « #RRVVBB » (null si vide ou invalide).</summary>
    public static Brush? BrushFor(string? color)
    {
        if (!WidgetAppearance.IsColor(color))
        {
            return null;
        }

        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    /// <summary>Applique une nouvelle définition (nom, échelle, capteurs, apparence…).</summary>
    public void ApplyDefinition(WidgetDefinition definition)
    {
        var itemsChanged = !ReferenceEquals(_definition.Items, definition.Items);
        var accentChanged = _definition.Appearance.Accent != definition.Appearance.Accent;
        _definition = definition;
        _backgroundBrush = BrushFor(definition.Appearance.BackgroundColor);
        if (accentChanged)
        {
            _accentOverride = BrushFor(definition.Appearance.Accent);
        }

        if (itemsChanged && !TrySyncItems(definition.Items))
        {
            RebuildItems();
        }
        else if (accentChanged)
        {
            foreach (var value in Values)
            {
                value.SetAccentOverride(_accentOverride);
            }
        }

        OnDefinitionApplied();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Met à jour les valeurs à partir du dernier instantané.</summary>
    /// <param name="snapshot">Capteurs.</param>
    /// <param name="hub">État de la lecture et coupures en cours.</param>
    /// <param name="simulated">Les valeurs sont inventées : le widget le signale, pour qu'on ne les prenne pas pour de vraies mesures.</param>
    public void Refresh(SensorSnapshot? snapshot, SensorHub hub, bool simulated = false)
    {
        var status = hub.Status;
        var reason = simulated || status.IsLive ? null : status.Message;
        var hwinfoLost = !simulated && hub.ExtraContact.IsLost ? hub.ExtraStatus?.Message : null;
        foreach (var value in Values)
        {
            value.Update(snapshot, reason, hwinfoLost);
        }

        // Un capteur introuvable pendant une coupure de HWiNFO vient sans doute de lui.
        Notice = Values.Count == 0 ? null
            : simulated ? WidgetNotice.Simulated
            : WidgetNotice.For(snapshot, status, hub.Contact)
                ?? (Values.Any(v => v.Reading is null)
                    ? WidgetNotice.ForHwinfo(hub.ExtraStatus, hub.ExtraContact, Values.Any(v => v.IsAvailable))
                    : null);

        OnValuesRefreshed();
    }

    /// <summary>Demande l'enregistrement de l'historique des capteurs affichés en courbe.</summary>
    public void RequestHistory(SensorHistory history)
    {
        foreach (var value in Values)
        {
            if (UsesHistory(value))
            {
                value.RequestHistory(history);
            }
        }
    }

    /// <summary>Recalcule les courbes à partir de l'historique.</summary>
    /// <param name="history">Historique des mesures.</param>
    /// <param name="now">Date actuelle (UTC).</param>
    /// <param name="interval">Temps entre deux mesures.</param>
    public void UpdateGraphs(SensorHistory history, DateTime now, TimeSpan interval)
    {
        var duration = TimeSpan.FromSeconds(_definition.HistorySeconds);
        foreach (var value in Values)
        {
            if (UsesHistory(value))
            {
                value.UpdateGraph(history, now, duration, PointCount(value, duration, interval), interval);
            }
        }
    }

    /// <summary>Courbes de valeurs inventées, à l'étape donnée.</summary>
    public void SimulateGraphs(long step, TimeSpan interval)
    {
        var duration = TimeSpan.FromSeconds(_definition.HistorySeconds);
        foreach (var value in Values)
        {
            if (UsesHistory(value))
            {
                value.SimulateGraph(step, PointCount(value, duration, interval));
            }
        }
    }

    /// <summary>Nombre de points d'une courbe.</summary>
    protected virtual int PointCount(WidgetValue value, TimeSpan duration, TimeSpan interval) => GraphResolution;

    /// <summary>Appelé chaque seconde (horloge).</summary>
    public virtual void Tick(DateTime now) => Clock?.Update(now);

    /// <summary>Ce capteur est affiché avec sa courbe.</summary>
    protected virtual bool UsesHistory(WidgetValue value) => false;

    /// <summary>Barre affichée quelle que soit l'unité.</summary>
    protected virtual bool ForceBar(WidgetItem item) => false;

    /// <summary>Le widget affiche le minimum, la moyenne et le maximum de chaque capteur.</summary>
    protected virtual bool ShowsStatistics => false;

    /// <summary>Le widget affiche l'heure (barre panoramique et widget personnalisé).</summary>
    protected virtual bool SupportsClock => false;

    /// <summary>Calculs propres au type de widget après la mise à jour des valeurs.</summary>
    protected virtual void OnValuesRefreshed()
    {
    }

    /// <summary>Les capteurs viennent d'être recréés (appelé aussi pendant la construction du modèle).</summary>
    protected virtual void OnItemsRebuilt()
    {
    }

    /// <summary>Applique la nouvelle liste d'éléments sans recréer les capteurs. Faux : il faut tout recréer.</summary>
    protected virtual bool TrySyncItems(IReadOnlyList<WidgetItem> items) => false;

    /// <summary>Une nouvelle définition vient d'être appliquée.</summary>
    protected virtual void OnDefinitionApplied()
    {
    }

    private void RebuildItems()
    {
        Clock = SupportsClock && _definition.Items.Any(i => i.Kind == WidgetItemKind.Clock) ? new ClockValue() : null;
        Clock?.Update(DateTime.Now);
        Values.Clear();
        foreach (var item in _definition.Items.Where(i => i.Kind == WidgetItemKind.Sensor))
        {
            var value = new WidgetValue(item) { ForceBar = ForceBar(item), ShowsStatistics = ShowsStatistics };
            value.SetAccentOverride(_accentOverride);
            Values.Add(value);
        }

        OnItemsRebuilt();
        OnPropertyChanged(nameof(Clock));
        OnPropertyChanged(nameof(IsEmpty));
    }
}

/// <summary>Barre panoramique : heure, puis plusieurs capteurs côte à côte.</summary>
public sealed class PanoramicWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    protected override bool SupportsClock => true;
}

/// <summary>Valeurs texte minimalistes, empilées.</summary>
public sealed class TextWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition);

/// <summary>Valeurs côte à côte dans la barre des tâches de Windows.</summary>
public sealed class TaskbarWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition);

/// <summary>Courbes : une par capteur, sur la durée choisie.</summary>
public sealed class GraphWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    protected override bool UsesHistory(WidgetValue value) => true;
}

/// <summary>Fiche détaillée : valeur, minimum, moyenne, maximum et petite courbe pour chaque capteur.</summary>
public sealed class DetailedWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    protected override bool UsesHistory(WidgetValue value) => true;

    protected override bool ShowsStatistics => true;
}

/// <summary>Widget personnalisé : chaque capteur a son propre affichage (valeur, barre ou courbe).</summary>
public sealed class CustomWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    protected override bool SupportsClock => true;

    protected override bool UsesHistory(WidgetValue value) => value.IsGraphDisplay;

    protected override bool ForceBar(WidgetItem item) => item.Display == WidgetItemDisplay.Bar;
}

/// <summary>Jauge circulaire d'un capteur (le premier capteur du widget).</summary>
public sealed class GaugeWidgetViewModel : WidgetViewModel
{
    private double _fraction;
    private string _minimumText = string.Empty;
    private string _maximumText = string.Empty;

    public GaugeWidgetViewModel(WidgetDefinition definition)
        : base(definition)
    {
    }

    /// <summary>Capteur affiché (le premier du widget).</summary>
    public WidgetValue? Value => Values.Count > 0 ? Values[0] : null;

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

    public override bool IsEmpty => Value is null;

    protected override void OnValuesRefreshed()
    {
        if (Value is { Reading: { } reading, IsAvailable: true })
        {
            var (minimum, maximum) = GaugeRange.For(reading, Definition.GaugeMinimum, Definition.GaugeMaximum ?? Value.Capacity);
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
