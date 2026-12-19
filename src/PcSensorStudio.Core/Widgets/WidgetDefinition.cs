namespace PcSensorStudio.Core.Widgets;

/// <summary>Type de widget.</summary>
public enum WidgetKind
{
    /// <summary>Barre horizontale regroupant l'heure et plusieurs capteurs.</summary>
    Panoramic,

    /// <summary>Jauge circulaire d'un capteur.</summary>
    Gauge,

    /// <summary>Affichage minimaliste d'une ou plusieurs valeurs.</summary>
    Text,
}

/// <summary>Position du widget par rapport aux autres fenêtres.</summary>
public enum WidgetLayer
{
    /// <summary>Posé sur le bureau : toujours sous les autres fenêtres.</summary>
    Desktop,

    /// <summary>Comme une fenêtre ordinaire : passe devant quand on clique dessus.</summary>
    Normal,

    /// <summary>Toujours au premier plan.</summary>
    Topmost,
}

/// <summary>Nature d'un élément de widget.</summary>
public enum WidgetItemKind
{
    /// <summary>Valeur d'un capteur.</summary>
    Sensor,

    /// <summary>Heure et date du système.</summary>
    Clock,
}

/// <summary>
/// Élément affiché dans un widget : un capteur (avec son libellé) ou l'horloge.
/// </summary>
public sealed record WidgetItem
{
    public WidgetItemKind Kind { get; init; } = WidgetItemKind.Sensor;

    /// <summary>Identifiant stable du relevé (forme texte de <see cref="Sensors.ReadingKey"/>).</summary>
    public string? Sensor { get; init; }

    /// <summary>Libellé affiché. Vide : le libellé du capteur est utilisé.</summary>
    public string? Label { get; init; }

    /// <summary>
    /// Nom d'origine du composant, mémorisé pour retrouver le capteur si son identifiant change
    /// (mise à jour de HWiNFO, matériel déplacé).
    /// </summary>
    public string? DeviceHint { get; init; }

    /// <summary>Libellé d'origine du relevé, mémorisé pour la même raison.</summary>
    public string? LabelHint { get; init; }

    public static WidgetItem Clock() => new() { Kind = WidgetItemKind.Clock };
}

/// <summary>
/// Description complète d'un widget, enregistrée dans le fichier des widgets.
/// </summary>
public sealed record WidgetDefinition
{
    public const double MinScale = 0.5;
    public const double MaxScale = 3.0;

    public Guid Id { get; init; } = Guid.NewGuid();

    public WidgetKind Kind { get; init; }

    /// <summary>Nom du widget, affiché en mode édition et dans la liste des widgets.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Position du coin supérieur gauche, en pixels de l'écran (coordonnées du bureau virtuel, qui peuvent être
    /// négatives pour un écran placé à gauche de l'écran principal). Vide : widget centré à sa première apparition.
    /// </summary>
    public int? Left { get; init; }

    /// <summary>Position du coin supérieur gauche, en pixels de l'écran.</summary>
    public int? Top { get; init; }

    /// <summary>Échelle d'affichage (1 = taille normale).</summary>
    public double Scale { get; init; } = 1.0;

    public bool IsVisible { get; init; } = true;

    /// <summary>Position verrouillée : le widget ne peut pas être déplacé ni redimensionné, même en mode édition.</summary>
    public bool IsLocked { get; init; }

    public WidgetLayer Layer { get; init; } = WidgetLayer.Desktop;

    /// <summary>Les clics traversent le widget (vers le bureau ou la fenêtre en dessous), sauf en mode édition.</summary>
    public bool ClickThrough { get; init; }

    /// <summary>Opacité globale du widget (0,2 à 1).</summary>
    public double Opacity { get; init; } = 1.0;

    /// <summary>Éléments affichés, dans l'ordre.</summary>
    public IReadOnlyList<WidgetItem> Items { get; init; } = [];

    /// <summary>Minimum de la jauge. Vide : déterminé selon l'unité.</summary>
    public double? GaugeMinimum { get; init; }

    /// <summary>Maximum de la jauge. Vide : déterminé selon l'unité et les valeurs observées.</summary>
    public double? GaugeMaximum { get; init; }

    /// <summary>Ramène chaque valeur dans un intervalle valide.</summary>
    public WidgetDefinition Normalize() => this with
    {
        Kind = Enum.IsDefined(Kind) ? Kind : WidgetKind.Text,
        Layer = Enum.IsDefined(Layer) ? Layer : WidgetLayer.Desktop,
        Name = string.IsNullOrWhiteSpace(Name) ? "Widget" : Name.Trim(),
        Scale = double.IsFinite(Scale) ? Math.Clamp(Math.Round(Scale, 2), MinScale, MaxScale) : 1.0,
        Opacity = double.IsFinite(Opacity) ? Math.Clamp(Opacity, 0.2, 1.0) : 1.0,
        Items = Items?.Where(i => i is not null).ToList() ?? [],
    };
}
