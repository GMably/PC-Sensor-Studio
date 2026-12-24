using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware.Tests;

public sealed class SnapshotBuilderTests
{
    private static readonly SourceInfo Source = new(DateTimeOffset.UnixEpoch, TimeSpan.Zero);

    /// <summary>Les widgets enregistrés contiennent ces clés : si ce test échoue, ils perdent tous leurs capteurs.</summary>
    [Fact]
    public void La_cle_d_un_capteur_ne_change_jamais()
    {
        var gpu = Device("/gpu-nvidia/0", SensorCategory.Gpu, new RawSensor(SensorType.Temperature, 0, "GPU Core", 47));

        Assert.Equal("3FDA9938:343573592:16381C08", Assert.Single(new SnapshotBuilder().Build([gpu], Source).Readings).Key.ToString());
    }

    [Fact]
    public void Aucune_cle_n_est_partagee()
    {
        // Bien plus de capteurs qu'un vrai PC, dont deux au même numéro (cartes NVIDIA) et deux composants au même identifiant.
        var devices = Enumerable.Range(0, 60).Select(d => Device(
            $"/composant/{Math.Min(d, 58)}",
            SensorCategory.Other,
            [.. Enum.GetValues<SensorType>().SelectMany(t => Enumerable.Range(0, 12).SelectMany(i =>
                new[] { new RawSensor(t, i, "A", 1), new RawSensor(t, i, "B", 1) }))])).ToList();

        var snapshot = new SnapshotBuilder().Build(devices, Source);

        Assert.Equal(60, snapshot.Devices.Select(d => d.Key).Distinct().Count());
        Assert.Equal(60 * Enum.GetValues<SensorType>().Length * 24, snapshot.Readings.Select(r => r.Key).Distinct().Count());
    }

    [Fact]
    public void Une_batterie_garde_sa_cle_entre_la_charge_et_la_decharge()
    {
        var builder = new SnapshotBuilder();
        var charge = builder.Build([Device("/battery/0", SensorCategory.Battery, new RawSensor(SensorType.Power, 0, "Charge Rate", 30))], Source);
        var discharge = builder.Build([Device("/battery/0", SensorCategory.Battery, new RawSensor(SensorType.Power, 0, "Discharge Rate", 12))], Source);

        Assert.Equal(charge.Readings[0].Key, discharge.Readings[0].Key);
        Assert.Equal(12, discharge.Readings[0].Maximum);
        Assert.NotEqual(charge.LayoutVersion, discharge.LayoutVersion);
    }

    [Fact]
    public void Minimum_maximum_et_moyenne_ignorent_les_lectures_manquees()
    {
        var builder = new SnapshotBuilder();
        Build(40);
        Build(60);
        var missed = Build(double.NaN);

        Assert.Equal(double.NaN, missed.Readings[0].Value);
        Assert.Equal((40, 60, 50), (missed.Readings[0].Minimum, missed.Readings[0].Maximum, missed.Readings[0].Average));
        Assert.Equal(Build(50).LayoutVersion, missed.LayoutVersion);

        SensorSnapshot Build(double value) =>
            builder.Build([Device("/cpu/0", SensorCategory.Cpu, new RawSensor(SensorType.Temperature, 0, "Core", value))], Source);
    }

    [Fact]
    public void Un_capteur_jamais_lu_reste_absent()
    {
        var snapshot = new SnapshotBuilder().Build([Device("/cpu/0", SensorCategory.Cpu, new RawSensor(SensorType.Temperature, 0, "Core", double.NaN))], Source);

        Assert.Empty(snapshot.Readings);
        Assert.Empty(snapshot.Devices);
    }

    [Fact]
    public void Les_unites_sont_celles_de_l_application()
    {
        var snapshot = new SnapshotBuilder().Build(
            [Device("/nic/0", SensorCategory.Network, new RawSensor(SensorType.Throughput, 0, "Download Speed", 2048), new RawSensor(SensorType.Fan, 0, "Fan", 900))],
            Source);

        Assert.Equal((2, "KB/s"), (snapshot.Readings[0].Value, snapshot.Readings[0].Unit));
        Assert.Equal((900, "RPM", SensorCategory.Fans), (snapshot.Readings[1].Value, snapshot.Readings[1].Unit, snapshot.Readings[1].Category));
    }

    [Fact]
    public void La_memoire_est_en_megaoctets_et_la_memoire_vive_ne_se_confond_pas_avec_la_memoire_virtuelle()
    {
        RawSensor[] sensors = [new(SensorType.Load, 0, "Memory", 50), new(SensorType.Data, 0, "Memory Used", 16)];
        var snapshot = new SnapshotBuilder().Build(
            [new("/ram", "Total Memory", SensorCategory.Memory, sensors), new("/vram", "Virtual Memory", SensorCategory.Memory, sensors)],
            Source);

        Assert.Equal(
            ["Physical Memory Load", "Physical Memory Used", "Virtual Memory Load", "Virtual Memory Used"],
            snapshot.Readings.Select(r => r.OriginalLabel));
        Assert.Equal((16384, "MB"), (snapshot.Readings[1].Value, snapshot.Readings[1].Unit));
    }

    private static RawDevice Device(string id, SensorCategory category, params RawSensor[] sensors) => new(id, id, category, sensors);
}
