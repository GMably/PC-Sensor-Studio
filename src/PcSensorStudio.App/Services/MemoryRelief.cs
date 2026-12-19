using System.Runtime;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Rend à Windows la mémoire libérée quand une grande partie de l'interface disparaît (fermeture de la fenêtre
/// principale). Sans cela, le ramasse-miettes de .NET garde longtemps cette mémoire en réserve : l'application
/// resterait affichée dans le Gestionnaire des tâches avec la consommation de la fenêtre fermée.
/// </summary>
internal static class MemoryRelief
{
    /// <summary>Intervalle du ménage régulier tant que l'application tourne sans fenêtre.</summary>
    public static readonly TimeSpan MaintenanceInterval = TimeSpan.FromMinutes(1);

    private static DispatcherTimer? _timer;
    private static DispatcherTimer? _maintenance;

    /// <summary>
    /// Ménage régulier pendant que seuls les widgets sont affichés. Le ramasse-miettes de .NET se dimensionne
    /// d'après le cache du processeur (96 Mo sur un Ryzen 7800X3D) : les objets temporaires de l'affichage
    /// (environ 200 Ko par seconde) s'accumulent alors jusqu'à 45 Mo avant d'être ramassés. Une collecte complète
    /// par minute (une dizaine de millisecondes) garde l'application autour de 100 Mo sur des jours de
    /// fonctionnement. La taille de ce cache ne peut pas être fixée dans la configuration de l'application
    /// (seule une variable d'environnement le permet).
    /// </summary>
    public static void SetMaintenance(Dispatcher dispatcher, bool enabled)
    {
        if (_maintenance is null)
        {
            _maintenance = new DispatcherTimer(DispatcherPriority.ApplicationIdle, dispatcher) { Interval = MaintenanceInterval };
            _maintenance.Tick += (_, _) => ReleaseNow(quiet: true);
        }

        if (enabled)
        {
            _maintenance.Start();
        }
        else
        {
            _maintenance.Stop();
        }
    }

    /// <summary>
    /// Programme une libération quelques secondes plus tard (le temps que WPF finisse de détruire la fenêtre).
    /// Plusieurs demandes rapprochées n'en font qu'une.
    /// </summary>
    public static void Schedule(Dispatcher dispatcher, TimeSpan delay)
    {
        _timer ??= new DispatcherTimer(DispatcherPriority.ApplicationIdle, dispatcher);
        _timer.Stop();
        _timer.Interval = delay;
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    /// <summary>Libère immédiatement : collecte complète, compactage, puis restitution des pages vides à Windows.</summary>
    public static void ReleaseNow(bool quiet = false)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var before = GC.GetTotalMemory(forceFullCollection: false);
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        var after = GC.GetTotalMemory(forceFullCollection: false);
        if (!quiet)
        {
            AppLog.Info($"Mémoire libérée : {before / 1048576.0:0.0} Mo → {after / 1048576.0:0.0} Mo d'objets .NET "
                + $"({System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms).");
        }
    }

    private static void OnTick(object? sender, EventArgs e)
    {
        _timer?.Stop();
        ReleaseNow();
    }
}
