using PcSensorStudio.Core.Sensors;
using PcSensorStudio.HWiNFO.Interop;
using PcSensorStudio.HWiNFO.Tests.Support;

namespace PcSensorStudio.HWiNFO.Tests;

/// <summary>
/// Vérifie la lecture de la disposition binaire sur une capture réelle (HWiNFO64 8.60, interface 2.1,
/// Ryzen 7 7800X3D, RX 7900 XT, ASRock B850M Steel Legend WiFi).
/// </summary>
public class CaptureParsingTests
{
    private static (HwinfoHeader Header, SensorDevice[] Devices, SensorReading[] Readings) ParseCapture()
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        Assert.Equal(HeaderValidation.Valid, header.Validate(data.Length));
        var (devices, readings) = new HwinfoParser().Parse(data, header);
        return (header, devices, readings);
    }

    [Fact]
    public void Header_matches_the_captured_interface()
    {
        var (header, _, _) = ParseCapture();

        Assert.True(header.IsActive);
        Assert.Equal(2u, header.Version);
        Assert.Equal(1u, header.Revision);
        Assert.Equal(48u, header.SensorOffset);
        Assert.Equal(392u, header.SensorSize);
        Assert.Equal(22u, header.SensorCount);
        Assert.Equal(460u, header.ReadingSize);
        Assert.Equal(402u, header.ReadingCount);
        Assert.Equal(1000u, header.PollingPeriodMs);

        // Date du relevé cohérente (secondes Unix, décembre 2026).
        var pollTime = DateTimeOffset.FromUnixTimeSeconds(header.PollTimeUnixSeconds);
        Assert.Equal(2026, pollTime.Year);
    }

    [Fact]
    public void All_devices_and_readings_are_parsed_and_linked()
    {
        var (_, devices, readings) = ParseCapture();

        Assert.Equal(22, devices.Length);
        Assert.Equal(402, readings.Length);
        Assert.All(readings, r => Assert.InRange(r.DeviceIndex, 0, devices.Length - 1));
        Assert.All(readings, r => Assert.Equal(devices[r.DeviceIndex].Key, r.Key.Device));
        Assert.All(readings, r => Assert.NotEqual(SensorReadingType.None, r.Type));
        Assert.All(readings, r => Assert.True(double.IsFinite(r.Value), r.Label));
        Assert.All(readings, r => Assert.False(string.IsNullOrWhiteSpace(r.Label)));
    }

    [Fact]
    public void Reading_keys_are_unique()
    {
        var (_, _, readings) = ParseCapture();

        Assert.Equal(readings.Length, readings.Select(r => r.Key).Distinct().Count());
    }

    [Fact]
    public void Texts_are_decoded_without_replacement_characters()
    {
        var (_, devices, readings) = ParseCapture();

        Assert.All(devices, d => Assert.DoesNotContain('\uFFFD', d.Name));
        Assert.All(readings, r => Assert.DoesNotContain('\uFFFD', r.Label));
        Assert.All(readings, r => Assert.DoesNotContain('\uFFFD', r.Unit));
        Assert.All(
            readings.Where(r => r.Type == SensorReadingType.Temperature),
            r => Assert.Equal("°C", r.Unit));
    }

    [Fact]
    public void Utf8_label_field_matches_the_ansi_field_for_ascii_labels()
    {
        // Contrôle croisé de la position des champs UTF-8 (316 et 444) avec les champs ANSI historiques (140 et 268).
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var (_, readings) = new HwinfoParser().Parse(data, header);

        for (var i = 0; i < readings.Length; i++)
        {
            var offset = (int)(header.ReadingOffset + (i * header.ReadingSize));
            var element = data.AsSpan(offset, (int)header.ReadingSize);
            var ansiLabel = HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Reading.LabelUser, HwinfoLayout.StringLength));
            var ansiUnit = HwinfoTextDecoder.DecodeAnsi(element.Slice(HwinfoLayout.Reading.Unit, HwinfoLayout.UnitLength));

            if (ansiLabel.All(char.IsAscii))
            {
                Assert.Equal(ansiLabel, readings[i].Label);
            }

            if (ansiUnit.All(char.IsAscii))
            {
                Assert.Equal(ansiUnit, readings[i].Unit);
            }
        }
    }

    [Theory]
    [InlineData("CPU [#0]: AMD Ryzen 7 7800X3D", SensorCategory.Cpu)]
    [InlineData("dGPU [#0]: AMD Radeon RX 7900 XT", SensorCategory.Gpu)]
    [InlineData("ASRock B850M Steel Legend WiFi (Nuvoton NCT6796D-S)", SensorCategory.Motherboard)]
    [InlineData("ASRock B850M Steel Legend WiFi (AMD Chipset)", SensorCategory.Motherboard)]
    [InlineData("Memory Timings", SensorCategory.Memory)]
    [InlineData("System: ASRock B850M Steel Legend WiFi", SensorCategory.System)]
    public void Known_devices_are_categorized(string name, SensorCategory expected)
    {
        var (_, devices, _) = ParseCapture();

        var device = Assert.Single(devices, d => d.Name == name);
        Assert.Equal(expected, device.Category);
    }

    [Fact]
    public void Storage_network_and_memory_modules_are_categorized()
    {
        var (_, devices, _) = ParseCapture();

        Assert.Equal(8, devices.Count(d => d.Category == SensorCategory.Storage));
        Assert.Equal(2, devices.Count(d => d.Name.StartsWith("DDR5 DIMM", StringComparison.Ordinal) && d.Category == SensorCategory.Memory));
        Assert.Single(devices, d => d.Category == SensorCategory.Network);
    }

    [Fact]
    public void Fans_memory_usage_and_network_rates_are_exposed()
    {
        var (_, _, readings) = ParseCapture();

        var fans = readings.Where(r => r.Type == SensorReadingType.Fan).ToList();
        Assert.NotEmpty(fans);
        Assert.All(fans, f => Assert.Equal(SensorCategory.Fans, f.Category));
        Assert.All(fans, f => Assert.Equal("RPM", f.Unit));

        var memoryLoad = Assert.Single(readings, r => r.Label == "Physical Memory Load");
        Assert.Equal(SensorCategory.Memory, memoryLoad.Category);
        Assert.Equal("%", memoryLoad.Unit);
        Assert.InRange(memoryLoad.Value, 0, 100);

        var upload = Assert.Single(readings, r => r.Label == "Current UP rate");
        Assert.Equal(SensorCategory.Network, upload.Category);
        Assert.Equal("KB/s", upload.Unit);
    }

    [Fact]
    public void Disk_serial_numbers_are_masked_in_the_capture()
    {
        var (_, devices, _) = ParseCapture();

        Assert.All(
            devices.Where(d => d.Category == SensorCategory.Storage),
            d => Assert.Matches(@"\(X+\)", d.Name));
    }
}
