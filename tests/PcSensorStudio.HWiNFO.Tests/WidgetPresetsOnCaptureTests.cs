using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;
using PcSensorStudio.HWiNFO.Interop;
using PcSensorStudio.HWiNFO.Tests.Support;

namespace PcSensorStudio.HWiNFO.Tests;

/// <summary>
/// Vérifie, sur la capture réelle, que les widgets proposés par défaut trouvent les bons capteurs
/// et qu'aucune valeur n'est inventée quand un capteur manque.
/// </summary>
public class WidgetPresetsOnCaptureTests
{
    private static readonly SourceInfo Source = new("HWiNFO", "2.1", null, DateTimeOffset.UnixEpoch, TimeSpan.Zero);

    private static SensorSnapshot CaptureSnapshot(Func<SensorReading, bool>? keep = null)
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var (devices, readings) = new HwinfoParser().Parse(data, header);
        return new SensorSnapshot(devices, keep is null ? readings : readings.Where(keep).ToArray(), 1, Source);
    }

    [Theory]
    [InlineData(SensorPreset.CpuUsage, "Total CPU Usage", "%")]
    [InlineData(SensorPreset.CpuTemperature, "CPU (Tctl/Tdie)", "°C")]
    [InlineData(SensorPreset.CpuPower, "CPU Package Power", "W")]
    [InlineData(SensorPreset.GpuUsage, "GPU Utilization", "%")]
    [InlineData(SensorPreset.GpuTemperature, "GPU Temperature", "°C")]
    [InlineData(SensorPreset.GpuHotspot, "GPU Hot Spot Temperature", "°C")]
    [InlineData(SensorPreset.GpuPower, "Total Board Power (TBP)", "W")]
    [InlineData(SensorPreset.VramUsed, "GPU D3D Memory Dedicated", "MB")]
    [InlineData(SensorPreset.RamLoad, "Physical Memory Load", "%")]
    [InlineData(SensorPreset.RamUsed, "Physical Memory Used", "MB")]
    [InlineData(SensorPreset.NetworkDownload, "Current DL rate", "KB/s")]
    [InlineData(SensorPreset.NetworkUpload, "Current UP rate", "KB/s")]
    [InlineData(SensorPreset.CpuCcdTemperature, "CPU CCD1 (Tdie)", "°C")]
    [InlineData(SensorPreset.CpuVoltage, "CPU VDDCR_VDD Voltage (SVI3 TFN)", "V")]
    [InlineData(SensorPreset.CpuClock, "Average Effective Clock", "MHz")]
    [InlineData(SensorPreset.GpuVoltage, "GPU Core Voltage (VDDCR_GFX)", "V")]
    [InlineData(SensorPreset.GpuClock, "GPU Front End Clock", "MHz")]
    [InlineData(SensorPreset.RamAvailable, "Physical Memory Available", "MB")]
    [InlineData(SensorPreset.VramActivity, "GPU Memory Controller Utilization", "%")]
    [InlineData(SensorPreset.VramTemperature, "GPU Memory Junction Temperature", "°C")]
    [InlineData(SensorPreset.VramClock, "GPU Memory Clock", "MHz")]
    public void Preset_finds_the_expected_reading(SensorPreset preset, string label, string unit)
    {
        var reading = SensorPresets.Find(CaptureSnapshot(), preset);

        Assert.NotNull(reading);
        Assert.Equal(label, reading.OriginalLabel);
        Assert.Equal(unit, reading.Unit);
    }

    [Fact]
    public void Panoramic_widget_contains_the_clock_and_eight_sensors()
    {
        var snapshot = CaptureSnapshot();

        var widget = WidgetFactory.CreatePanoramic(snapshot);

        Assert.Equal(WidgetKind.Panoramic, widget.Kind);
        Assert.Equal(WidgetItemKind.Clock, widget.Items[0].Kind);
        Assert.Equal(9, widget.Items.Count);
        Assert.All(widget.Items.Skip(1), item => Assert.NotNull(WidgetItemFactory.Resolve(snapshot, item)));
    }

    [Theory]
    [InlineData(PanelTemplate.Cpu, 7)]
    [InlineData(PanelTemplate.Gpu, 7)]
    [InlineData(PanelTemplate.Ram, 5)] // courbe, charge, mémoire utilisée et deux barrettes
    [InlineData(PanelTemplate.Vram, 5)]
    public void Panels_find_their_sensors_and_fit_in_their_frame(PanelTemplate template, int count)
    {
        var snapshot = CaptureSnapshot();

        var panel = PanelFactory.Create(template, snapshot).Normalize();

        Assert.Equal(count, panel.Items.Count);
        Assert.Equal(PanelLayout.DefaultHeight, panel.Height);
        Assert.All(panel.Items, item =>
        {
            Assert.NotNull(WidgetItemFactory.Resolve(snapshot, item));
            Assert.InRange(item.Panel!.Y + PanelLayout.EstimateHeight(item), 0, panel.Height!.Value);
            Assert.InRange(item.Panel.X, 0, panel.Width!.Value);
        });
    }

    [Fact]
    public void Panel_shows_both_processor_temperatures_ccd_first()
    {
        var items = PanelFactory.Create(PanelTemplate.Cpu, CaptureSnapshot()).Items.ToList();

        var ccd = items.FindIndex(i => i.LabelHint == "CPU CCD1 (Tdie)");
        var control = items.FindIndex(i => i.LabelHint == "CPU (Tctl/Tdie)");

        Assert.True(items[ccd].Panel!.X < items[control].Panel!.X);
        Assert.Equal(items[ccd].Panel!.Y, items[control].Panel!.Y);
    }

    [Fact]
    public void Missing_sensors_are_left_out_rather_than_invented()
    {
        // Simule un PC sans carte graphique dédiée.
        var snapshot = CaptureSnapshot(r => r.Category != SensorCategory.Gpu);

        var panoramic = WidgetFactory.CreatePanoramic(snapshot);
        var gauge = WidgetFactory.CreateGauge(snapshot, SensorPreset.GpuTemperature);

        Assert.Equal(6, panoramic.Items.Count);
        Assert.DoesNotContain(panoramic.Items, i => i.Label is "GPU" or "Temp. GPU" or "VRAM");
        Assert.Empty(gauge.Items);
    }

    [Fact]
    public void Without_data_only_the_clock_is_proposed()
    {
        var widget = WidgetFactory.CreatePanoramic(null);

        Assert.Single(widget.Items);
        Assert.Equal(WidgetItemKind.Clock, widget.Items[0].Kind);
    }

    [Fact]
    public void Item_is_found_again_by_its_names_when_its_identifier_changes()
    {
        var snapshot = CaptureSnapshot();
        var reading = SensorPresets.Find(snapshot, SensorPreset.CpuTemperature)!;
        var item = WidgetItemFactory.FromReading(snapshot, reading) with { Sensor = "DEADBEEF:0:00000000" };

        var resolved = WidgetItemFactory.Resolve(snapshot, item);

        Assert.Same(reading, resolved);
    }

    [Fact]
    public void Unknown_item_resolves_to_nothing()
    {
        var item = new WidgetItem { Sensor = "DEADBEEF:0:00000000", LabelHint = "Capteur inexistant" };

        Assert.Null(WidgetItemFactory.Resolve(CaptureSnapshot(), item));
    }

    [Fact]
    public void Item_keeps_the_original_names_for_later()
    {
        var snapshot = CaptureSnapshot();
        var reading = SensorPresets.Find(snapshot, SensorPreset.GpuTemperature)!;

        var item = WidgetItemFactory.FromReading(snapshot, reading, "Temp. GPU");

        Assert.Equal(reading.Key.ToString(), item.Sensor);
        Assert.Equal("Temp. GPU", item.Label);
        Assert.Equal("GPU Temperature", item.LabelHint);
        Assert.StartsWith("dGPU [#0]", item.DeviceHint);
    }
}

/// <summary>Profils prêts à l'emploi composés à partir de la capture réelle.</summary>
public class ProfileTemplatesOnCaptureTests
{
    [Fact]
    public void Ready_made_profiles_use_only_sensors_that_exist()
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var (devices, readings) = new HwinfoParser().Parse(data, header);
        var snapshot = new SensorSnapshot(devices, readings, 1, new SourceInfo("HWiNFO", "2.1", null, DateTimeOffset.UnixEpoch, TimeSpan.Zero));

        var templates = Core.Profiles.ProfileTemplates.Create(snapshot);

        var items = templates.SelectMany(t => t.Widgets).SelectMany(w => w.Items).Where(i => i.Kind == WidgetItemKind.Sensor).ToList();
        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.NotNull(WidgetItemFactory.Resolve(snapshot, item)));

        var complete = templates.Single(t => t.Name == "Monitoring complet");
        Assert.Equal(
            [WidgetKind.Panoramic, WidgetKind.Graph, WidgetKind.Detailed, WidgetKind.Detailed],
            complete.Widgets.Select(w => w.Kind));
        Assert.Equal(4, complete.Widgets[3].Items.Count);
    }
}
