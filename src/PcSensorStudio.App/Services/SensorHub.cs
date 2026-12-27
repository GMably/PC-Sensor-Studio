using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Pont entre la source de capteurs (fil d'arrière-plan) et l'interface (fil WPF).
/// </summary>
/// <remarks>
/// Les nouveautés sont regroupées : si l'interface est occupée, seul le dernier instantané est transmis,
/// sans file d'attente qui grossirait. La transmission se fait en priorité basse
/// (<see cref="DispatcherPriority.Background"/>) pour ne jamais retarder la souris, le clavier ou l'affichage.
/// </remarks>
public sealed class SensorHub : ObservableObject, IDisposable
{
    private readonly ISensorSource _source;
    private readonly Dispatcher _dispatcher;
    private SensorSnapshot? _pendingSnapshot;
    private SourceStatus? _pendingStatus;
    private int _flushScheduled;

    public SensorHub(ISensorSource source, Dispatcher dispatcher)
    {
        _source = source;
        _dispatcher = dispatcher;
        Status = source.Status;
        Contact.Update(Status.State, DateTime.Now);
        UpdateExtra();
        Snapshot = source.LatestSnapshot;
        _source.SnapshotAvailable += OnSnapshotAvailable;
        _source.StatusChanged += OnStatusChanged;
    }

    /// <summary>Un nouvel instantané est disponible (déclenché sur le fil de l'interface).</summary>
    public event EventHandler? SnapshotUpdated;

    /// <summary>Dernier instantané reçu.</summary>
    public SensorSnapshot? Snapshot { get; private set; }

    /// <summary>État actuel de la source.</summary>
    public SourceStatus Status { get; private set; }

    /// <summary>Coupure en cours, s'il y en a une.</summary>
    public ContactTracker Contact { get; } = new();

    /// <summary>État de HWiNFO. Vide : ses capteurs ne sont pas demandés.</summary>
    public SourceStatus? ExtraStatus { get; private set; }

    /// <summary>Coupure de HWiNFO en cours, s'il y en a une.</summary>
    public ContactTracker ExtraContact { get; private set; } = new();

    /// <summary>Intervalle de lecture de la source.</summary>
    public TimeSpan Interval
    {
        get => _source.Interval;
        set
        {
            _source.Interval = value;
            OnPropertyChanged();
        }
    }

    public void Dispose()
    {
        _source.SnapshotAvailable -= OnSnapshotAvailable;
        _source.StatusChanged -= OnStatusChanged;
    }

    private void OnSnapshotAvailable(object? sender, SensorSnapshot snapshot)
    {
        Interlocked.Exchange(ref _pendingSnapshot, snapshot);
        ScheduleFlush();
    }

    private void OnStatusChanged(object? sender, SourceStatus status)
    {
        Interlocked.Exchange(ref _pendingStatus, status);
        ScheduleFlush();
    }

    private void UpdateExtra()
    {
        ExtraStatus = _source.ExtraStatus;
        if (ExtraStatus is { } status)
        {
            ExtraContact.Update(status.State, DateTime.Now);
        }
        else
        {
            ExtraContact = new ContactTracker();
        }
    }

    private void ScheduleFlush()
    {
        if (Interlocked.Exchange(ref _flushScheduled, 1) == 0)
        {
            _dispatcher.BeginInvoke(DispatcherPriority.Background, Flush);
        }
    }

    private void Flush()
    {
        // Remis à zéro avant de lire : une nouveauté arrivée pendant le traitement déclenchera un nouveau passage.
        Volatile.Write(ref _flushScheduled, 0);

        if (Interlocked.Exchange(ref _pendingStatus, null) is { } status)
        {
            Status = status;
            Contact.Update(status.State, DateTime.Now);
            UpdateExtra();
            OnPropertyChanged(nameof(Status));
        }

        if (Interlocked.Exchange(ref _pendingSnapshot, null) is { } snapshot)
        {
            Snapshot = snapshot;
            OnPropertyChanged(nameof(Snapshot));
            SnapshotUpdated?.Invoke(this, EventArgs.Empty);
        }
    }
}
