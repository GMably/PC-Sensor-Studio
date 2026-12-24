using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Profiles;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Hardware.Tests;

/// <summary>
/// Vérifie, sur un PC d'exemple aux noms donnés par la lecture directe, que les widgets proposés trouvent les bons capteurs, que
/// rien n'est inventé quand un capteur manque et que les widgets créés avec HWiNFO retrouvent les leurs.
/// </summary>
public sealed class WidgetPresetsTests
{
    private const string Gpu = "NVIDIA GeForce RTX 4070";

    private static readonly SensorSnapshot Pc = Build(Cpu(), Graphics("/gpu-nvidia/0"), Ram(), VirtualMemory(), Disk(), Network("Ethernet", 900));

    [Theory]
    [InlineData(SensorPreset.CpuUsage, "Total CPU Usage", "%")]
    [InlineData(SensorPreset.CpuPower, "CPU Package Power", "W")]
    [InlineData(SensorPreset.CpuClock, "CPU Clock", "MHz")]
    [InlineData(SensorPreset.GpuUsage, "GPU Core Load", "%")]
    [InlineData(SensorPreset.GpuTemperature, "GPU Temperature", "°C")]
    [InlineData(SensorPreset.GpuHotspot, "GPU Hot Spot Temperature", "°C")]
    [InlineData(SensorPreset.GpuPower, "GPU Power", "W")]
    [InlineData(SensorPreset.GpuVoltage, "GPU Core Voltage", "V")]
    [InlineData(SensorPreset.GpuClock, "GPU Clock", "MHz")]
    [InlineData(SensorPreset.VramUsed, "GPU Memory Allocated", "MB")]
    [InlineData(SensorPreset.VramActivity, "GPU Memory Controller Load", "%")]
    [InlineData(SensorPreset.VramTemperature, "GPU Memory Junction Temperature", "°C")]
    [InlineData(SensorPreset.VramClock, "GPU Memory Clock", "MHz")]
    [InlineData(SensorPreset.RamLoad, "Physical Memory Load", "%")]
    [InlineData(SensorPreset.RamUsed, "Physical Memory Used", "MB")]
    [InlineData(SensorPreset.RamAvailable, "Physical Memory Available", "MB")]
    [InlineData(SensorPreset.NetworkDownload, "Current DL rate", "KB/s")]
    [InlineData(SensorPreset.NetworkUpload, "Current UP rate", "KB/s")]
    public void Chaque_capteur_classique_est_trouve(SensorPreset preset, string label, string unit)
    {
        var reading = SensorPresets.Find(Pc, preset);

        Assert.NotNull(reading);
        Assert.Equal((label, unit), (reading.OriginalLabel, reading.Unit));
    }

    [Theory]
    [InlineData(SensorPreset.CpuTemperature)]
    [InlineData(SensorPreset.CpuCcdTemperature)]
    [InlineData(SensorPreset.CpuVoltage)]
    public void Ce_que_Windows_ne_donne_pas_reste_absent(SensorPreset preset) => Assert.Null(SensorPresets.Find(Pc, preset));

    [Fact]
    public void Un_capteur_manquant_est_laisse_de_cote()
    {
        var withoutGpu = Build(Cpu(), Ram());

        Assert.DoesNotContain(WidgetFactory.CreatePanoramic(withoutGpu).Items, i => i.Label is "GPU" or "Temp. GPU" or "VRAM");
        Assert.Empty(WidgetFactory.CreateGauge(withoutGpu, SensorPreset.GpuTemperature).Items);
        Assert.Equal(WidgetItemKind.Clock, Assert.Single(WidgetFactory.CreatePanoramic(null).Items).Kind);
    }

    [Theory]
    [InlineData(PanelTemplate.Cpu)]
    [InlineData(PanelTemplate.Gpu)]
    [InlineData(PanelTemplate.Ram)]
    [InlineData(PanelTemplate.Vram)]
    public void Les_panneaux_trouvent_leurs_capteurs_et_tiennent_dans_leur_cadre(PanelTemplate template)
    {
        var panel = PanelFactory.Create(template, Pc).Normalize();

        Assert.NotEmpty(panel.Items);
        Assert.All(panel.Items, item =>
        {
            Assert.NotNull(WidgetItemFactory.Resolve(Pc, item));
            Assert.InRange(item.Panel!.Y + PanelLayout.EstimateHeight(item), 0, panel.Height!.Value);
            Assert.InRange(item.Panel.X, 0, panel.Width!.Value);
        });
    }

    [Fact]
    public void Les_profils_prets_a_l_emploi_n_utilisent_que_des_capteurs_existants()
    {
        var items = ProfileTemplates.Create(Pc).SelectMany(t => t.Widgets).SelectMany(w => w.Items).Where(i => i.Kind == WidgetItemKind.Sensor).ToList();

        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.NotNull(WidgetItemFactory.Resolve(Pc, item)));
    }

    [Theory]
    [InlineData("CPU [#0]: AMD Ryzen 5 5600", "Total CPU Usage", "Total CPU Usage")]
    [InlineData("CPU [#0]: AMD Ryzen 5 5600: Enhanced", "CPU Package Power", "CPU Package Power")]
    [InlineData("System: ASRock B850M", "Physical Memory Used", "Physical Memory Used")]
    [InlineData("GPU [#0]: NVIDIA GeForce RTX 4070: ASUS DUAL", "GPU Temperature", "GPU Temperature")]
    [InlineData("GPU [#0]: NVIDIA GeForce RTX 4070: ASUS DUAL", "GPU Utilization", "GPU Core Load")]
    [InlineData("S.M.A.R.T.: KINGSTON SNV2S1000G (XXXX) [C:]", "Drive Temperature", "Drive Temperature")]
    [InlineData("Network: RealTek Semiconductor RTL8125", "Current DL rate", "Current DL rate")]
    [InlineData("GPU [#0]: NVIDIA GeForce RTX 3080: MSI", "GPU Temperature", null)]
    [InlineData("S.M.A.R.T.: Samsung SSD 990 PRO (XXXX) [D:]", "Drive Temperature", null)]
    [InlineData("CPU [#0]: AMD Ryzen 5 5600: Enhanced", "CPU (Tctl/Tdie)", null)]
    [InlineData("CPU [#0]: AMD Ryzen 5 5600", "Average Effective Clock", "Average Effective Clock")]
    [InlineData("CPU [#0]: AMD Ryzen 5 5600: Enhanced", "Core 0 Power", "Core 0 Power")]
    [InlineData("System: ASRock B850M", "Virtual Memory Committed", "Virtual Memory Used")]
    [InlineData("System: ASRock B850M", "Page File Usage", "Page File Usage")]
    [InlineData("Network: RealTek Semiconductor RTL8125", "Total DL", "Data Downloaded")]
    [InlineData("Drive: KINGSTON SNV2S1000G (XXXX) [C:]", "Read Rate", "Read Rate")]
    [InlineData("Drive: Samsung SSD 990 PRO (XXXX) [D:]", "Read Rate", null)]
    public void Un_widget_cree_avec_HWiNFO_retrouve_son_capteur_ou_reste_vide(string device, string label, string? expected)
    {
        var item = new WidgetItem { Sensor = "F0000300:0:07000000", DeviceHint = device, LabelHint = label };

        Assert.Equal(expected, WidgetItemFactory.Resolve(Pc, item)?.OriginalLabel);
    }

    [Fact]
    public void Entre_deux_composants_possibles_rien_n_est_choisi()
    {
        var snapshot = Build(Graphics("/gpu-nvidia/0"), Graphics("/gpu-nvidia/1"), Network("Ethernet", 900), Network("Wi-Fi", 20));

        Assert.Null(Resolve($"GPU [#0]: {Gpu}: ASUS", "GPU Temperature"));
        Assert.Null(Resolve("Network: RealTek Semiconductor RTL8125", "Current DL rate"));

        SensorReading? Resolve(string device, string label) =>
            WidgetItemFactory.Resolve(snapshot, new WidgetItem { Sensor = "F0000300:0:07000000", DeviceHint = device, LabelHint = label });
    }

    [Fact]
    public void Un_nouveau_widget_retrouve_son_capteur_par_ses_noms_quand_son_identifiant_change()
    {
        var reading = SensorPresets.Find(Pc, SensorPreset.GpuTemperature)!;
        var item = WidgetItemFactory.FromReading(Pc, reading, "Temp. GPU");

        Assert.Equal((reading.Key.ToString(), "GPU Temperature", Gpu), (item.Sensor, item.LabelHint, item.DeviceHint));
        Assert.Same(reading, WidgetItemFactory.Resolve(Pc, item with { Sensor = "DEADBEEF:0:00000000" }));
        Assert.Null(WidgetItemFactory.Resolve(Pc, item with { Sensor = "DEADBEEF:0:00000000", LabelHint = "Capteur inexistant" }));
    }

    private static SensorSnapshot Build(params RawDevice[] devices) =>
        new SnapshotBuilder().Build(devices, new SourceInfo(DateTimeOffset.UnixEpoch, TimeSpan.Zero));

    private static RawDevice Cpu() => new("/amdcpu/0", "AMD Ryzen 5 5600", SensorCategory.Cpu,
    [
        new(SensorType.Load, 0, "CPU Total", 12),
        new(SensorType.Load, 1, "CPU Core Max", 40),
        new(SensorType.Power, 0, "CPU Package", 71),
        new(SensorType.Power, 1, "Core 0 Power", 7),
        new(SensorType.Clock, 0, "Average Effective Clock", 900),
        new(SensorType.Clock, 0, "CPU Clock", 4448),
    ]);

    private static RawDevice Graphics(string id) => new(id, Gpu, SensorCategory.Gpu,
    [
        new(SensorType.Voltage, 0, "GPU Core", 1.05),
        new(SensorType.Clock, 0, "GPU Core", 2475),
        new(SensorType.Clock, 4, "GPU Memory", 10501),
        new(SensorType.Temperature, 0, "GPU Core", 47),
        new(SensorType.Temperature, 2, "GPU Hot Spot", 58),
        new(SensorType.Temperature, 3, "GPU Memory Junction", 62),
        new(SensorType.Load, 0, "GPU Core", 33),
        new(SensorType.Load, 1, "GPU Memory Controller", 20),
        new(SensorType.Load, 3, "GPU Memory", 25),
        new(SensorType.Fan, 1, "GPU Fan 1", 1200),
        new(SensorType.Power, 0, "GPU Package", 90),
        new(SensorType.SmallData, 0, "GPU Memory Free", 9000),
        new(SensorType.SmallData, 1, "GPU Memory Used", 3000),
        new(SensorType.SmallData, 2, "GPU Memory Total", 12282),
        new(SensorType.SmallData, 3, "D3D Dedicated Memory Used", 2500),
    ]);

    private static RawDevice Ram() => new("/ram", "Total Memory", SensorCategory.Memory,
        [new(SensorType.Load, 0, "Memory", 50), new(SensorType.Data, 0, "Memory Used", 16), new(SensorType.Data, 1, "Memory Available", 16)]);

    private static RawDevice VirtualMemory() => new("/vram", "Virtual Memory", SensorCategory.Memory,
        [new(SensorType.Load, 0, "Memory", 80), new(SensorType.Data, 0, "Memory Used", 40), new(SensorType.Data, 1, "Memory Available", 10), new(SensorType.Load, 0, "Page File Usage", 13)]);

    private static RawDevice Disk() => new("/disk/0", "KINGSTON SNV2S1000G", SensorCategory.Storage,
        [new(SensorType.Temperature, 0, "Drive Temperature", 47), new(SensorType.Throughput, 0, "Read Rate", 1048576), new(SensorType.Factor, 0, "Drive Warning", 0)]);

    private static RawDevice Network(string name, double received) => new($"/nic/{name}", name, SensorCategory.Network,
        [new(SensorType.Data, 3, "Data Downloaded", received), new(SensorType.Throughput, 7, "Upload Speed", 4096), new(SensorType.Throughput, 8, "Download Speed", 8192)]);
}
