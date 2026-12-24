using System.ComponentModel;
using System.Windows.Input;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.App.Settings;

/// <summary>Option « processeur, carte mère et ventilateurs » de la carte « Lecture des capteurs ».</summary>
public sealed class DriverViewModel : ObservableObject, IDisposable
{
    private readonly HardwareSensorSource _source;
    private readonly DriverSetup _setup;
    private readonly SettingsService _settings;
    private bool _isInstalled = DriverService.IsInstalled;

    public DriverViewModel(HardwareSensorSource source, DriverSetup setup, SettingsService settings)
    {
        _source = source;
        _setup = setup;
        _settings = settings;
        RepairCommand = new RelayCommand(() => _ = InstallAsync(repairDriver: _source.DriverState == DriverState.DriverMissing));
        RemoveCommand = new RelayCommand(() => _ = RemoveAsync());
        _setup.PropertyChanged += OnSetupChanged;
    }

    /// <summary>Installe le service, le met à jour ou remet PawnIO en place, selon ce qui manque.</summary>
    public ICommand RepairCommand { get; }

    public ICommand RemoveCommand { get; }

    /// <summary>Activer l'option installe le service s'il manque ; la désactiver le laisse au repos.</summary>
    public bool IsEnabled
    {
        get => _source.UseDriver;
        set
        {
            if (value == _source.UseDriver || _setup.IsBusy)
            {
                Refresh();
                return;
            }

            _setup.Reset();
            if (value && !DriverService.IsInstalled)
            {
                _ = InstallAsync(repairDriver: false);
            }
            else
            {
                Use(value);
            }
        }
    }

    public bool CanChange => !_setup.IsBusy;

    public bool IsDownloading => _setup.Step == DriverSetupStep.Downloading;

    public int Percent => _setup.Percent;

    public bool HasStatus => Message is not null;

    public SourceState State => Current switch
    {
        DriverState.Live => SourceState.Connected,
        DriverState.Starting => SourceState.Starting,
        _ => _setup.IsBusy ? SourceState.Starting : SourceState.Error,
    };

    public string? Message => (Current == DriverState.Live && !_setup.IsBusy ? DriverSetupStep.Idle : _setup.Step) switch
    {
        DriverSetupStep.Downloading => L.T("Téléchargement de PawnIO : {0} %", _setup.Percent),
        DriverSetupStep.Working => L.T("Opération en cours. Répondez Oui si Windows demande une autorisation."),
        DriverSetupStep.Refused => L.T("Autorisation refusée : rien n'a été changé."),
        DriverSetupStep.Unreachable => L.T("Impossible de joindre GitHub. Vérifiez votre connexion à Internet, puis réessayez."),
        DriverSetupStep.Failed => L.T("L'opération a échoué. Le détail est dans le journal."),
        DriverSetupStep.RestartNeeded => L.T("Redémarrez Windows pour terminer l'installation."),
        DriverSetupStep.DriverFailed => L.T("Le pilote PawnIO ne répond pas."),
        _ => Current switch
        {
            DriverState.Off => null,
            DriverState.Live => L.T("Capteurs lus avec PawnIO"),
            DriverState.Starting => L.T("Démarrage de la lecture…"),
            DriverState.NotInstalled => L.T("Le service de lecture n'est pas installé."),
            DriverState.DriverMissing => L.T("Le pilote PawnIO ne répond pas."),
            DriverState.Outdated => L.T("Le service de lecture date d'une version précédente de l'application."),
            _ => L.T("Le service de lecture ne répond pas. Nouvelle tentative en cours."),
        },
    };

    /// <summary>Bouton qui remet la lecture en marche, quand quelque chose manque.</summary>
    public string? RepairText => _setup.IsBusy || !_source.UseDriver ? null : _source.DriverState switch
    {
        DriverState.NotInstalled => L.T("Installer le service"),
        DriverState.Outdated => L.T("Mettre à jour le service"),
        DriverState.Unreachable => L.T("Réinstaller le service"),
        DriverState.DriverMissing when _setup.Step != DriverSetupStep.RestartNeeded => L.T("Réinstaller PawnIO"),
        _ => null,
    };

    public bool CanRemove => _isInstalled && !_setup.IsBusy;

    public void Dispose() => _setup.PropertyChanged -= OnSetupChanged;

    /// <summary>Relit tout : l'état change au rythme des lectures.</summary>
    public void Refresh()
    {
        _isInstalled = DriverService.IsInstalled;
        OnPropertyChanged(string.Empty);
    }

    private DriverState Current => _source.UseDriver ? _source.DriverState : DriverState.Off;

    private void OnSetupChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Use(bool value)
    {
        _source.UseDriver = value;
        _settings.Update(s => s with { UseDriver = value });
        Refresh();
    }

    private async Task InstallAsync(bool repairDriver)
    {
        var needsDriver = repairDriver || !PawnIoDriver.IsInstalled;
        var text = L.T("Un petit service Windows va être installé. Il lit les capteurs, ne reçoit aucun ordre, et ne fonctionne que pendant que l'application est ouverte.");
        if (needsDriver)
        {
            text += "\n\n" + L.T("Le pilote PawnIO sera téléchargé depuis sa page GitHub officielle (3,4 Mo), vérifié, puis installé. Il est libre et signé par Microsoft, mais un pilote a un accès profond au PC, et certains anti-triche de jeux peuvent le refuser.");
        }

        text += "\n\n" + L.T("Windows vous demandera une autorisation administrateur.");
        if (!await AppDialog.ConfirmAsync(L.T("Lire le processeur, la carte mère et les ventilateurs"), text, L.T("Installer")))
        {
            Refresh();
            return;
        }

        // Le service en marche garderait ses fichiers ouverts.
        var wasUsed = _source.UseDriver;
        _source.UseDriver = false;
        var installed = await _setup.InstallAsync(repairDriver);
        Use(installed || wasUsed);
    }

    private async Task RemoveAsync()
    {
        if (!await AppDialog.ConfirmAsync(
            L.T("Retirer le service de lecture ?"),
            L.T("La température du processeur, la carte mère et les ventilateurs ne seront plus lus. Le pilote PawnIO reste installé, car d'autres logiciels peuvent s'en servir : pour le retirer aussi, passez par les applications installées de Windows."),
            L.T("Retirer")))
        {
            return;
        }

        var wasUsed = _source.UseDriver;
        _source.UseDriver = false;
        Use(!await _setup.RemoveAsync() && wasUsed);
    }
}
