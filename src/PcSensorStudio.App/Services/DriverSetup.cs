using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.Core.Updates;
using PcSensorStudio.Hardware.Driver;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Services;

/// <summary>Étape de l'installation ou du retrait du service de lecture.</summary>
public enum DriverSetupStep
{
    Idle,
    Downloading,

    /// <summary>Windows demande l'autorisation, puis le programme travaille.</summary>
    Working,

    /// <summary>L'utilisateur a répondu Non à la demande de Windows.</summary>
    Refused,

    Unreachable,
    Failed,
    DriverFailed,
    RestartNeeded,
}

/// <summary>
/// Installe et retire, à la demande de l'utilisateur, le service qui lit les capteurs avec le pilote PawnIO. Windows demande une
/// autorisation administrateur à chaque fois ; l'application elle-même n'a jamais ces droits.
/// </summary>
/// <remarks>Gardé par l'application, pas par la fenêtre : la fermer n'interrompt rien.</remarks>
public sealed class DriverSetup : ObservableObject, IDisposable
{
    private const int CancelledByUser = 1223;

    private static readonly string DownloadPath = Path.Combine(Path.GetDirectoryName(AppPaths.LogDirectory)!, "driver", "PawnIO_setup.exe");

    private readonly HttpClient _http = new();
    private DriverSetupStep _step;
    private int _percent;

    public DriverSetupStep Step
    {
        get => _step;
        private set => SetProperty(ref _step, value);
    }

    /// <summary>Avancement du téléchargement de PawnIO, de 0 à 100.</summary>
    public int Percent
    {
        get => _percent;
        private set => SetProperty(ref _percent, value);
    }

    public bool IsBusy => Step is DriverSetupStep.Downloading or DriverSetupStep.Working;

    /// <summary>Installe le service ou le met à jour, avec PawnIO s'il manque.</summary>
    /// <param name="repairDriver">Réinstalle PawnIO même s'il paraît installé : il ne répond pas.</param>
    /// <returns>Vrai si le service est installé.</returns>
    public async Task<bool> InstallAsync(bool repairDriver = false)
    {
        if (IsBusy)
        {
            return false;
        }

        try
        {
            var arguments = DriverService.InstallArgument;
            if (repairDriver || !PawnIoDriver.IsInstalled)
            {
                Percent = 0;
                Step = DriverSetupStep.Downloading;
                await VerifiedDownload.SaveAsync(
                    _http, PawnIoDriver.SetupUrl, PawnIoDriver.SetupSize, PawnIoDriver.SetupSha256, DownloadPath, new Progress<int>(p => Percent = p));
                AppLog.Info("PawnIO : installateur téléchargé et vérifié.");
                arguments += $" \"{DownloadPath}\"";
            }

            Step = await RunAsync(arguments);
            return Step is DriverSetupStep.Idle or DriverSetupStep.RestartNeeded;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            AppLog.Error("Téléchargement de PawnIO impossible.", ex);
            Step = DriverSetupStep.Unreachable;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception)
        {
            AppLog.Error("Installation du service de lecture impossible.", ex);
            Step = DriverSetupStep.Failed;
        }
        finally
        {
            DeleteDownload();
        }

        return false;
    }

    /// <summary>Retire le service. PawnIO reste installé : d'autres logiciels peuvent s'en servir.</summary>
    /// <returns>Vrai si le service est retiré.</returns>
    public async Task<bool> RemoveAsync()
    {
        if (IsBusy)
        {
            return false;
        }

        try
        {
            Step = await RunAsync(DriverService.UninstallArgument);
            return Step == DriverSetupStep.Idle;
        }
        catch (Win32Exception ex)
        {
            AppLog.Error("Retrait du service de lecture impossible.", ex);
            Step = DriverSetupStep.Failed;
            return false;
        }
    }

    /// <summary>Oublie le résultat précédent.</summary>
    public void Reset()
    {
        if (!IsBusy)
        {
            Step = DriverSetupStep.Idle;
        }
    }

    public void Dispose() => _http.Dispose();

    private async Task<DriverSetupStep> RunAsync(string arguments)
    {
        Step = DriverSetupStep.Working;
        AppLog.Info($"Service de lecture : {arguments}");
        SetupResult result;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, DriverService.ExecutableName), arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
            })!;
            await process.WaitForExitAsync();
            result = (SetupResult)process.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == CancelledByUser)
        {
            AppLog.Info("Service de lecture : autorisation refusée.");
            return DriverSetupStep.Refused;
        }

        AppLog.Info($"Service de lecture : {result}.{Details(result)}");
        return result switch
        {
            SetupResult.Done => DriverSetupStep.Idle,
            SetupResult.DriverFailed => DriverSetupStep.DriverFailed,
            SetupResult.RestartNeeded => DriverSetupStep.RestartNeeded,
            _ => DriverSetupStep.Failed,
        };
    }

    private static string Details(SetupResult result)
    {
        try
        {
            return result == SetupResult.Done ? string.Empty : Environment.NewLine + File.ReadAllText(DriverService.SetupLog);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private static void DeleteDownload()
    {
        try
        {
            if (Path.GetDirectoryName(DownloadPath) is { } folder && Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Retiré la prochaine fois.
        }
    }
}
