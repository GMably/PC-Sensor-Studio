using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Shell;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.App.Windowing;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.HWiNFO;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App;

/// <summary>
/// Point d'entrée : une seule copie par session, lecture de HWiNFO, widgets, icône près de l'horloge et
/// fenêtre principale (créée à la demande et libérée à sa fermeture).
/// </summary>
/// <remarks>
/// Lancé avec <c>--background</c> (démarrage de Windows), l'application démarre sans fenêtre : seuls les widgets
/// et l'icône apparaissent. Fermer la fenêtre principale ne quitte pas l'application ; « Quitter » dans le menu
/// de l'icône l'arrête.
/// </remarks>
public partial class App : Application
{
    private SingleInstance? _instance;
    private SettingsService? _settings;
    private ThemeManager? _themes;
    private HwinfoSensorSource? _source;
    private SensorHub? _hub;
    private WidgetManager? _widgets;
    private StartupRegistration? _startup;
    private TrayIcon? _tray;
    private Shell.MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private bool _exiting;
    private readonly SharingAlertTracker _sharingAlerts = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var background = e.Args.Any(a => string.Equals(a, StartupRegistration.BackgroundArgument, StringComparison.OrdinalIgnoreCase));
        _instance = SingleInstance.TryAcquire(askToShow: !background);
        if (_instance is null)
        {
            // Une autre copie tourne déjà : elle affiche sa fenêtre, celle-ci s'arrête.
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error("Exception non gérée.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("Exception de tâche non observée.", args.Exception);
            args.SetObserved();
        };

        AppLog.Info(background ? "Démarrage de PC Sensor Studio (arrière-plan)." : "Démarrage de PC Sensor Studio.");

        _settings = new SettingsService(new JsonSettingsStore(AppPaths.SettingsFile));
        _themes = new ThemeManager();
        _themes.Apply(_settings.Current.Theme);

        _source = new HwinfoSensorSource(TimeSpan.FromMilliseconds(_settings.Current.RefreshIntervalMs));
        _source.StatusChanged += (_, status) => AppLog.Info($"HWiNFO : {status.State} — {status.Message}");
        _hub = new SensorHub(_source, Dispatcher);
        _hub.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SensorHub.Status))
            {
                UpdateTrayToolTip();
                NotifySharingChange();
            }
        };

        _startup = new StartupRegistration();
        _startup.RefreshPath();

        _widgets = new WidgetManager(new JsonWidgetStore(AppPaths.WidgetsFile), _hub, _settings);
        WidgetMenu.OpenMainWindow = ShowMainWindow;
        WidgetMenu.EditWidget = ShowWidgetEditor;

        CreateTrayIcon();
        _instance.ListenForShowRequests(Dispatcher, ShowMainWindow);
        SessionEnding += (_, _) => _widgets.SaveNow();

        _source.Start();
        _widgets.Start();

        // Le démarrage (lecture des fichiers, création des fenêtres) laisse beaucoup d'objets temporaires.
        MemoryRelief.Schedule(Dispatcher, TimeSpan.FromSeconds(15));
        MemoryRelief.SetMaintenance(Dispatcher, enabled: true);

        // Sans icône près de l'horloge, l'application ne serait plus accessible : la fenêtre s'ouvre toujours.
        if (!background || _tray is not { IsCreated: true })
        {
            ShowMainWindow();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        _widgets?.Dispose();
        _mainViewModel?.Dispose();
        _tray?.Dispose();
        _hub?.Dispose();
        _source?.Dispose();
        if (_instance is not null)
        {
            AppLog.Info("Arrêt de PC Sensor Studio.");
            _instance.Dispose();
        }

        base.OnExit(e);
    }

    /// <summary>Affiche la fenêtre principale sur l'éditeur d'un widget.</summary>
    private void ShowWidgetEditor(Guid id)
    {
        ShowMainWindow();
        _mainViewModel?.OpenEditor(id);
    }

    /// <summary>Affiche la fenêtre principale (la crée si elle a été fermée).</summary>
    private void ShowMainWindow()
    {
        if (_exiting || _hub is null || _settings is null || _themes is null || _widgets is null || _startup is null)
        {
            return;
        }

        if (_mainWindow is null)
        {
            // Fenêtre ouverte : l'utilisateur s'en sert, pas de ménage régulier.
            MemoryRelief.SetMaintenance(Dispatcher, enabled: false);
            _mainViewModel = new MainViewModel(_hub, _settings, _themes, _widgets, _startup);
            _mainWindow = new Shell.MainWindow(_themes) { DataContext = _mainViewModel };
            _mainWindow.Closed += OnMainWindowClosed;
            MainWindow = _mainWindow;
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        // La fenêtre et ses données sont libérées : elles seront recréées à la prochaine ouverture.
        _mainViewModel?.Dispose();
        _mainViewModel = null;
        _mainWindow = null;
        MainWindow = null;

        if (_exiting)
        {
            return;
        }

        MemoryRelief.Schedule(Dispatcher, TimeSpan.FromSeconds(3));
        MemoryRelief.SetMaintenance(Dispatcher, enabled: true);

        if (_tray is not { IsCreated: true })
        {
            Shutdown();
            return;
        }

        if (_settings is { Current.BackgroundHintShown: false })
        {
            _tray.ShowNotification(
                "PC Sensor Studio reste ouvert",
                "Les widgets restent affichés. Pour rouvrir la fenêtre ou quitter, utilisez l'icône près de l'horloge.");
            _settings.Update(s => s with { BackgroundHintShown = true });
        }
    }

    private void ExitApplication()
    {
        _exiting = true;
        Shutdown();
    }

    private void CreateTrayIcon()
    {
        var resource = GetResourceStream(new Uri("pack://application:,,,/Assets/AppIcon.ico"));
        if (resource is null)
        {
            AppLog.Error("Icône de l'application introuvable.");
            return;
        }

        using (var stream = resource.Stream)
        {
            _tray = new TrayIcon(stream);
        }

        _tray.Activated += (_, _) => ShowMainWindow();
        _tray.MenuFactory = CreateTrayMenu;
        UpdateTrayToolTip();
    }

    private ContextMenu CreateTrayMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "PC Sensor Studio", Style = (Style)FindResource("MenuHeaderItem") });
        menu.Items.Add(MenuEntry("Ouvrir PC Sensor Studio", "\uE80F", ShowMainWindow));
        menu.Items.Add(new Separator());

        if (_widgets is { } widgets)
        {
            menu.Items.Add(MenuEntry("Mode édition des widgets", "\uE70F", () => widgets.IsEditMode = !widgets.IsEditMode, widgets.IsEditMode));
            menu.Items.Add(MenuEntry("Masquer tous les widgets", "\uED1A", () => widgets.AreHidden = !widgets.AreHidden, widgets.AreHidden));
            menu.Items.Add(new Separator());
        }

        if (_startup is { } startup)
        {
            var enabled = startup.State == StartupState.Enabled;
            menu.Items.Add(MenuEntry("Lancer au démarrage de Windows", "\uE7E8", () => startup.SetEnabled(!enabled), enabled));
            menu.Items.Add(new Separator());
        }

        menu.Items.Add(MenuEntry("Quitter", "\uE711", ExitApplication));
        return menu;
    }

    private static MenuItem MenuEntry(string header, string glyph, Action action, bool isChecked = false)
    {
        var item = new MenuItem { Header = header, Icon = glyph, IsChecked = isChecked };
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>
    /// Prévient quand HWiNFO coupe le partage de ses données (une fois par coupure) et quand elles reviennent :
    /// sans cela, seuls les « — » des widgets le montreraient.
    /// </summary>
    private void NotifySharingChange()
    {
        if (_hub is null || _tray is not { IsCreated: true })
        {
            return;
        }

        var alert = _sharingAlerts.Next(_hub.Status.State);
        if (alert == SharingAlert.None || _settings?.Current.NotifySharingChanges == false)
        {
            return;
        }

        AppLog.Info(alert == SharingAlert.Stopped ? "Notification : partage HWiNFO coupé." : "Notification : données HWiNFO revenues.");
        if (alert == SharingAlert.Stopped)
        {
            _tray.ShowNotification(
                "HWiNFO ne partage plus ses données",
                "Dans HWiNFO : Settings, cochez « Shared Memory Support », puis OK. "
                + "Les widgets reprendront tout seuls. (Version gratuite de HWiNFO : à refaire toutes les 12 heures.)",
                warning: true);
        }
        else
        {
            _tray.ShowNotification(
                "Données HWiNFO de retour",
                "Le partage des capteurs est réactivé : les widgets sont de nouveau à jour.",
                warning: false);
        }
    }

    private void UpdateTrayToolTip()
    {
        if (_tray is not null && _hub is not null)
        {
            _tray.ToolTip = $"PC Sensor Studio · HWiNFO : {Palette.ShortTextOf(_hub.Status.State).ToLowerInvariant()}";
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("Erreur dans l'interface.", e.Exception);
        MessageBox.Show(
            $"Une erreur inattendue s'est produite :\n\n{e.Exception.Message}\n\nLe détail est enregistré dans le journal :\n{AppLog.FilePath}",
            "PC Sensor Studio",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
