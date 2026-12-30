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

    /// <summary>Courbes : évolution de chaque capteur sur une durée choisie.</summary>
    Graph,

    /// <summary>Fiche détaillée : valeur actuelle, minimum, moyenne et maximum, avec une petite courbe.</summary>
    Detailed,

    /// <summary>Widget libre : chaque capteur choisit son affichage (valeur, barre ou courbe).</summary>
    Custom,

    /// <summary>Panneau : capteurs, textes, dates et courbes placés librement dans un même cadre.</summary>
    Panel,

    /// <summary>Fond : un simple rectangle, toujours derrière les autres widgets.</summary>
    Backdrop,

    /// <summary>Volume de Windows : une barre qui se règle à la molette.</summary>
    Volume,

    /// <summary>Valeurs côte à côte, posées dans la barre des tâches de Windows.</summary>
    Taskbar,
}

/// <summary>Affichage d'un capteur dans un widget personnalisé.</summary>
public enum WidgetItemDisplay
{
    /// <summary>Valeur en chiffres.</summary>
    Value,

    /// <summary>Valeur avec une barre de remplissage.</summary>
    Bar,

    /// <summary>Valeur avec sa courbe.</summary>
    Graph,
}

/// <summary>Thème d'un widget.</summary>
public enum WidgetTheme
{
    /// <summary>Le même thème que l'application.</summary>
    Auto,

    Dark,

    Light,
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

    /// <summary>Texte fixe (panneaux seulement).</summary>
    Text,
}

/// <summary>
/// Élément affiché dans un widget : un capteur (avec son libellé) ou l'horloge.
/// </summary>
public sealed record WidgetItem
{
    public WidgetItemKind Kind { get; init; } = WidgetItemKind.Sensor;

    /// <summary>Identifiant stable du relevé (forme texte de <see cref="Sensors.ReadingKey"/>).</summary>
    public string? Sensor { get; init; }

    /// <summary>Libellé affiché (ou le texte lui-même, pour un texte fixe). Vide : le libellé du capteur est utilisé.</summary>
    public string? Label { get; init; }

    /// <summary>
    /// Nom d'origine du composant, mémorisé pour retrouver le capteur si son identifiant change
    /// (matériel déplacé, widget créé quand les capteurs venaient de HWiNFO).
    /// </summary>
    public string? DeviceHint { get; init; }

    /// <summary>Libellé d'origine du relevé, mémorisé pour la même raison.</summary>
    public string? LabelHint { get; init; }

    /// <summary>Affichage du capteur (widgets personnalisés et panneaux seulement).</summary>
    public WidgetItemDisplay Display { get; init; }

    /// <summary>Place et présentation dans un panneau (vide pour les autres types de widgets).</summary>
    public PanelElement? Panel { get; init; }

    public static WidgetItem Clock() => new() { Kind = WidgetItemKind.Clock };
}

/// <summary>
/// Description complète d'un widget, enregistrée dans le fichier des widgets.
/// </summary>
public sealed record WidgetDefinition
{
    public const double MinScale = 0.5;
    public const double MaxScale = 3.0;

    /// <summary>Durées proposées pour les courbes, en secondes.</summary>
    public static readonly IReadOnlyList<int> HistoryDurations = [60, 300, 600, 900, 1800, 3600];

    /// <summary>Nombre maximal d'éléments dans un widget.</summary>
    public const int MaxItems = 32;

    /// <summary>Longueur maximale d'un nom ou d'un libellé.</summary>
    public const int MaxTextLength = 80;

    public Guid Id { get; init; } = Guid.NewGuid();

    public WidgetKind Kind { get; init; }

    /// <summary>Nom du widget, affiché en mode édition et dans la liste des widgets.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Position du coin supérieur gauche, en pixels de l'écran (coordonnées du bureau virtuel, qui peuvent être
    /// négatives pour un écran placé à gauche de l'écran principal). Vide : widget centré à sa première apparition
    /// (dans la barre des tâches : toujours à côté de l'horloge).
    /// </summary>
    public int? Left { get; init; }

    /// <summary>Position du coin supérieur gauche, en pixels de l'écran.</summary>
    public int? Top { get; init; }

    /// <summary>
    /// Écran du widget de la barre des tâches : 1 pour le principal, puis les autres de gauche à droite ; 0 pour tous.
    /// Un écran débranché ne change pas ce choix.
    /// </summary>
    public int TaskbarScreen { get; init; } = 1;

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

    /// <summary>Largeur à 100 % (panneaux, fonds et volume ; les autres widgets s'adaptent à leur contenu).</summary>
    public double? Width { get; init; }

    /// <summary>Hauteur à 100 % (panneaux, fonds et volume).</summary>
    public double? Height { get; init; }

    /// <summary>Éléments affichés, dans l'ordre.</summary>
    public IReadOnlyList<WidgetItem> Items { get; init; } = [];

    /// <summary>Minimum de la jauge. Vide : déterminé selon l'unité.</summary>
    public double? GaugeMinimum { get; init; }

    /// <summary>Maximum de la jauge. Vide : déterminé selon l'unité et les valeurs observées.</summary>
    public double? GaugeMaximum { get; init; }

    /// <summary>Durée affichée par les courbes, en secondes.</summary>
    public int HistorySeconds { get; init; } = 300;

    /// <summary>Couleurs, police, fond, arrondi.</summary>
    public WidgetAppearance Appearance { get; init; } = new();

    /// <summary>Le même widget avec la police de l'application partout, y compris pour les éléments d'un panneau qui avaient la leur.</summary>
    public WidgetDefinition WithAppFont() => this with
    {
        Appearance = Appearance with { FontFamily = null },
        Items = [.. Items.Select(i => i.Panel is { FontFamily: not null } panel ? i with { Panel = panel with { FontFamily = null } } : i)],
    };

    /// <summary>Ramène chaque valeur dans un intervalle valide.</summary>
    public WidgetDefinition Normalize() => NormalizeCommon().NormalizePanel();

    private WidgetDefinition NormalizePanel()
    {
        switch (Kind)
        {
            case WidgetKind.Panel:
                var width = PanelLayout.CleanWidth(Width);
                var (items, height) = PanelLayout.Place(Items, width, PanelLayout.CleanHeight(Height));
                return this with { Width = width, Height = height, Items = items };

            case WidgetKind.Backdrop:
                // Un fond n'a ni contenu ni échelle : il est étiré directement à la taille voulue. Il ne peut pas être
                // une fenêtre ordinaire, qui passerait devant les panneaux au premier clic.
                return this with
                {
                    Width = PanelLayout.CleanWidth(Width),
                    Height = PanelLayout.CleanHeight(Height),
                    Scale = 1.0,
                    Items = [],
                    Layer = Layer == WidgetLayer.Normal ? WidgetLayer.Desktop : Layer,
                };

            case WidgetKind.Volume:
                // Il se règle à la souris : les clics ne peuvent pas le traverser.
                return this with
                {
                    Width = PanelLayout.CleanWidth(Width),
                    Height = PanelLayout.CleanHeight(Height ?? PanelLayout.VolumeHeight),
                    Items = [],
                    ClickThrough = false,
                };

            case WidgetKind.Taskbar:
                // Sous les autres fenêtres, il serait caché par la barre.
                return this with { Layer = WidgetLayer.Topmost };

            default:
                return this;
        }
    }

    private WidgetDefinition NormalizeCommon() => this with
    {
        Kind = Enum.IsDefined(Kind) ? Kind : WidgetKind.Text,
        Layer = Enum.IsDefined(Layer) ? Layer : WidgetLayer.Desktop,
        Name = CleanText(Name) ?? "Widget",
        TaskbarScreen = TaskbarScreen >= 0 ? TaskbarScreen : 1,
        Scale = double.IsFinite(Scale) ? Math.Clamp(Math.Round(Scale, 2), MinScale, MaxScale) : 1.0,
        Opacity = double.IsFinite(Opacity) ? Math.Clamp(Opacity, 0.2, 1.0) : 1.0,
        Items = Items?.Where(i => i is not null).Take(MaxItems).Select(NormalizeItem).ToList() ?? [],
        GaugeMinimum = GaugeMinimum is { } min && double.IsFinite(min) ? min : null,
        GaugeMaximum = GaugeMaximum is { } max && double.IsFinite(max) && (GaugeMinimum is not { } low || max > low) ? max : null,
        HistorySeconds = HistoryDurations.Contains(HistorySeconds) ? HistorySeconds : 300,
        Appearance = (Appearance ?? new WidgetAppearance()).Normalize(),
    };

    /// <summary>Texte nettoyé : sans caractères de contrôle, sans espaces autour, longueur limitée. Vide : null.</summary>
    public static string? CleanText(string? text) => CleanText(text, MaxTextLength);

    /// <summary>Texte nettoyé, limité à <paramref name="maxLength"/> caractères. Vide : null.</summary>
    public static string? CleanText(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var cleaned = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (cleaned.Length > maxLength)
        {
            cleaned = cleaned[..maxLength].TrimEnd();
        }

        return cleaned.Length == 0 ? null : cleaned;
    }

    private static WidgetItem NormalizeItem(WidgetItem item) => item with
    {
        Kind = Enum.IsDefined(item.Kind) ? item.Kind : WidgetItemKind.Sensor,
        Display = Enum.IsDefined(item.Display) ? item.Display : WidgetItemDisplay.Value,
        Label = CleanText(item.Label),
        Sensor = item.Sensor is { Length: <= 64 } ? item.Sensor : null,
        DeviceHint = CleanText(item.DeviceHint),
        LabelHint = CleanText(item.LabelHint),
    };
}

/// <summary>
/// Apparence d'un widget. Les valeurs par défaut donnent le style « verre » de l'application.
/// </summary>
public sealed record WidgetAppearance
{
    public const double DefaultCornerRadius = 18;
    public const double MaxCornerRadius = 32;

    /// <summary>Couleurs d'accent proposées : cyan, bleu, violet, vert, orange, rose.</summary>
    public static readonly IReadOnlyList<string> AccentColors = ["#4FD1E8", "#5B8CFF", "#A78BFA", "#3FCF7A", "#F5A340", "#EC6AAE"];

    /// <summary>Thème du widget (le même que l'application par défaut).</summary>
    public WidgetTheme Theme { get; init; }

    /// <summary>Couleur d'accent au format « #RRVVBB ». Vide : couleur de la catégorie de chaque capteur.</summary>
    public string? Accent { get; init; }

    /// <summary>Police des valeurs. Vide : police de l'application.</summary>
    public string? FontFamily { get; init; }

    /// <summary>Densité du fond de verre (0 : aucun fond, seulement le texte ; 1 : fond normal).</summary>
    public double BackgroundOpacity { get; init; } = 1.0;

    /// <summary>Couleur du fond « #RRVVBB » (panneaux, fonds et volume). Vide : celle du thème.</summary>
    public string? BackgroundColor { get; init; }

    /// <summary>Arrondi des coins, en pixels.</summary>
    public double CornerRadius { get; init; } = DefaultCornerRadius;

    /// <summary>Fin liseré autour du widget.</summary>
    public bool ShowBorder { get; init; } = true;

    public WidgetAppearance Normalize() => this with
    {
        Theme = Enum.IsDefined(Theme) ? Theme : WidgetTheme.Auto,
        Accent = IsColor(Accent) ? Accent!.ToUpperInvariant() : null,
        FontFamily = WidgetDefinition.CleanText(FontFamily),
        BackgroundColor = IsColor(BackgroundColor) ? BackgroundColor!.ToUpperInvariant() : null,
        BackgroundOpacity = double.IsFinite(BackgroundOpacity) ? Math.Clamp(Math.Round(BackgroundOpacity, 2), 0, 1) : 1.0,
        CornerRadius = double.IsFinite(CornerRadius) ? Math.Clamp(Math.Round(CornerRadius), 0, MaxCornerRadius) : DefaultCornerRadius,
    };

    /// <summary>Vrai pour une couleur « #RRVVBB ».</summary>
    public static bool IsColor(string? text) =>
        text is { Length: 7 } && text[0] == '#' && text.AsSpan(1).ContainsAnyExcept("0123456789ABCDEFabcdef") is false;
}
