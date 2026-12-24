using System.ComponentModel;
using System.ServiceProcess;
using Microsoft.Win32;

namespace PcSensorStudio.Hardware.Driver;

/// <summary>
/// Service Windows facultatif qui lit, avec le pilote PawnIO, ce que Windows ne donne pas : température et tensions du processeur, carte
/// mère, ventilateurs, température de la mémoire.
/// </summary>
/// <remarks>
/// PawnIO ne répond qu'aux administrateurs. Le service le lit à la place de l'application, qui reste sans droits particuliers. Il
/// n'accepte aucun ordre (<see cref="SensorServer"/>), démarre quand l'application en a besoin et s'arrête quand elle se ferme.
/// </remarks>
public static class DriverService
{
    /// <summary>Nom du service dans Windows. Aussi écrit dans installer/PcSensorStudio.iss.</summary>
    public const string Name = "PcSensorStudioSensors";

    /// <summary>Programme du service, livré avec l'application, qui sait aussi s'installer et se retirer.</summary>
    public const string ExecutableName = "PcSensorStudio.SensorService.exe";

    /// <summary>Installe ou met à jour le service. Suivi, au besoin, du chemin de l'installateur de PawnIO.</summary>
    public const string InstallArgument = "--install";

    /// <summary>Retire le service. PawnIO reste : d'autres logiciels peuvent s'en servir.</summary>
    public const string UninstallArgument = "--uninstall";

    /// <summary>
    /// Dossier du service. Sous « Program Files », où seul un administrateur peut écrire : un service très privilégié ne doit pas
    /// pouvoir être remplacé par un autre programme.
    /// </summary>
    public static string Folder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PC Sensor Studio", "Sensors");

    /// <summary>Compte rendu de la dernière installation, lisible par tous.</summary>
    public static string SetupLog { get; } = Path.Combine(Folder, "setup.log");

    public static bool IsInstalled
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Name);
            return key is not null;
        }
    }

    /// <summary>Démarre le service. Son installation en donne le droit à l'utilisateur, sans droits administrateur.</summary>
    internal static void Start()
    {
        try
        {
            using var service = new ServiceController(Name);
            service.Start();
        }
        catch (InvalidOperationException ex) when (ex.InnerException is Win32Exception)
        {
            // Déjà en train de démarrer, ou retiré entre-temps : la lecture suivante réessaie.
        }
    }
}

/// <summary>Résultat de l'installation du service, donné par le code de fin du programme.</summary>
public enum SetupResult
{
    Done = 0,

    /// <summary>Le service n'a pas pu être installé ou retiré.</summary>
    Failed = 1,

    /// <summary>PawnIO n'est pas installé, ou ne répond pas.</summary>
    DriverFailed = 2,

    /// <summary>PawnIO fonctionnera après un redémarrage de Windows.</summary>
    RestartNeeded = 3,
}
