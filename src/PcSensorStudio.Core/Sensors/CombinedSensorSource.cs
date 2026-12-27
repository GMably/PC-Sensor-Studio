namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Capteurs lus par l'application, complétés par une source facultative (HWiNFO) que l'utilisateur active ou non.
/// </summary>
/// <remarks>
/// La source facultative ne remplace rien : ses composants s'ajoutent à la suite, au rythme de la source principale, et
/// seulement tant que ses données sont à jour. Si elle s'arrête, les autres capteurs continuent. L'état publié est celui de la
/// source principale ; celui de la source facultative est à part (<see cref="ExtraStatus"/>), et ses changements sont signalés aussi.
/// </remarks>
/// <param name="main">Source principale.</param>
/// <param name="createExtra">Crée la source facultative, avec l'intervalle de lecture demandé.</param>
public sealed class CombinedSensorSource(ISensorSource main, Func<TimeSpan, ISensorSource> createExtra) : ISensorSource
{
    private ISensorSource? _extra;
    private SensorSnapshot? _latest;
    private (long Main, ISensorSource? Source, long Extra) _layout;
    private long _layoutVersion;

    public event EventHandler<SensorSnapshot>? SnapshotAvailable;

    public event EventHandler<SourceStatus>? StatusChanged;

    public SourceStatus Status => main.Status;

    public SensorSnapshot? LatestSnapshot => Volatile.Read(ref _latest);

    /// <summary>État de la source facultative. Vide : elle est désactivée.</summary>
    public SourceStatus? ExtraStatus => Volatile.Read(ref _extra)?.Status;

    /// <summary>Lit aussi la source facultative. Modifiable pendant l'exécution, toujours depuis le même fil.</summary>
    public bool IsExtraEnabled
    {
        get => Volatile.Read(ref _extra) is not null;
        set
        {
            if (value == IsExtraEnabled)
            {
                return;
            }

            var extra = value ? createExtra(main.Interval) : null;
            ReplaceExtra(extra);
            extra?.Start();
            StatusChanged?.Invoke(this, Status);
        }
    }

    public TimeSpan Interval
    {
        get => main.Interval;
        set
        {
            main.Interval = value;
            if (Volatile.Read(ref _extra) is { } extra)
            {
                extra.Interval = value;
            }
        }
    }

    public void Start()
    {
        main.SnapshotAvailable += OnMainSnapshot;
        main.StatusChanged += OnStatusChanged;
        main.Start();
    }

    public void Dispose()
    {
        main.SnapshotAvailable -= OnMainSnapshot;
        main.StatusChanged -= OnStatusChanged;
        main.Dispose();
        ReplaceExtra(null);
    }

    private void ReplaceExtra(ISensorSource? extra)
    {
        if (extra is not null)
        {
            extra.StatusChanged += OnStatusChanged;
        }

        if (Interlocked.Exchange(ref _extra, extra) is { } previous)
        {
            previous.StatusChanged -= OnStatusChanged;
            previous.Dispose();
        }
    }

    /// <summary>L'une des deux sources a changé d'état.</summary>
    private void OnStatusChanged(object? sender, SourceStatus status) => StatusChanged?.Invoke(this, Status);

    private void OnMainSnapshot(object? sender, SensorSnapshot snapshot)
    {
        var combined = Combine(snapshot, Volatile.Read(ref _extra));
        Volatile.Write(ref _latest, combined);
        SnapshotAvailable?.Invoke(this, combined);
    }

    private SensorSnapshot Combine(SensorSnapshot snapshot, ISensorSource? source)
    {
        var extra = source is { Status.IsLive: true } ? source.LatestSnapshot : null;
        var layout = (snapshot.LayoutVersion, extra is null ? null : source, extra?.LayoutVersion ?? 0);
        if (layout != _layout)
        {
            _layout = layout;
            _layoutVersion++;
        }

        if (extra is null)
        {
            return new SensorSnapshot(snapshot.Devices, snapshot.Readings, _layoutVersion, snapshot.Source);
        }

        var offset = snapshot.Devices.Count;
        return new SensorSnapshot(
            [.. snapshot.Devices, .. extra.Devices.Select(d => d with { Index = d.Index + offset })],
            [.. snapshot.Readings, .. extra.Readings.Select(r => r.DeviceIndex < 0 ? r : r with { DeviceIndex = r.DeviceIndex + offset })],
            _layoutVersion,
            snapshot.Source);
    }
}
