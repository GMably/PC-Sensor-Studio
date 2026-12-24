using System.Diagnostics;
using System.Globalization;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.HWiNFO.Access;
using PcSensorStudio.HWiNFO.Interop;

namespace PcSensorStudio.HWiNFO;

/// <summary>
/// Source de capteurs qui lit la mémoire partagée de HWiNFO à intervalle régulier, en arrière-plan.
/// </summary>
/// <remarks>
/// <para>À chaque cycle :</para>
/// <list type="number">
/// <item>ouvre la mémoire partagée si besoin, sinon distingue « HWiNFO fermé » et « partage désactivé » ;</item>
/// <item>prend brièvement le verrou de HWiNFO, copie l'en-tête, le valide, puis copie les deux sections d'un bloc ;</item>
/// <item>vérifie que HWiNFO actualise encore ses données (date du dernier relevé) ;</item>
/// <item>analyse la copie et publie un instantané en lecture seule.</item>
/// </list>
/// <para>
/// Si les données ne sont plus actualisées, la mémoire partagée est refermée : tant que l'application garde
/// l'objet ouvert, Windows le conserve même après la fermeture de HWiNFO. La refermer permet de détecter
/// la fermeture de HWiNFO, puis de se reconnecter dès qu'il est relancé.
/// </para>
/// <para>Aucune exception ne sort de la boucle de lecture : toute erreur devient un état.</para>
/// </remarks>
public sealed class HwinfoSensorSource : ISensorSource
{
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(100);
    public static readonly TimeSpan MaximumInterval = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan LockTimeout = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan MinimumStaleThreshold = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MinimumWait = TimeSpan.FromMilliseconds(50);

    private static string SharingHelp => L.T(
        "Dans HWiNFO, ouvrez les paramètres et cochez « Shared Memory Support ». Avec la version gratuite de HWiNFO, ce partage s'arrête au bout de 12 heures et doit être réactivé.");

    private readonly ISharedMemoryAccess _access;
    private readonly IProcessProbe _probe;
    private readonly TimeProvider _time;
    private readonly HwinfoParser _parser = new();
    private readonly byte[] _headerBuffer = new byte[HwinfoLayout.Header.LengthWithPollingPeriod];
    private readonly Lock _lifecycleLock = new();

    private byte[] _buffer = [];
    private long _intervalTicks;
    private long? _lastPollTime;
    private long _lastPollChangeTimestamp;
    private SourceStatus _status = SourceStatus.Initial;
    private SensorSnapshot? _latest;
    private CancellationTokenSource? _cts;
    private TaskCompletionSource? _wake;
    private Task? _loop;
    private bool _disposed;

    /// <summary>Crée une source qui lit HWiNFO toutes les <paramref name="interval"/>.</summary>
    public HwinfoSensorSource(TimeSpan interval)
        : this(interval, new WindowsSharedMemoryAccess(), new HwinfoProcessProbe(), TimeProvider.System)
    {
    }

    internal HwinfoSensorSource(TimeSpan interval, ISharedMemoryAccess access, IProcessProbe probe, TimeProvider time)
    {
        _access = access;
        _probe = probe;
        _time = time;
        Interval = interval;
    }

    public event EventHandler<SensorSnapshot>? SnapshotAvailable;

    public event EventHandler<SourceStatus>? StatusChanged;

    public SourceStatus Status => Volatile.Read(ref _status);

    public SensorSnapshot? LatestSnapshot => Volatile.Read(ref _latest);

    public TimeSpan Interval
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref _intervalTicks));
        set
        {
            var clamped = value < MinimumInterval ? MinimumInterval : value > MaximumInterval ? MaximumInterval : value;
            Interlocked.Exchange(ref _intervalTicks, clamped.Ticks);
        }
    }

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
        Task? loop;
        lock (_lifecycleLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts?.Cancel();
            loop = _loop;
        }

        try
        {
            loop?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // La boucle ne lève pas d'exception ; une annulation éventuelle est sans conséquence.
        }

        _access.Dispose();
        _cts?.Dispose();
    }

    /// <summary>Relit sans attendre la fin de l'intervalle, par exemple pour redire l'état dans une autre langue.</summary>
    public void Refresh() => Volatile.Read(ref _wake)?.TrySetResult();

    /// <summary>Effectue un cycle de lecture complet. Ne lève jamais d'exception.</summary>
    internal void Poll()
    {
        try
        {
            PollCore();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _access.Close();
            _parser.Reset();
            SetStatus(new SourceStatus(SourceState.Error, L.T("Erreur pendant la lecture des données de HWiNFO."), ex.Message));
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var started = _time.GetTimestamp();
            var wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _wake, wake);
            Poll();

            var wait = Interval - _time.GetElapsedTime(started);
            if (wait < MinimumWait)
            {
                wait = MinimumWait;
            }

            try
            {
                await Task.WhenAny(Task.Delay(wait, _time, token), wake.Task).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void PollCore()
    {
        if (!_access.IsOpen && !TryOpen())
        {
            return;
        }

        var started = _time.GetTimestamp();
        HwinfoHeader header;
        int length;

        using (_access.AcquireLock(LockTimeout))
        {
            var headerLength = (int)Math.Min(_headerBuffer.Length, _access.Capacity);
            if (headerLength < HwinfoLayout.Header.MinimumLength)
            {
                CloseWith(new SourceStatus(
                    SourceState.Incompatible,
                    L.T("La mémoire partagée de HWiNFO est trop petite pour être lue."),
                    L.T("Taille disponible : {0} octets.", _access.Capacity)));
                return;
            }

            _access.Read(0, _headerBuffer, headerLength);
            header = HwinfoHeader.Read(_headerBuffer.AsSpan(0, headerLength));

            var validation = header.Validate(_access.Capacity);
            if (validation != HeaderValidation.Valid)
            {
                CloseWith(StatusFor(validation, header));
                return;
            }

            length = (int)header.RequiredLength;
            if (_buffer.Length < length)
            {
                _buffer = new byte[length];
            }

            _access.Read(0, _buffer, length);
        }

        var now = _time.GetTimestamp();
        if (_lastPollTime != header.PollTimeUnixSeconds)
        {
            _lastPollTime = header.PollTimeUnixSeconds;
            _lastPollChangeTimestamp = now;
        }

        var staleFor = _time.GetElapsedTime(_lastPollChangeTimestamp, now);
        if (staleFor > StaleThreshold(header))
        {
            CloseWith(new SourceStatus(
                SourceState.Stale,
                L.T("HWiNFO n'actualise plus ses données."),
                L.T(
                    "Dernière actualisation il y a {0:0} s. HWiNFO est peut-être en pause, bloqué ou en cours de fermeture. Reconnexion automatique dès qu'il reprend.",
                    staleFor.TotalSeconds)));
            return;
        }

        var (devices, readings) = _parser.Parse(_buffer.AsSpan(0, length), header);

        var info = new SourceInfo(
            "HWiNFO",
            header.InterfaceVersion,
            header.PollingPeriodMs > 0 ? TimeSpan.FromMilliseconds(header.PollingPeriodMs) : null,
            FromUnixSeconds(header.PollTimeUnixSeconds),
            _time.GetElapsedTime(started));

        var snapshot = new SensorSnapshot(devices, readings, _parser.LayoutVersion, info);
        Volatile.Write(ref _latest, snapshot);

        SetStatus(header.Version == 2
            ? new SourceStatus(SourceState.Connected, L.T("Connecté à HWiNFO"))
            : new SourceStatus(
                SourceState.Connected,
                L.T("Connecté à HWiNFO"),
                L.T("Interface {0} : version non testée, lecture des champs connus uniquement.", header.InterfaceVersion)));

        Raise(SnapshotAvailable, snapshot);
    }

    private bool TryOpen()
    {
        switch (_access.TryOpen())
        {
            case OpenResult.Opened:
                return true;

            case OpenResult.NotFound:
                SetStatus(_probe.IsHwinfoRunning()
                    ? new SourceStatus(
                        SourceState.SharingDisabled,
                        L.T("HWiNFO est lancé, mais le partage des capteurs est désactivé."),
                        SharingHelp)
                    : new SourceStatus(
                        SourceState.SourceNotRunning,
                        L.T("HWiNFO n'est pas lancé."),
                        L.T("Lancez HWiNFO64 avec l'option « Shared Memory Support » activée. La connexion se fera automatiquement.")));
                return false;

            case OpenResult.AccessDenied:
                SetStatus(new SourceStatus(
                    SourceState.Error,
                    L.T("Windows refuse l'accès aux données de HWiNFO."),
                    _access.LastError));
                return false;

            default:
                SetStatus(new SourceStatus(
                    SourceState.Error,
                    L.T("Impossible d'ouvrir les données partagées de HWiNFO."),
                    _access.LastError));
                return false;
        }
    }

    private static SourceStatus StatusFor(HeaderValidation validation, HwinfoHeader header) => validation switch
    {
        HeaderValidation.Inactive => new SourceStatus(
            SourceState.SharingDisabled,
            L.T("HWiNFO a interrompu le partage des capteurs."),
            SharingHelp),
        HeaderValidation.Unsupported => new SourceStatus(
            SourceState.Incompatible,
            L.T("Format de données HWiNFO non pris en charge (interface {0}).", header.InterfaceVersion),
            L.T("Composants : {0} × {1} octets ; relevés : {2} × {3} octets.", header.SensorCount, header.SensorSize, header.ReadingCount, header.ReadingSize)),
        _ => new SourceStatus(
            SourceState.Error,
            L.T("Données HWiNFO incohérentes, nouvelle tentative…"),
            L.T("Les sections annoncées dépassent la zone partagée (HWiNFO est peut-être en train de se réorganiser).")),
    };

    private TimeSpan StaleThreshold(HwinfoHeader header)
    {
        var period = TimeSpan.FromMilliseconds(header.PollingPeriodMs);
        var interval = Interval;
        var reference = period > interval ? period : interval;
        var threshold = reference * 3;
        return threshold > MinimumStaleThreshold ? threshold : MinimumStaleThreshold;
    }

    private void CloseWith(SourceStatus status)
    {
        _access.Close();
        SetStatus(status);
    }

    private void SetStatus(SourceStatus status)
    {
        if (status == Volatile.Read(ref _status))
        {
            return;
        }

        Volatile.Write(ref _status, status);
        Raise(StatusChanged, status);
    }

    private void Raise<T>(EventHandler<T>? handler, T args)
    {
        if (handler is null)
        {
            return;
        }

        // Un abonné défaillant ne doit ni arrêter la lecture ni priver les autres abonnés.
        foreach (var subscriber in handler.GetInvocationList())
        {
            try
            {
                ((EventHandler<T>)subscriber)(this, args);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Debug.WriteLine($"[HwinfoSensorSource] Erreur dans un abonné : {ex}");
            }
        }
    }

    private static DateTimeOffset FromUnixSeconds(long seconds)
    {
        const long min = -62_135_596_800;   // 0001-01-01
        const long max = 253_402_300_799;   // 9999-12-31
        return seconds is >= min and <= max ? DateTimeOffset.FromUnixTimeSeconds(seconds) : DateTimeOffset.MinValue;
    }
}
