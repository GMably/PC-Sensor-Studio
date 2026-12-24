using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware.Tests;

public sealed class HardwareSensorSourceTests
{
    private static readonly SensorSnapshot Snapshot = new([], [], 1, new SourceInfo(DateTimeOffset.UnixEpoch, TimeSpan.Zero));

    [Fact]
    public void Une_lecture_en_echec_devient_un_etat_puis_la_suivante_reessaie()
    {
        var broken = true;
        using var source = new HardwareSensorSource(TimeSpan.FromSeconds(1), () => broken ? throw new InvalidOperationException("panne") : Snapshot);
        var states = new List<SourceState>();
        source.StatusChanged += (_, status) => states.Add(status.State);

        source.Poll();
        source.Poll();
        Assert.Null(source.LatestSnapshot);
        broken = false;
        source.Poll();
        source.Poll();

        Assert.Equal([SourceState.Error, SourceState.Connected], states);
        Assert.Same(Snapshot, source.LatestSnapshot);
    }

    [Fact]
    public void Un_abonne_defaillant_ne_prive_pas_les_autres()
    {
        using var source = new HardwareSensorSource(TimeSpan.FromSeconds(1), () => Snapshot);
        var received = 0;
        source.SnapshotAvailable += (_, _) => throw new InvalidOperationException();
        source.SnapshotAvailable += (_, _) => received++;

        source.Poll();

        Assert.Equal((1, SourceState.Connected), (received, source.Status.State));
    }

    [Fact]
    public async Task La_lecture_se_repete_s_accelere_sur_demande_et_s_arrete()
    {
        using var readings = new SemaphoreSlim(0);
        var source = new HardwareSensorSource(TimeSpan.FromMinutes(5), () =>
        {
            readings.Release();
            return Snapshot;
        });
        Assert.Equal(HardwareSensorSource.MaximumInterval, source.Interval);

        source.Start();
        Assert.True(await readings.WaitAsync(TimeSpan.FromSeconds(10)));
        source.Refresh();
        Assert.True(await readings.WaitAsync(TimeSpan.FromSeconds(10)));

        source.Dispose();
        source.Refresh();
        Assert.False(await readings.WaitAsync(TimeSpan.FromMilliseconds(200)));
        Assert.Throws<ObjectDisposedException>(source.Start);
    }
}
