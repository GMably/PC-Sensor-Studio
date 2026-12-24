using PcSensorStudio.App.Appearance;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Profiles;
using PcSensorStudio.App.Sensors;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Settings;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Shell;

/// <summary>Entrée de la barre latérale.</summary>
public sealed record NavigationItem(string Title, string Subtitle, string Glyph, object Page);

/// <summary>
/// Fenêtre principale : navigation entre les six sections et état de la connexion.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly SensorHub _hub;
    private NavigationItem _selected;

    public MainViewModel(SensorHub hub, CombinedSensorSource sensors, HardwareSensorSource source, DriverSetup driverSetup, SettingsService settings, ThemeManager themes, WidgetManager widgets, StartupRegistration startup, AppUpdater updater, Action<string?> changeLanguage)
    {
        _hub = hub;

        Navigation =
        [
            new NavigationItem(
                L.T("Widgets"),
                L.T("Catalogue, liste et éditeur des widgets du bureau."),
                "\uE71D",
                new WidgetsViewModel(widgets, hub)),

            new NavigationItem(
                L.T("Capteurs"),
                L.T("Toutes les mesures du PC, en temps réel."),
                "\uE9D9",
                new SensorsViewModel(hub, widgets)),
            new NavigationItem(
                L.T("Disposition"),
                L.T("Emplacement des widgets sur vos écrans."),
                "\uE7F4",
                new LayoutViewModel(widgets)),

            new NavigationItem(
                L.T("Apparence"),
                L.T("Thème de l'application et apparence des widgets."),
                "\uE790",
                new AppearanceViewModel(themes, settings, widgets)),
            new NavigationItem(
                L.T("Profils"),
                L.T("Sauvegarde, chargement et partage de dispositions complètes."),
                "\uE8F1",
                new ProfilesViewModel(widgets, hub, themes, settings, new JsonProfileStore(AppPaths.ProfilesDirectory))),
            new NavigationItem(
                L.T("Paramètres"),
                L.T("Langue, mise à jour, lecture des capteurs et démarrage."),
                "\uE713",
                new SettingsViewModel(hub, sensors, new DriverViewModel(source, driverSetup, settings), settings, startup, updater, changeLanguage)),
        ];

        // Sans widget, on commence par le catalogue ; sinon par la liste des capteurs.
        _selected = widgets.Widgets.Count == 0 ? Navigation[0] : Navigation[1];
        _hub.PropertyChanged += OnHubPropertyChanged;
    }

    /// <summary>Libère les sections (abonnements aux mises à jour) quand la fenêtre est fermée.</summary>
    public void Dispose()
    {
        _hub.PropertyChanged -= OnHubPropertyChanged;
        foreach (var item in Navigation)
        {
            (item.Page as IDisposable)?.Dispose();
        }
    }

    private void OnHubPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SensorHub.Status) or nameof(SensorHub.Snapshot))
        {
            OnPropertyChanged(nameof(ConnectionState));
            OnPropertyChanged(nameof(ConnectionText));
            OnPropertyChanged(nameof(ConnectionDetail));
        }
    }

    public IReadOnlyList<NavigationItem> Navigation { get; }

    /// <summary>Affiche la section Widgets avec l'éditeur du widget demandé.</summary>
    public void OpenEditor(Guid id)
    {
        SelectedNavigation = Navigation[0];
        (Navigation[0].Page as WidgetsViewModel)?.Edit(id);
    }

    /// <summary>Affiche la section Paramètres.</summary>
    public void OpenSettings() => SelectedNavigation = Navigation[^1];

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

    public string ConnectionDetail => _hub.Status.Message;
}
