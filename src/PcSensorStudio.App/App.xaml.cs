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
using PcSensorStudio.Hardware;
using PcSensorStudio.HWiNFO;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App;

/// <summary>
/// Point d'entrée : une seule copie par session, lecture des capteurs, widgets, icône près de l'horloge et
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
    private HardwareSensorSource? _source;
    private CombinedSensorSource? _sensors;
    private SensorHub? _hub;
    private WidgetManager? _widgets;
    private StartupRegistration? _startup;
    private AppUpdater? _updater;
    private DriverSetup? _driverSetup;
    private TrayIcon? _tray;
    private Shell.MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private bool _exiting;

    /// <summary>
    /// Version Dev relancée par le mode live : la fenêtre s'ouvre derrière les autres, sans interrompre
    /// l'utilisateur. Sans effet sur la version installée.
    /// </summary>
    private static bool OpensBehindOtherWindows =>
#if DEBUG
        Environment.GetEnvironmentVariable("PCSENSORSTUDIO_BEHIND") == "1";
#else
        false;
#endif

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

#if DEBUG
        TestCapture.StartIfTesting();
#endif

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
        L.Use(_settings.Current.Language);
        L.Changed += (_, _) => OnLanguageChanged();
        _themes = new ThemeManager();
        _themes.Apply(_settings.Current);
        FontLibrary.Initialize(_settings);

        _source = new HardwareSensorSource(
            TimeSpan.FromMilliseconds(_settings.Current.RefreshIntervalMs),
            (component, ex) => AppLog.Error($"Capteurs illisibles : {component}.", ex));
        _source.StatusChanged += (_, status) => AppLog.Info($"Capteurs : {status.State} — {status.Message}");
        _sensors = new CombinedSensorSource(_source, interval =>
        {
            var hwinfo = new HwinfoSensorSource(interval);
            hwinfo.StatusChanged += (_, status) => AppLog.Info($"HWiNFO : {status.State} — {status.Message}");
            return hwinfo;
        });
#if DEBUG
        _hub = new SensorHub(TestCapture.Wrap(_sensors), Dispatcher);
#else
        _hub = new SensorHub(_sensors, Dispatcher);
#endif
        _hub.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SensorHub.Status))
            {
                UpdateTrayToolTip();
            }
        };

        _startup = new StartupRegistration();
        _startup.RefreshPath();
        _updater = new AppUpdater(ExitApplication);
        _driverSetup = new DriverSetup();

        _widgets = new WidgetManager(new JsonWidgetStore(AppPaths.WidgetsFile), _hub, _settings);
        WidgetMenu.OpenMainWindow = ShowMainWindow;
        WidgetMenu.EditWidget = ShowWidgetEditor;

        CreateTrayIcon();
        _instance.ListenForShowRequests(Dispatcher, ShowMainWindow);
        SessionEnding += (_, _) => _widgets.SaveNow();

        _source.UseDriver = _settings.Current.UseDriver;
        _sensors.IsExtraEnabled = _settings.Current.UseHwinfo;
        _sensors.Start();
        _widgets.Start();

        // Le démarrage (lecture des fichiers, création des fenêtres) laisse beaucoup d'objets temporaires.
        MemoryRelief.Schedule(Dispatcher, TimeSpan.FromSeconds(15));
        MemoryRelief.SetMaintenance(Dispatcher, enabled: true);

        // Sans icône près de l'horloge, l'application ne serait plus accessible : la fenêtre s'ouvre toujours.
        if (!background || _tray is not { IsCreated: true })
        {
            ShowMainWindow(behindOtherWindows: OpensBehindOtherWindows);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        _widgets?.Dispose();
        _mainViewModel?.Dispose();
        _updater?.Dispose();
        _driverSetup?.Dispose();
        _tray?.Dispose();
        _hub?.Dispose();
        _sensors?.Dispose();
        SystemVolume.Close();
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
    private void ShowMainWindow() => ShowMainWindow(behindOtherWindows: false);

    private void ShowMainWindow(bool behindOtherWindows)
    {
        if (_exiting || _hub is null || _sensors is null || _settings is null || _themes is null || _widgets is null || _startup is null || _updater is null || _source is null || _driverSetup is null)
        {
            return;
        }

        if (_mainWindow is null)
        {
            // Fenêtre ouverte : l'utilisateur s'en sert, pas de ménage régulier.
            MemoryRelief.SetMaintenance(Dispatcher, enabled: false);
            _mainViewModel = new MainViewModel(_hub, _sensors, _source, _driverSetup, _settings, _themes, _widgets, _startup, _updater, ChangeLanguage);
            _mainWindow = new Shell.MainWindow(_themes) { DataContext = _mainViewModel };
            _mainWindow.Closed += OnMainWindowClosed;
            MainWindow = _mainWindow;
            _mainWindow.ShowActivated = !behindOtherWindows;
            _mainWindow.Show();
        }

        if (behindOtherWindows)
        {
            WindowEffects.SendToBack(_mainWindow);
            return;
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    /// <summary>Langue choisie dans Paramètres (vide : celle de Windows). Tout change sans redémarrer.</summary>
    private void ChangeLanguage(string? code)
    {
        _settings?.Update(s => s with { Language = code });

        // La page où l'on vient de cliquer va être remplacée : on la laisse d'abord finir.
        Dispatcher.BeginInvoke(() => L.Use(code), DispatcherPriority.Background);
    }

    private void OnLanguageChanged()
    {
        if (_exiting || _hub is null || _sensors is null || _settings is null || _themes is null || _widgets is null || _startup is null || _updater is null || _source is null || _driverSetup is null)
        {
            return;
        }

        AppLog.Info($"Langue de l'application : {L.Current}.");
        _source.Refresh();
        _widgets.ApplyLanguage();
        UpdateTrayToolTip();
        if (_mainWindow is null)
        {
            return;
        }

        // Les textes des vues changent seuls ; ceux préparés par les sections (listes, titres) sont refaits.
        var previous = _mainViewModel;
        _mainViewModel = new MainViewModel(_hub, _sensors, _source, _driverSetup, _settings, _themes, _widgets, _startup, _updater, ChangeLanguage);
        _mainViewModel.OpenSettings();
        _mainWindow.ApplyLanguage();
        _mainWindow.DataContext = _mainViewModel;
        previous?.Dispose();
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
                L.T("PC Sensor Studio reste ouvert"),
                L.T("Les widgets restent affichés. Pour rouvrir la fenêtre ou quitter, utilisez l'icône près de l'horloge."));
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
        menu.Items.Add(new MenuItem { Header = AppPaths.AppName, Style = (Style)FindResource("MenuHeaderItem") });
        menu.Items.Add(MenuEntry(L.T("Ouvrir PC Sensor Studio"), "\uE80F", ShowMainWindow));
        menu.Items.Add(new Separator());

        if (_widgets is { } widgets)
        {
            menu.Items.Add(MenuEntry(L.T("Mode édition des widgets"), "\uE70F", () => widgets.IsEditMode = !widgets.IsEditMode, widgets.IsEditMode));
            menu.Items.Add(MenuEntry(L.T("Masquer tous les widgets"), "\uED1A", () => widgets.AreHidden = !widgets.AreHidden, widgets.AreHidden));
            menu.Items.Add(new Separator());
        }

        if (_startup is { } startup)
        {
            var enabled = startup.State == StartupState.Enabled;
            menu.Items.Add(MenuEntry(L.T("Lancer au démarrage de Windows"), "\uE7E8", () => startup.SetEnabled(!enabled), enabled));
            menu.Items.Add(new Separator());
        }

        menu.Items.Add(MenuEntry(L.T("Quitter"), "\uE711", ExitApplication));
        return menu;
    }

    private static MenuItem MenuEntry(string header, string glyph, Action action, bool isChecked = false)
    {
        var item = new MenuItem { Header = header, Icon = glyph, IsChecked = isChecked };
        item.Click += (_, _) => action();
        return item;
    }

    private void UpdateTrayToolTip()
    {
        if (_tray is not null && _hub is not null)
        {
            _tray.ToolTip = $"{AppPaths.AppName} · {L.T("Capteurs : {0}", Palette.ShortTextOf(_hub.Status.State))}";
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("Erreur dans l'interface.", e.Exception);
        e.Handled = true;

        var title = L.T("Une erreur inattendue s'est produite");
        var message = $"{e.Exception.Message}\n\n{L.T("Le détail est enregistré dans le journal :")}\n{AppLog.FilePath}";
        if (!AppDialog.TryShowError(title, message))
        {
            // Fenêtre principale fermée : seul Windows peut encore afficher le message.
            MessageBox.Show($"{title}\n\n{message}", AppPaths.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
