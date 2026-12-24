using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.Hardware.Tests;

/// <summary>Valeurs relevées sur un Ryzen 7 7800X3D et une ASRock B850M Steel Legend WiFi, comparées à HWiNFO.</summary>
public sealed class DriverReaderTests
{
    private const string Board = "ASRock B850M Steel Legend WiFi";
    private readonly HashSet<(string Device, int Index)> _spinning = [];

    [Fact]
    public void Du_processeur_on_garde_ce_que_Windows_ne_donne_pas() => Assert.Equal(
        ["Core (Tctl/Tdie)", "CCD1 (Tdie)", "Core (SVI2 TFN)", "Fabric", "SOC Power"],
        Names(
            SensorCategory.Cpu,
            new(SensorType.Load, 0, "CPU Total", 12),
            new(SensorType.Temperature, 2, "Core (Tctl/Tdie)", 54.4),
            new(SensorType.Temperature, 3, "CCD1 (Tdie)", 37.9),
            new(SensorType.Temperature, 9, "CPU Core #1 Distance to TjMax", 40),
            new(SensorType.Voltage, 2, "Core #1 VID", 0.53),
            new(SensorType.Voltage, 0, "Core (SVI2 TFN)", 1.2),
            new(SensorType.Clock, 3, "Core #1", 4841),
            new(SensorType.Clock, 20, "Fabric", 2000),
            new(SensorType.Power, 0, "Package", 44.4),
            new(SensorType.Power, 1, "Core #1 (SMU)", 1.2),
            new(SensorType.Power, 9, "SOC Power", 14),
            new(SensorType.Factor, 0, "Core #1", 48.5)));

    [Fact]
    public void Une_prise_de_ventilateur_vide_n_est_pas_montree()
    {
        Assert.Equal(["Chassis Fan #1", "Chassis Fan #1"], Names(SensorCategory.Motherboard, [.. Fans(2591)]));

        // Un ventilateur qui s'arrête après avoir tourné reste là, à 0 tr/min.
        Assert.Equal(["Chassis Fan #1", "Chassis Fan #1"], Names(SensorCategory.Motherboard, [.. Fans(0)]));

        static RawSensor[] Fans(double speed) =>
        [
            new(SensorType.Fan, 3, "Chassis Fan #1", speed), new(SensorType.Fan, 4, "Chassis Fan #2", 0),
            new(SensorType.Control, 3, "Chassis Fan #1", 100), new(SensorType.Control, 4, "Chassis Fan #2", 26),
        ];
    }

    [Fact]
    public void Les_tensions_fausses_de_cette_carte_sont_corrigees_ou_ecartees()
    {
        RawSensor[] voltages = [new(SensorType.Voltage, 0, "Vcore", 2.2), new(SensorType.Voltage, 2, "AVCC", 3.41), new(SensorType.Voltage, 9, "CPU Termination", 0.9)];

        Assert.Equal([1.1, 3.41], DriverReader.Keep(SensorCategory.Motherboard, Board, "/lpc", voltages, _spinning).Select(s => s.Value));
        Assert.Equal([2.2, 3.41, 0.9], DriverReader.Keep(SensorCategory.Motherboard, "Autre carte", "/lpc", voltages, _spinning).Select(s => s.Value));
    }

    [Theory]
    [InlineData(-61)]
    [InlineData(0)]
    [InlineData(127)]
    [InlineData(double.NaN)]
    public void Une_sonde_non_branchee_n_a_pas_de_valeur(double celsius) => Assert.Equal(
        double.NaN,
        Assert.Single(DriverReader.Keep(SensorCategory.Motherboard, Board, "/lpc", [new(SensorType.Temperature, 1, "CPU", celsius)], _spinning)).Value);

    [Fact]
    public void D_une_barrette_seule_la_temperature_mesuree_est_gardee() => Assert.Equal(
        ["DIMM #1"],
        Names(
            SensorCategory.Memory,
            new(SensorType.Temperature, 0, "DIMM #1", 33.75),
            new(SensorType.Temperature, 3, "Thermal Sensor High Limit", 55),
            new(SensorType.Data, 50, "Capacity", 16),
            new(SensorType.Timing, 22, "tAA (CAS Latency Time)", 16.67)));

    [Fact]
    public void La_temperature_rejoint_le_processeur_deja_lu_et_la_carte_mere_s_ajoute()
    {
        var devices = new List<RawDevice> { new("/amdcpu/0", "Ryzen", SensorCategory.Cpu, [new(SensorType.Load, 0, "CPU Total", 12)]) };

        HardwareReader.Merge(
            devices,
            [
                new("/amdcpu/0", "Ryzen", SensorCategory.Cpu, [new(SensorType.Temperature, 2, "Core (Tctl/Tdie)", 54)]),
                new("/lpc/nct6799d/0", Board, SensorCategory.Motherboard, [new(SensorType.Fan, 1, "CPU Fan #1", 1054), new(SensorType.Control, 1, "CPU Fan #1", 26)]),
            ]);
        var snapshot = new SnapshotBuilder().Build(devices, new SourceInfo(DateTimeOffset.UnixEpoch, TimeSpan.Zero));

        Assert.Equal(["Ryzen", Board], snapshot.Devices.Select(d => d.Name));

        // Le nom que HWiNFO lui donnait : les widgets créés avec lui la retrouvent.
        Assert.Equal(
            [("Total CPU Usage", SensorCategory.Cpu), ("CPU (Tctl/Tdie)", SensorCategory.Cpu), ("CPU Fan #1", SensorCategory.Fans), ("CPU Fan #1 PWM", SensorCategory.Motherboard)],
            snapshot.Readings.Select(r => (r.Label, r.Category)));
    }

    private IEnumerable<string> Names(SensorCategory category, params RawSensor[] sensors) =>
        DriverReader.Keep(category, Board, "/composant", sensors, _spinning).Select(s => s.Name);
}
