using System.Diagnostics;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Text.Json;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.SensorService;

/// <summary>Installe et retire le service. Lancé avec les droits administrateur.</summary>
internal static class ServiceSetup
{
    private const int RestartRequired = 3010;
    private const string ProgramName = "PcSensorStudio.SensorService";

    /// <summary>Droits par défaut d'un service, plus celui de le démarrer (RP) pour l'utilisateur du PC.</summary>
    private const string Permissions = "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWRPLOCRRC;;;IU)";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <param name="pawnIoSetup">Installateur de PawnIO téléchargé par l'application. Vide : PawnIO est déjà installé.</param>
    public static SetupResult Install(string? pawnIoSetup)
    {
        var log = new List<string>();
        var result = SetupResult.Failed;
        try
        {
            Stop();
            CopyProgram();
            var needsRestart = pawnIoSetup is not null && InstallPawnIo(pawnIoSetup, log);
            Register();
            result = Check(log) switch
            {
                DriverState.Live => SetupResult.Done,
                DriverState.DriverMissing => needsRestart ? SetupResult.RestartNeeded : SetupResult.DriverFailed,
                _ => SetupResult.Failed,
            };
        }
        catch (Exception ex)
        {
            log.Add(ex.ToString());
        }

        log.Add($"Résultat : {result}");
        WriteLog(log);
        return result;
    }

    public static SetupResult Uninstall()
    {
        try
        {
            Stop();
            if (DriverService.IsInstalled)
            {
                Run("sc.exe", "delete", DriverService.Name);
            }

            if (Directory.Exists(DriverService.Folder))
            {
                Directory.Delete(DriverService.Folder, recursive: true);
            }

            var parent = Path.GetDirectoryName(DriverService.Folder)!;
            if (Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
            {
                Directory.Delete(parent);
            }

            return SetupResult.Done;
        }
        catch (Exception ex)
        {
            WriteLog([ex.ToString()]);
            return SetupResult.Failed;
        }
    }

    /// <summary>Fichiers dont ce programme a besoin, parmi ceux de l'application, d'après la liste écrite par .NET.</summary>
    internal static List<string> ProgramFiles(string folder)
    {
        using var list = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, ProgramName + ".deps.json")));
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ProgramName + ".exe", ProgramName + ".dll", ProgramName + ".deps.json", ProgramName + ".runtimeconfig.json",
        };
        var absent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in list.RootElement.GetProperty("targets").EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .SelectMany(library => library.Value.EnumerateObject())
            .Where(group => group.Name is "runtime" or "native" or "runtimeTargets")
            .SelectMany(group => group.Value.EnumerateObject())
            .Where(asset => !asset.Name.StartsWith("runtimes/", StringComparison.Ordinal) || asset.Name.StartsWith("runtimes/win", StringComparison.Ordinal)))
        {
            // Rangé selon la liste (« runtimes/win/… »), ou directement dans le dossier.
            var path = asset.Name.Replace('/', Path.DirectorySeparatorChar);
            var name = Path.GetFileName(path);
            if (new[] { path, name }.FirstOrDefault(p => File.Exists(Path.Combine(folder, p))) is { } file)
            {
                files.Add(file);
            }
            else
            {
                absent.Add(name);
            }
        }

        // Un fichier absent sous un nom peut être là pour un autre type de processeur ou sous une autre forme. Sinon, rien ne marcherait.
        absent.ExceptWith(files.Select(f => Path.GetFileName(f)));
        return absent.Count == 0 ? [.. files] : throw new FileNotFoundException($"Fichiers absents de l'application : {string.Join(", ", absent)}.");
    }

    private static void CopyProgram()
    {
        if (Directory.Exists(DriverService.Folder))
        {
            Directory.Delete(DriverService.Folder, recursive: true);
        }

        foreach (var file in ProgramFiles(AppContext.BaseDirectory))
        {
            var target = Path.Combine(DriverService.Folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(AppContext.BaseDirectory, file), target);
        }
    }

    /// <returns>Vrai si PawnIO demande un redémarrage de Windows.</returns>
    private static bool InstallPawnIo(string path, List<string> log)
    {
        // Le fichier vient d'un dossier que tout programme peut modifier : la copie, faite dans un dossier protégé, est la seule vérifiée
        // et lancée.
        var setup = Path.Combine(DriverService.Folder, "PawnIO_setup.exe");
        File.Copy(path, setup);
        try
        {
            var hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(setup)));
            if (hash != PawnIoDriver.SetupSha256)
            {
                throw new InvalidDataException($"L'installateur de PawnIO n'est pas celui publié (empreinte {hash}).");
            }

            var code = Start(setup, ["-install", "-silent"], TimeSpan.FromMinutes(2)).Code;
            log.Add($"PawnIO : code {code}");
            return code == RestartRequired;
        }
        finally
        {
            File.Delete(setup);
        }
    }

    private static void Register()
    {
        var program = $"\"{Path.Combine(DriverService.Folder, ProgramName + ".exe")}\"";
        Run("sc.exe", DriverService.IsInstalled ? "config" : "create", DriverService.Name, "binPath=", program, "start=", "demand", "obj=", "LocalSystem", "DisplayName=", "PC Sensor Studio Sensors");
        Run("sc.exe", "description", DriverService.Name, "Reads the processor, motherboard and fan sensors for PC Sensor Studio. Runs only while the app needs it.");
        Run("sc.exe", "sdset", DriverService.Name, Permissions);

        // Aucun des privilèges de Windows que le compte du service aurait sinon.
        Run("sc.exe", "privs", DriverService.Name, "SeChangeNotifyPrivilege");
    }

    /// <summary>Démarre le service et lui demande une vraie lecture, comme le fera l'application.</summary>
    private static DriverState Check(List<string> log)
    {
        var client = new SensorServiceClient((what, ex) => log.Add($"{what} : {ex.Message}")) { IsEnabled = true };
        var clock = Stopwatch.StartNew();
        do
        {
            client.AskAsync().Wait();
            if (client.State is DriverState.Live or DriverState.DriverMissing)
            {
                break;
            }

            Thread.Sleep(300);
        }
        while (clock.Elapsed < Patience);

        log.Add($"Service : {client.State}");
        return client.State;
    }

    private static void Stop()
    {
        if (!DriverService.IsInstalled)
        {
            return;
        }

        // Désactivé d'abord : l'application ouverte le redémarrerait pendant le remplacement de ses fichiers.
        Run("sc.exe", "config", DriverService.Name, "start=", "disabled");
        using (var service = new ServiceController(DriverService.Name))
        {
            if (service.Status != ServiceControllerStatus.Stopped)
            {
                try
                {
                    service.Stop();
                }
                catch (InvalidOperationException)
                {
                    // Il s'arrêtait déjà.
                }

                service.WaitForStatus(ServiceControllerStatus.Stopped, Patience);
            }
        }

        // « Arrêté » est annoncé un peu avant que le programme se termine et libère ses fichiers.
        foreach (var process in Process.GetProcessesByName(ProgramName))
        {
            using (process)
            {
                if (process.Id != Environment.ProcessId)
                {
                    process.WaitForExit(Patience);
                }
            }
        }
    }

    private static void Run(string program, params string[] arguments)
    {
        var (code, output) = Start(Path.Combine(Environment.SystemDirectory, program), arguments, Patience);
        if (code != 0)
        {
            throw new InvalidOperationException($"{program} {string.Join(' ', arguments)} : code {code}. {output}");
        }
    }

    private static (int Code, string Output) Start(string program, IEnumerable<string> arguments, TimeSpan timeout)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(timeout))
        {
            throw new System.TimeoutException($"{program} ne se termine pas.");
        }

        return (process.ExitCode, output.Wait(TimeSpan.FromSeconds(2)) ? output.Result.Trim() : string.Empty);
    }

    private static void WriteLog(List<string> lines)
    {
        try
        {
            Directory.CreateDirectory(DriverService.Folder);
            File.WriteAllLines(DriverService.SetupLog, lines);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sans compte rendu, il reste le code de fin.
        }
    }
}
