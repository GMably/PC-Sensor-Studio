using PcSensorStudio.Core.Sensors;
using PcSensorStudio.HWiNFO.Interop;
using PcSensorStudio.HWiNFO.Tests.Support;

namespace PcSensorStudio.HWiNFO.Tests;

/// <summary>
/// Scénarios de connexion, de perte et de reconnexion, joués sur une mémoire partagée simulée
/// alimentée par la capture réelle.
/// </summary>
public sealed class SensorSourceTests : IDisposable
{
    private readonly FakeSharedMemoryAccess _access = new();
    private readonly FakeProcessProbe _probe = new();
    private readonly ManualTimeProvider _time = new();
    private readonly HwinfoSensorSource _source;
    private readonly List<SensorSnapshot> _snapshots = [];
    private readonly List<SourceStatus> _statuses = [];

    public SensorSourceTests()
    {
        _source = new HwinfoSensorSource(TimeSpan.FromSeconds(1), _access, _probe, _time);
        _source.SnapshotAvailable += (_, s) => _snapshots.Add(s);
        _source.StatusChanged += (_, s) => _statuses.Add(s);
    }

    public void Dispose() => _source.Dispose();

    [Fact]
    public void Reports_hwinfo_not_running()
    {
        _source.Poll();

        Assert.Equal(SourceState.SourceNotRunning, _source.Status.State);
        Assert.Empty(_snapshots);
        Assert.Null(_source.LatestSnapshot);
    }

    [Fact]
    public void Reports_sharing_disabled_when_hwinfo_runs_without_shared_memory()
    {
        _probe.Running = true;

        _source.Poll();

        Assert.Equal(SourceState.SharingDisabled, _source.Status.State);
        Assert.Contains("12 heures", _source.Status.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Connects_and_publishes_a_snapshot()
    {
        _access.Data = Fixture.LoadCapture();

        _source.Poll();

        Assert.Equal(SourceState.Connected, _source.Status.State);
        var snapshot = Assert.Single(_snapshots);
        Assert.Same(snapshot, _source.LatestSnapshot);
        Assert.Equal(22, snapshot.Devices.Count);
        Assert.Equal(402, snapshot.Readings.Count);
        Assert.Equal("2.1", snapshot.Source.InterfaceVersion);
        Assert.Equal(TimeSpan.FromSeconds(1), snapshot.Source.SourcePollingPeriod);
        Assert.True(snapshot.TryGetReading(snapshot.Readings[10].Key, out var found));
        Assert.Same(snapshot.Readings[10], found);
    }

    [Fact]
    public void Status_event_is_raised_only_on_change()
    {
        _access.Data = Fixture.LoadCapture();

        _source.Poll();
        _time.Advance(TimeSpan.FromSeconds(1));
        _source.Poll();

        Assert.Single(_statuses, s => s.State == SourceState.Connected);
        Assert.Equal(2, _snapshots.Count);
    }

    [Fact]
    public void Detects_stale_data_closes_and_reconnects_when_updates_resume()
    {
        var data = Fixture.LoadCapture();
        _access.Data = data;
        var pollTime = HwinfoHeader.Read(data).PollTimeUnixSeconds;

        _source.Poll();
        Assert.Equal(SourceState.Connected, _source.Status.State);

        // Plus de 5 s sans nouvelle date de relevé : données figées.
        _time.Advance(TimeSpan.FromSeconds(6));
        _source.Poll();
        Assert.Equal(SourceState.Stale, _source.Status.State);
        Assert.False(_access.IsOpen);
        Assert.Equal(1, _access.CloseCount);

        // HWiNFO reprend ses relevés : reconnexion automatique.
        Fixture.WriteInt64(data, HwinfoLayout.Header.PollTime, pollTime + 7);
        _time.Advance(TimeSpan.FromSeconds(1));
        _source.Poll();
        Assert.Equal(SourceState.Connected, _source.Status.State);
        Assert.Equal(2, _access.OpenCount);
    }

    [Fact]
    public void Hwinfo_closing_is_detected_then_reconnection_happens_on_restart()
    {
        _access.Data = Fixture.LoadCapture();
        _source.Poll();

        // HWiNFO se ferme : les données ne bougent plus, puis l'objet disparaît une fois notre accès refermé.
        _time.Advance(TimeSpan.FromSeconds(6));
        _source.Poll();
        _access.Data = null;
        _time.Advance(TimeSpan.FromSeconds(1));
        _source.Poll();
        Assert.Equal(SourceState.SourceNotRunning, _source.Status.State);

        // HWiNFO redémarre.
        var restarted = Fixture.LoadCapture();
        Fixture.WriteInt64(restarted, HwinfoLayout.Header.PollTime, HwinfoHeader.Read(restarted).PollTimeUnixSeconds + 60);
        _access.Data = restarted;
        _time.Advance(TimeSpan.FromSeconds(1));
        _source.Poll();
        Assert.Equal(SourceState.Connected, _source.Status.State);
    }

    [Fact]
    public void Inactive_signature_means_sharing_stopped()
    {
        var data = Fixture.LoadCapture();
        Fixture.WriteUInt32(data, HwinfoLayout.Header.Signature, 0);
        _access.Data = data;

        _source.Poll();

        Assert.Equal(SourceState.SharingDisabled, _source.Status.State);
        Assert.False(_access.IsOpen);
    }

    [Fact]
    public void Unsupported_layout_is_reported_without_snapshot()
    {
        var data = Fixture.LoadCapture();
        Fixture.WriteUInt32(data, HwinfoLayout.Header.SensorSize, 100);
        _access.Data = data;

        _source.Poll();

        Assert.Equal(SourceState.Incompatible, _source.Status.State);
        Assert.Empty(_snapshots);
    }

    [Fact]
    public void Read_error_becomes_a_status_and_the_next_cycle_recovers()
    {
        _access.Data = Fixture.LoadCapture();
        _access.NextReadError = new IOException("lecture impossible");

        _source.Poll();
        Assert.Equal(SourceState.Error, _source.Status.State);
        Assert.Equal("lecture impossible", _source.Status.Detail);

        _source.Poll();
        Assert.Equal(SourceState.Connected, _source.Status.State);
    }

    [Fact]
    public void Failing_subscriber_does_not_stop_other_subscribers()
    {
        _access.Data = Fixture.LoadCapture();
        var received = 0;
        _source.SnapshotAvailable += (_, _) => throw new InvalidOperationException("abonné défaillant");
        _source.SnapshotAvailable += (_, _) => received++;

        _source.Poll();

        Assert.Equal(1, received);
        Assert.Equal(SourceState.Connected, _source.Status.State);
    }

    [Theory]
    [InlineData(10, 100)]
    [InlineData(1000, 1000)]
    [InlineData(600_000, 60_000)]
    public void Interval_is_clamped(int requestedMs, int expectedMs)
    {
        _source.Interval = TimeSpan.FromMilliseconds(requestedMs);

        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), _source.Interval);
    }

    [Fact]
    public async Task Background_loop_publishes_then_stops_cleanly()
    {
        var access = new FakeSharedMemoryAccess { Data = Fixture.LoadCapture() };
        var source = new HwinfoSensorSource(TimeSpan.FromMilliseconds(100), access, new FakeProcessProbe(), TimeProvider.System);
        var received = new TaskCompletionSource<SensorSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.SnapshotAvailable += (_, s) => received.TrySetResult(s);

        source.Start();
        var snapshot = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        source.Dispose();

        Assert.Equal(402, snapshot.Readings.Count);
        Assert.False(access.IsOpen);
        Assert.Throws<ObjectDisposedException>(source.Start);
    }
}
