using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.Core.Updates;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Services;

/// <summary>Étape de la mise à jour.</summary>
public enum UpdateStep
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Installing,
    Unreachable,
    Failed,
}

/// <summary>
/// Mise à jour depuis la page GitHub du projet, seulement à la demande de l'utilisateur : recherche, téléchargement vérifié, puis
/// lancement de l'installateur, qui remplace la version installée et rouvre l'application.
/// </summary>
/// <remarks>Gardé par l'application, pas par la fenêtre : la fermer n'interrompt pas un téléchargement.</remarks>
public sealed class AppUpdater : ObservableObject, IDisposable
{
    /// <summary>Compris par l'installateur (installer/PcSensorStudio.iss) : rouvrir l'application à la fin.</summary>
    private const string SetupArguments = "/SILENT /NORESTART /RELANCER=1";

    private static readonly string Folder = Path.Combine(Path.GetDirectoryName(AppPaths.LogDirectory)!, "updates");

    private readonly HttpClient _http = new();
    private readonly UpdateClient _client;
    private readonly Action _exit;
    private UpdateStep _step;
    private int _percent;
    private ReleaseInfo? _release;

    /// <param name="exit">Ferme l'application, une fois l'installateur lancé.</param>
    public AppUpdater(Action exit)
    {
        _client = new UpdateClient(_http);
        _exit = exit;
        CurrentVersion = ReleaseInfo.Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));
#if DEBUG
        // Tests : se faire passer pour une version plus ancienne.
        if (Version.TryParse(Environment.GetEnvironmentVariable("PCSENSORSTUDIO_VERSION"), out var pretended))
        {
            CurrentVersion = ReleaseInfo.Normalize(pretended);
        }
#endif
        CleanUp();
    }

    public Version CurrentVersion { get; }

    public UpdateStep Step
    {
        get => _step;
        private set => SetProperty(ref _step, value);
    }

    /// <summary>Avancement du téléchargement, de 0 à 100.</summary>
    public int Percent
    {
        get => _percent;
        private set => SetProperty(ref _percent, value);
    }

    /// <summary>Version plus récente trouvée sur GitHub.</summary>
    public ReleaseInfo? Release
    {
        get => _release;
        private set => SetProperty(ref _release, value);
    }

    /// <summary>
    /// Cette copie est celle posée par l'installateur. Une autre (version Dev, dossier copié) ne serait pas remplacée par lui.
    /// </summary>
    public static bool IsInstalledCopy { get; } =
#if DEBUG
        Environment.GetEnvironmentVariable("PCSENSORSTUDIO_VERSION") is not null;
#else
        string.Equals(
            Path.GetDirectoryName(Environment.ProcessPath),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppPaths.AppName),
            StringComparison.OrdinalIgnoreCase);
#endif

    /// <summary>Demande à GitHub la dernière version publiée.</summary>
    public async Task CheckAsync()
    {
        if (Step is UpdateStep.Checking or UpdateStep.Downloading or UpdateStep.Installing)
        {
            return;
        }

        Step = UpdateStep.Checking;
        try
        {
            var latest = await _client.GetLatestAsync();
            Release = latest.IsNewerThan(CurrentVersion) ? latest : null;
            AppLog.Info($"Mise à jour : version {CurrentVersion}, dernière version publiée {latest.Version}.");
            Step = Release is null ? UpdateStep.UpToDate : UpdateStep.Available;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException)
        {
            AppLog.Error("Recherche de mise à jour impossible.", ex);
            Step = UpdateStep.Unreachable;
        }
    }

    /// <summary>Télécharge la version trouvée, la vérifie et lance son installateur.</summary>
    public async Task InstallAsync()
    {
        if (Step != UpdateStep.Available || Release is not { } release || !IsInstalledCopy)
        {
            return;
        }

        Percent = 0;
        Step = UpdateStep.Downloading;
        try
        {
            CleanUp();
            var setup = await _client.DownloadAsync(release, Folder, new Progress<int>(p => Percent = p));
            Step = UpdateStep.Installing;
            AppLog.Info($"Mise à jour : installateur {release.Version} vérifié.");
#if DEBUG
            // La version Dev ne touche jamais à la version installée.
            AppLog.Info($"Installateur non lancé (version Dev) : {setup} {SetupArguments}");
#else
            Process.Start(new ProcessStartInfo(setup, SetupArguments) { UseShellExecute = false })?.Dispose();
            _exit();
#endif
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or InvalidDataException
            or UnauthorizedAccessException or Win32Exception)
        {
            AppLog.Error("Mise à jour impossible.", ex);
            Step = UpdateStep.Failed;
        }
    }

    public void Dispose() => _http.Dispose();

    /// <summary>Retire l'installateur d'une mise à jour précédente.</summary>
    private static void CleanUp()
    {
        try
        {
            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Encore ouvert (il vient de relancer l'application) : retiré la prochaine fois.
        }
    }
}
