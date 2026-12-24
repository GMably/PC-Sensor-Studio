namespace PcSensorStudio.Hardware.Tests;

public sealed class ProcessorCountersTests
{
    [Fact]
    public void Chaque_coeur_a_sa_frequence_et_sa_consommation()
    {
        var sensors = ProcessorCounters.Describe(
            power: new() { ["RAPL_Package0_Core10_CORE"] = 7000, ["RAPL_Package0_Core2_CORE"] = 6500, ["RAPL_Package0_PKG"] = 70600, ["_Total"] = 0 },
            clock: new() { ["_Total"] = 4000, ["0,_Total"] = 4000, ["0,10"] = 4410, ["0,2"] = 4420, ["1,0"] = 4430 },
            utility: new() { ["_Total"] = 60 },
            performance: new() { ["_Total"] = 120 });

        Assert.Equal(
            [
                ("CPU Package", 70.6),
                ("CPU Clock", 4000),
                ("Average Effective Clock", 2000),
                ("Total CPU Utility", 60),
                ("CPU Thread #1 Clock", 4420),
                ("CPU Thread #2 Clock", 4410),
                ("CPU Thread #3 Clock", 4430),
                ("Core 2 Power", 6.5),
                ("Core 10 Power", 7),
            ],
            sensors.Select(s => (s.Name, s.Value)));
    }

    [Fact]
    public void Sans_compteur_rien_n_est_invente() =>
        Assert.All(ProcessorCounters.Describe([], [], [], []), s => Assert.Equal(double.NaN, s.Value));

    [Fact]
    public void Le_fichier_d_echange_est_converti_en_megaoctets()
    {
        Assert.Equal([25, 512, 2048], PageFile.Describe(524288, 131072, 4096).Select(s => s.Value));
        Assert.All(PageFile.Describe(0, 0, 4096), s => Assert.Equal(double.NaN, s.Value));
    }
}
