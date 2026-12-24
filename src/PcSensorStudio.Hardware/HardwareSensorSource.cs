using System.Diagnostics;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.Hardware;

/// <summary>Lit les capteurs du PC à intervalle régulier, en arrière-plan. Aucun autre logiciel n'est nécessaire.</summary>
/// <remarks>Aucune exception ne sort de la boucle de lecture : toute erreur devient un état, et la lecture suivante réessaie.</remarks>
public sealed class HardwareSensorSource : ISensorSource
{
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(100);
    public static readonly TimeSpan MaximumInterval = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan MinimumWait = TimeSpan.FromMilliseconds(50);

    private readonly Func<SensorSnapshot> _read;
    private readonly Action? _close;
    private readonly SensorServiceClient _service;
    private readonly Lock _lifecycleLock = new();

    private long _intervalTicks;
    private SourceStatus _status = SourceStatus.Initial;
    private SensorSnapshot? _latest;
    private CancellationTokenSource? _cts;
    private TaskCompletionSource? _wake;
    private Task? _loop;
    private bool _disposed;

    /// <param name="interval">Temps entre deux lectures.</param>
    /// <param name="onFailure">Prévenu quand un composant devient illisible (une fois par panne), depuis un autre fil.</param>
    public HardwareSensorSource(TimeSpan interval, Action<string, Exception>? onFailure = null)
    {
        // Ouvert à la première lecture, sur le fil d'arrière-plan : chercher les composants prend un moment.
        HardwareReader? reader = null;
        _service = new SensorServiceClient(onFailure);
        _read = () => (reader ??= new HardwareReader(_service, onFailure)).Read(Interval);
        _close = () => reader?.Dispose();
        Interval = interval;
    }

    internal HardwareSensorSource(TimeSpan interval, Func<SensorSnapshot> read, SensorServiceClient? service = null)
    {
        _read = read;
        _service = service ?? new SensorServiceClient();
        Interval = interval;
    }

    public event EventHandler<SensorSnapshot>? SnapshotAvailable;

    public event EventHandler<SourceStatus>? StatusChanged;

    public SourceStatus Status => Volatile.Read(ref _status);

    public SensorSnapshot? LatestSnapshot => Volatile.Read(ref _latest);

    public TimeSpan Interval
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref _intervalTicks));
        set => Interlocked.Exchange(ref _intervalTicks, Math.Clamp(value.Ticks, MinimumInterval.Ticks, MaximumInterval.Ticks));
    }

    /// <summary>Lit aussi, par le service <see cref="DriverService"/>, ce que Windows ne donne pas. Modifiable à tout moment.</summary>
    public bool UseDriver
    {
        get => _service.IsEnabled;
        set
        {
            _service.IsEnabled = value;
            Refresh();
        }
    }

    /// <summary>Où en est la lecture par le service.</summary>
    public DriverState DriverState => _service.State;

    public void Start()
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_loop is not null)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _loop = Task.Run(() => RunAsync(token), CancellationToken.None);
        }
    }

    public void Dispose()
    {
        lock (_lifecycleLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts?.Cancel();
        }

        // Une lecture bloquée ne retient pas l'arrêt ; ses composants ne sont alors pas fermés sous ses pieds.
        if (_loop?.Wait(TimeSpan.FromSeconds(2)) != false)
        {
            _close?.Invoke();
            _cts?.Dispose();
        }
    }

    /// <summary>Relit sans attendre la fin de l'intervalle, par exemple pour redire l'état dans une autre langue.</summary>
    public void Refresh() => Volatile.Read(ref _wake)?.TrySetResult();

    /// <summary>Effectue une lecture complète. Ne lève jamais d'exception.</summary>
    internal void Poll()
    {
        try
        {
            var snapshot = _read();
            Volatile.Write(ref _latest, snapshot);
            SetStatus(new SourceStatus(
                SourceState.Connected,
                L.T("Capteurs lus directement par PC Sensor Studio"),
                DriverState == DriverState.Live ? null : L.T("La température du processeur, la carte mère et les ventilateurs du boîtier sont absents. Vous pouvez les ajouter dans Paramètres › Lecture des capteurs.")));
            Raise(SnapshotAvailable, snapshot);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetStatus(new SourceStatus(SourceState.Error, L.T("Erreur pendant la lecture des capteurs."), ex.Message));
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var started = Stopwatch.GetTimestamp();
            var wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _wake, wake);
            Poll();

            var wait = Interval - Stopwatch.GetElapsedTime(started);
            await Task.WhenAny(Task.Delay(wait < MinimumWait ? MinimumWait : wait, token), wake.Task).ConfigureAwait(false);
        }
    }

    private void SetStatus(SourceStatus status)
    {
        if (status != Volatile.Read(ref _status))
        {
            Volatile.Write(ref _status, status);
            Raise(StatusChanged, status);
        }
    }

    private void Raise<T>(EventHandler<T>? handler, T args)
    {
        // Un abonné défaillant ne doit ni arrêter la lecture ni priver les autres abonnés.
        foreach (var subscriber in handler?.GetInvocationList() ?? [])
        {
            try
            {
                ((EventHandler<T>)subscriber)(this, args);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Debug.WriteLine($"[HardwareSensorSource] Erreur dans un abonné : {ex}");
            }
        }
    }
}
