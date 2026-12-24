using System.Diagnostics;
using System.ServiceProcess;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.SensorService;

/// <summary>Le service vu par Windows : répond à l'application, puis s'arrête de lui-même quand plus personne ne lit les capteurs.</summary>
internal sealed class SensorServiceHost : ServiceBase
{
    private static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(1);

    private readonly CancellationTokenSource _stop = new();
    private Task _run = Task.CompletedTask;

    public SensorServiceHost()
    {
        ServiceName = DriverService.Name;

        // Pas une ligne dans le journal de Windows à chaque démarrage : seulement les pannes.
        AutoLog = false;
    }

    protected override void OnStart(string[] args)
    {
        _run = Task.Run(RunAsync);
        _run.ContinueWith(_ => StopSelf(), TaskScheduler.Default);
    }

    protected override void OnStop()
    {
        _stop.Cancel();
        _run.Wait(TimeSpan.FromSeconds(10));
    }

    /// <summary>Plus de lecteur, ou une panne : le service s'arrête, sauf si Windows l'a déjà demandé.</summary>
    private void StopSelf()
    {
        if (_stop.IsCancellationRequested)
        {
            return;
        }

        // Une panne immédiate arriverait avant que Windows note le service comme démarré : il le croirait alors en marche.
        using (var self = new ServiceController(ServiceName))
        {
            self.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
        }

        Stop();
    }

    private async Task RunAsync()
    {
        try
        {
            using var reader = new DriverReader((component, ex) => Report($"Capteurs illisibles : {component}.", ex));
            await new SensorServer(reader.Read).RunAsync(IdleTime, _stop.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ExitCode = 1;
            Report("Le service s'arrête sur une erreur.", ex);
        }
    }

    private void Report(string message, Exception exception)
    {
        try
        {
            EventLog.WriteEntry($"{message}{Environment.NewLine}{exception}", EventLogEntryType.Warning);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            // Le journal de Windows ne doit jamais arrêter la lecture.
        }
    }
}
