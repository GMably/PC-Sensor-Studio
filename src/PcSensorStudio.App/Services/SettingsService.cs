using System.IO;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Paramètres courants de l'application, enregistrés à chaque modification.
/// </summary>
public sealed class SettingsService
{
    private readonly JsonSettingsStore _store;

    public SettingsService(JsonSettingsStore store)
    {
        _store = store;
        Current = store.Load();
        if (store.LastLoadProblem is { } problem)
        {
            AppLog.Error(problem);
        }
    }

    public AppSettings Current { get; private set; }

    /// <summary>Chemin du fichier de paramètres.</summary>
    public string FilePath => _store.FilePath;

    /// <summary>Applique une modification et l'enregistre. Un échec d'écriture est journalisé, sans interrompre l'application.</summary>
    public void Update(Func<AppSettings, AppSettings> change)
    {
        Current = change(Current).Normalize();
        try
        {
            _store.Save(Current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Enregistrement des paramètres impossible.", ex);
        }
    }
}
