using PcSensorStudio.App.Appearance;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Sensors;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Settings;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Shell;

/// <summary>Entrée de la barre latérale.</summary>
public sealed record NavigationItem(string Title, string Subtitle, string Glyph, object Page);

/// <summary>
/// Fenêtre principale : navigation entre les six sections et état de la connexion.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly SensorHub _hub;
    private NavigationItem _selected;

    public MainViewModel(SensorHub hub, SettingsService settings, ThemeManager themes)
    {
        _hub = hub;

        Navigation =
        [
            new NavigationItem(
                "Widgets",
                "Catalogue des widgets à placer sur le bureau.",
                "\uE71D",
                new UpcomingSectionViewModel(
                    "Phase 2",
                    "Les widgets seront des fenêtres indépendantes, sans bordure, posées directement sur le bureau.",
                    ["Widget panoramique (barre de plusieurs capteurs)", "Jauge circulaire", "Valeur texte minimaliste", "Graphique, widget détaillé et widget personnalisé en phase 3"])),
            new NavigationItem(
                "Capteurs",
                "Toutes les mesures partagées par HWiNFO, en temps réel.",
                "\uE9D9",
                new SensorsViewModel(hub)),
            new NavigationItem(
                "Disposition",
                "Organisation des widgets sur vos écrans.",
                "\uE7F4",
                new UpcomingSectionViewModel(
                    "Phases 2 et 3",
                    "Mode édition pour déplacer et redimensionner les widgets sans risque de les bouger par accident.",
                    ["Déplacement et redimensionnement à la souris", "Verrouillage de position", "Plusieurs écrans", "Masquer temporairement tous les widgets"])),
            new NavigationItem(
                "Apparence",
                "Thème de l'application.",
                "\uE790",
                new AppearanceViewModel(themes, settings)),
            new NavigationItem(
                "Profils",
                "Sauvegarde et chargement de dispositions complètes.",
                "\uE8F1",
                new UpcomingSectionViewModel(
                    "Phase 3",
                    "Un profil enregistre les widgets, leur position, leur taille, leurs capteurs et leur apparence.",
                    ["Profils prêts à l'emploi : Minimaliste, Monitoring complet, Gaming, Bureau, Températures", "Profils personnalisés", "Export et import"])),
            new NavigationItem(
                "Paramètres",
                "Connexion à HWiNFO et actualisation.",
                "\uE713",
                new SettingsViewModel(hub, settings)),
        ];

        _selected = Navigation[1];
        _hub.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SensorHub.Status) or nameof(SensorHub.Snapshot))
            {
                OnPropertyChanged(nameof(ConnectionState));
                OnPropertyChanged(nameof(ConnectionText));
                OnPropertyChanged(nameof(ConnectionDetail));
            }
        };
    }

    public IReadOnlyList<NavigationItem> Navigation { get; }

    public NavigationItem SelectedNavigation
    {
        get => _selected;
        set
        {
            if (value is not null && SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(CurrentPage));
            }
        }
    }

    public object CurrentPage => _selected.Page;

    public SourceState ConnectionState => _hub.Status.State;

    public string ConnectionText => Palette.ShortTextOf(_hub.Status.State);

    public string ConnectionDetail => _hub.Status.IsLive && _hub.Snapshot is { } snapshot
        ? $"HWiNFO · interface {snapshot.Source.InterfaceVersion}"
        : _hub.Status.Message;
}
