using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.History;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Panneau : capteurs, textes, dates et courbes placés librement dans un cadre de taille fixe.</summary>
public sealed class PanelWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    /// <summary>Éléments du panneau, dans l'ordre de dessin (le dernier est au-dessus).</summary>
    public ObservableCollection<PanelElementViewModel> Elements { get; } = [];

    public double PanelWidth => PanelLayout.CleanWidth(Definition.Width);

    public double PanelHeight => PanelLayout.CleanHeight(Definition.Height);

    /// <summary>Contact perdu avec HWiNFO : un message sur le panneau, s'il est assez grand pour le contenir.</summary>
    public bool ShowsLoss => Notice is { IsLoss: true } && PanelWidth >= 150 && PanelHeight >= 44;

    /// <summary>Autre message, ou petit panneau : une simple icône, avec le texte dans son infobulle.</summary>
    public bool ShowsIcon => Notice is not null && !ShowsLoss;

    public override bool IsEmpty => Elements.Count == 0;

    /// <summary>La place réelle d'un élément a changé (texte plus long, déplacement).</summary>
    internal event EventHandler? BoundsChanged;

    internal void ReportBoundsChanged() => BoundsChanged?.Invoke(this, EventArgs.Empty);

    public override void Tick(DateTime now)
    {
        foreach (var element in Elements)
        {
            element.UpdateClock(now);
        }
    }

    internal override void RefreshFont()
    {
        base.RefreshFont();
        foreach (var element in Elements)
        {
            element.RefreshAppearance();
        }
    }

    protected override bool UsesHistory(WidgetValue value) => value.IsGraphDisplay;

    protected override bool ForceBar(WidgetItem item) => item.Display == WidgetItemDisplay.Bar;

    protected override void OnItemsRebuilt()
    {
        Elements.Clear();
        var sensor = 0;
        foreach (var item in Definition.Items)
        {
            Elements.Add(new PanelElementViewModel(this, item, item.Kind == WidgetItemKind.Sensor ? Values[sensor++] : null));
        }
    }

    /// <summary>
    /// Déplacer ou mettre en forme un élément ne recrée pas les autres : un déplacement à la souris reste fluide et
    /// les courbes gardent leurs points.
    /// </summary>
    protected override bool TrySyncItems(IReadOnlyList<WidgetItem> items)
    {
        if (items.Count != Elements.Count || !items.Select(Identity).SequenceEqual(Elements.Select(e => Identity(e.Item))))
        {
            return false;
        }

        for (var i = 0; i < items.Count; i++)
        {
            Elements[i].Apply(items[i]);
        }

        return true;

        static (WidgetItemKind, string?, WidgetItemDisplay, string?, string?) Identity(WidgetItem item) =>
            (item.Kind, item.Sensor, item.Display, item.DeviceHint, item.LabelHint);
    }

    protected override void OnDefinitionApplied()
    {
        foreach (var element in Elements)
        {
            element.RefreshAppearance();
        }
    }

    protected override void OnValuesRefreshed()
    {
        foreach (var element in Elements)
        {
            element.UpdateValue();
        }

        OnPropertyChanged(nameof(ShowsLoss));
        OnPropertyChanged(nameof(ShowsIcon));
    }

    protected override int PointCount(WidgetValue value, TimeSpan duration, TimeSpan interval)
    {
        // Un point tous les deux pixels, mais jamais plus d'un point par mesure : assez serré pour montrer les petits
        // pics, assez large pour qu'ils restent lisibles.
        var width = Elements.FirstOrDefault(e => ReferenceEquals(e.Value, value))?.Layout.Width ?? PanelWidth;
        return (int)Math.Clamp(Math.Min(width / 2, duration / interval), 12, 300);
    }

    protected override void UpdateGraph(WidgetValue value, SensorHistory history, DateTime now, TimeSpan duration, TimeSpan interval)
    {
        var points = PointCount(value, duration, interval);

        // Les intervalles commencent toujours aux mêmes instants : le relief avance sans se déformer.
        var step = duration.Ticks / points;
        var end = new DateTime(((now.Ticks / step) + 1) * step, now.Kind);
        value.UpdateGraph(history, end, duration, points, keepPeaks: true);
    }
}

/// <summary>Fond : rectangle de la couleur du thème ou d'une couleur choisie, derrière les autres widgets.</summary>
public sealed class BackdropWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    public double PanelWidth => PanelLayout.CleanWidth(Definition.Width);

    public double PanelHeight => PanelLayout.CleanHeight(Definition.Height);

    public override bool IsEmpty => false;
}

/// <summary>Élément d'un panneau : valeur, courbe ou barre d'un capteur, texte fixe, heure ou date.</summary>
public sealed class PanelElementViewModel : ObservableObject
{
    private readonly PanelWidgetViewModel _panel;
    private string _text = string.Empty;
    private Brush? _customBrush;

    public PanelElementViewModel(PanelWidgetViewModel panel, WidgetItem item, WidgetValue? value)
    {
        _panel = panel;
        Item = item;
        Value = value;
        ApplyScale();
        _customBrush = FindCustomBrush();
        UpdateText(DateTime.Now);
    }

    public WidgetItem Item { get; private set; }

    public PanelElement Layout => Item.Panel ?? new PanelElement();

    /// <summary>Valeur du capteur (null pour un texte ou une date).</summary>
    public WidgetValue? Value { get; }

    public bool IsGraph => Value is { IsGraphDisplay: true };

    public bool IsBar => Value is { IsBarDisplay: true };

    public bool IsText => !IsGraph && !IsBar;

    /// <summary>Texte complet affiché, avec les textes avant et après la valeur.</summary>
    public string Text
    {
        get => _text;
        private set => SetProperty(ref _text, value);
    }

    /// <summary>Largeur imposée (courbe, barre) ; NaN pour un texte, qui prend la place qu'il lui faut.</summary>
    public double FixedWidth => IsText ? double.NaN : Layout.Width;

    public double FixedHeight => IsText ? double.NaN : Layout.Height;

    public FontWeight Weight => Layout.Bold ? FontWeights.Bold : FontWeights.Normal;

    public FontFamily Font => Layout.FontFamily is { } name ? FontLibrary.Resolve(name) : _panel.WidgetFont;

    public PanelTone Tone => Layout.Tone;

    /// <summary>Couleur libre de l'élément ou accent choisi pour le widget ; null : couleur du thème.</summary>
    public Brush? CustomBrush => _customBrush;

    public bool HasCustomBrush => _customBrush is not null;

    /// <summary>Place réelle dans le panneau, mesurée à l'affichage.</summary>
    public Rect Bounds { get; private set; }

    internal void ReportBounds(Rect bounds)
    {
        if (Bounds != bounds)
        {
            Bounds = bounds;
            _panel.ReportBoundsChanged();
        }
    }

    internal void Apply(WidgetItem item)
    {
        if (item != Item)
        {
            Item = item;
            ApplyScale();
            UpdateText(DateTime.Now);
            RefreshAppearance();
        }
    }

    /// <summary>Relit tout ce qui dépend de l'apparence (élément, widget, polices).</summary>
    internal void RefreshAppearance()
    {
        _customBrush = FindCustomBrush();
        OnPropertyChanged(string.Empty);
    }

    internal void UpdateClock(DateTime now)
    {
        if (Item.Kind == WidgetItemKind.Clock)
        {
            UpdateText(now);
        }
    }

    internal void UpdateValue()
    {
        if (Item.Kind == WidgetItemKind.Sensor)
        {
            UpdateText(DateTime.Now);
        }
    }

    private void ApplyScale()
    {
        if (Value is not null)
        {
            Value.ScaleOverride = (Layout.ScaleMinimum, Layout.ScaleMaximum);
        }
    }

    private void UpdateText(DateTime now)
    {
        var culture = CultureInfo.CurrentCulture;
        Text = Item.Kind switch
        {
            WidgetItemKind.Clock => PanelText.ForClock(Layout, now, culture),
            WidgetItemKind.Text => Item.Label ?? "Texte",
            _ => PanelText.ForSensor(Layout, Value is { IsAvailable: true, Reading: { } reading } ? reading.Value : null, Value?.Reading?.Unit ?? string.Empty, culture),
        };
    }

    private Brush? FindCustomBrush() =>
        WidgetViewModel.BrushFor(Layout.Color ?? (Layout.Tone == PanelTone.Accent ? _panel.Definition.Appearance.Accent : null));
}
