using System.Windows;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Shell;
using PcSensorStudio.HWiNFO;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App;

/// <summary>
/// Point d'entrée : charge les paramètres, applique le thème, démarre la lecture de HWiNFO et ouvre la fenêtre principale.
/// </summary>
public partial class App : Application
{
    private HwinfoSensorSource? _source;
    private SensorHub? _hub;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error("Exception non gérée.", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("Exception de tâche non observée.", args.Exception);
            args.SetObserved();
        };

        AppLog.Info("Démarrage de PC Sensor Studio.");

        var settings = new SettingsService(new JsonSettingsStore(AppPaths.SettingsFile));
        var themes = new ThemeManager();
        themes.Apply(settings.Current.Theme);

        _source = new HwinfoSensorSource(TimeSpan.FromMilliseconds(settings.Current.RefreshIntervalMs));
        _source.StatusChanged += (_, status) => AppLog.Info($"HWiNFO : {status.State} — {status.Message}");
        _hub = new SensorHub(_source, Dispatcher);

        var window = new MainWindow(themes) { DataContext = new MainViewModel(_hub, settings, themes) };
        MainWindow = window;
        window.Show();

        _source.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hub?.Dispose();
        _source?.Dispose();
        AppLog.Info("Arrêt de PC Sensor Studio.");
        base.OnExit(e);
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
