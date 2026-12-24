using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Input;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;

namespace PcSensorStudio.App.Settings;

/// <summary>Carte « Mise à jour » de la section Paramètres.</summary>
public sealed class UpdateViewModel : ObservableObject, IDisposable
{
    private readonly AppUpdater _updater;

    public UpdateViewModel(AppUpdater updater)
    {
        _updater = updater;
        CheckCommand = new RelayCommand(() => _ = _updater.CheckAsync());
        InstallCommand = new RelayCommand(() => _ = _updater.InstallAsync());
        OpenPageCommand = new RelayCommand(OpenPage);
        _updater.PropertyChanged += OnUpdaterChanged;
    }

    public ICommand CheckCommand { get; }

    public ICommand InstallCommand { get; }

    public ICommand OpenPageCommand { get; }

    public string Version => L.T("Version installée : {0}", _updater.CurrentVersion);

    public string? Status => _updater.Step switch
    {
        UpdateStep.Checking => L.T("Recherche en cours…"),
        UpdateStep.UpToDate => L.T("Vous avez la dernière version."),
        UpdateStep.Available => L.T("La version {0} est disponible.", _updater.Release?.Version),
        UpdateStep.Downloading => L.T("Téléchargement : {0} %", _updater.Percent),
        UpdateStep.Installing => L.T("Installation en cours, l'application va se rouvrir."),
        UpdateStep.Unreachable => L.T("Impossible de joindre GitHub. Vérifiez votre connexion à Internet, puis réessayez."),
        UpdateStep.Failed => L.T("La mise à jour a échoué et rien n'a été installé. Réessayez."),
        _ => null,
    };

    /// <summary>Ce que fera le bouton d'installation, ou pourquoi il n'est pas proposé.</summary>
    public string? Explanation => _updater.Step != UpdateStep.Available ? null
        : AppUpdater.IsInstalledCopy
            ? L.T("L'application se ferme, installe la nouvelle version, puis se rouvre. Vos réglages, widgets et profils sont conservés.")
            : L.T("Cette copie n'a pas été posée par l'installateur : téléchargez la nouvelle version depuis la page des nouveautés.");

    public int Percent => _updater.Percent;

    public bool CanCheck => _updater.Step is UpdateStep.Idle or UpdateStep.UpToDate or UpdateStep.Unreachable or UpdateStep.Failed;

    public bool CanInstall => _updater.Step == UpdateStep.Available && AppUpdater.IsInstalledCopy;

    public bool HasNews => _updater.Step == UpdateStep.Available;

    public bool IsDownloading => _updater.Step == UpdateStep.Downloading;

    public void Dispose() => _updater.PropertyChanged -= OnUpdaterChanged;

    // Tout dépend de l'étape : tout est relu.
    private void OnUpdaterChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(string.Empty);

    private void OpenPage()
    {
        if (_updater.Release is not { } release)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(release.PageUrl.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception ex)
        {
            AppLog.Error("Ouverture de la page des nouveautés impossible.", ex);
        }
    }
}
