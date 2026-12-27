using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Tests;

public sealed class CombinedSensorSourceTests
{
    private readonly FakeSource _main = new() { LatestSnapshot = Snapshot(1, "CPU", "GPU") };
    private readonly List<FakeSource> _extras = [];
    private readonly List<SensorSnapshot> _received = [];
    private readonly CombinedSensorSource _source;

    public CombinedSensorSourceTests()
    {
        _source = new CombinedSensorSource(_main, interval =>
        {
            _extras.Add(new FakeSource { Interval = interval, LatestSnapshot = Snapshot(1, "HWiNFO") });
            return _extras[^1];
        });
        _source.SnapshotAvailable += (_, snapshot) => _received.Add(snapshot);
        _source.Start();
    }

    [Fact]
    public void Sans_HWiNFO_les_capteurs_sont_ceux_de_l_application()
    {
        _main.Publish();

        Assert.Equal(["CPU", "GPU"], Names());
        Assert.Null(_source.ExtraStatus);
        Assert.Empty(_extras);
    }

    [Fact]
    public void Avec_HWiNFO_ses_capteurs_s_ajoutent_sans_rien_remplacer()
    {
        _source.IsExtraEnabled = true;
        _main.Publish();

        Assert.True(_extras[0].IsStarted);
        Assert.Equal(["CPU", "GPU", "HWiNFO"], Names());
        Assert.All(_received[^1].Readings, r => Assert.Equal(r.Label, _received[^1].Devices[r.DeviceIndex].Name));
        Assert.All(_received[^1].Devices, d => Assert.Same(d, _received[^1].Devices[d.Index]));
    }

    [Theory]
    [InlineData(SourceState.Stale)]
    [InlineData(SourceState.SourceNotRunning)]
    [InlineData(SourceState.SharingDisabled)]
    public void Des_valeurs_figees_ne_sont_jamais_affichees(SourceState state)
    {
        _source.IsExtraEnabled = true;
        _main.Publish();
        _extras[0].Status = new SourceStatus(state, "arrêté");
        _main.Publish();

        Assert.Equal(["CPU", "GPU"], Names());
        Assert.Equal(SourceState.Connected, _source.Status.State);
        Assert.Equal(state, _source.ExtraStatus?.State);
    }

    [Fact]
    public void Une_coupure_de_HWiNFO_est_signalee_sans_toucher_a_l_etat_principal()
    {
        var states = new List<(SourceState Main, SourceState? Extra)>();
        _source.StatusChanged += (_, status) => states.Add((status.State, _source.ExtraStatus?.State));
        _source.IsExtraEnabled = true;
        states.Clear();

        _extras[0].Change(SourceState.SharingDisabled);
        _source.IsExtraEnabled = false;
        _extras[0].Change(SourceState.Connected);

        Assert.Equal([(SourceState.Connected, SourceState.SharingDisabled), (SourceState.Connected, null)], states);
    }

    [Fact]
    public void Decocher_arrete_HWiNFO_et_retire_ses_capteurs()
    {
        _source.IsExtraEnabled = true;
        _main.Publish();
        _source.IsExtraEnabled = false;
        _main.Publish();

        Assert.True(_extras[0].IsDisposed);
        Assert.Equal(["CPU", "GPU"], Names());
    }

    [Fact]
    public void La_structure_change_quand_des_capteurs_arrivent_ou_partent_seulement()
    {
        _main.Publish();
        _main.Publish();
        _source.IsExtraEnabled = true;
        _main.Publish();
        _main.Publish();
        _extras[0].LatestSnapshot = Snapshot(2, "HWiNFO", "Ventilateur");
        _main.Publish();
        _source.IsExtraEnabled = false;
        _source.IsExtraEnabled = true;
        _main.Publish();

        Assert.Equal([1, 1, 2, 2, 3, 4], _received.Select(s => s.LayoutVersion));
    }

    [Fact]
    public void L_intervalle_vaut_pour_les_deux_sources()
    {
        _source.Interval = TimeSpan.FromSeconds(2);
        _source.IsExtraEnabled = true;
        Assert.Equal(TimeSpan.FromSeconds(2), _extras[0].Interval);

        _source.Interval = TimeSpan.FromSeconds(5);
        Assert.Equal((TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5)), (_main.Interval, _extras[0].Interval));
    }

    private IEnumerable<string> Names() => _received[^1].Devices.Select(d => d.Name);

    private static SensorSnapshot Snapshot(long layout, params string[] names) => new(
        [.. names.Select((n, i) => new SensorDevice(i, new DeviceKey((uint)n.GetHashCode(StringComparison.Ordinal), 0), n, n, SensorCategory.Other))],
        [.. names.Select((n, i) => new SensorReading(new ReadingKey((uint)n.GetHashCode(StringComparison.Ordinal), 0, 1), i, SensorReadingType.Usage, n, n, "%", SensorCategory.Other, 1, 1, 1, 1))],
        layout,
        new SourceInfo(DateTimeOffset.UnixEpoch, TimeSpan.Zero));

    private sealed class FakeSource : ISensorSource
    {
        public event EventHandler<SensorSnapshot>? SnapshotAvailable;

        public event EventHandler<SourceStatus>? StatusChanged;

        public SourceStatus Status { get; set; } = new(SourceState.Connected, "ok");

        public SensorSnapshot? LatestSnapshot { get; set; }

        public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(1);

        public bool IsStarted { get; private set; }

        public bool IsDisposed { get; private set; }

        public void Start()
        {
            IsStarted = true;
            StatusChanged?.Invoke(this, Status);
        }

        public void Change(SourceState state)
        {
            Status = new SourceStatus(state, "état");
            StatusChanged?.Invoke(this, Status);
        }

        public void Publish() => SnapshotAvailable?.Invoke(this, LatestSnapshot!);

        public void Dispose() => IsDisposed = true;
    }
}
