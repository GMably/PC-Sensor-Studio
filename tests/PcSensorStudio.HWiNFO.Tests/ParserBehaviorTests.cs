using System.Text;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.HWiNFO.Interop;
using PcSensorStudio.HWiNFO.Tests.Support;

namespace PcSensorStudio.HWiNFO.Tests;

public class ParserBehaviorTests
{
    [Fact]
    public void Same_data_keeps_layout_version_and_reuses_texts()
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var parser = new HwinfoParser();

        var (_, first) = parser.Parse(data, header);
        var version = parser.LayoutVersion;
        var (_, second) = parser.Parse(data, header);

        Assert.Equal(version, parser.LayoutVersion);
        Assert.Same(first[0].Label, second[0].Label);
        Assert.Same(first[^1].Unit, second[^1].Unit);
    }

    [Fact]
    public void Value_change_updates_values_without_changing_layout()
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var parser = new HwinfoParser();
        parser.Parse(data, header);
        var version = parser.LayoutVersion;

        var firstReading = (int)header.ReadingOffset;
        Fixture.WriteDouble(data, firstReading + HwinfoLayout.Reading.Value, 12345.5);
        Fixture.WriteDouble(data, firstReading + HwinfoLayout.Reading.Maximum, 99999);
        var (_, readings) = parser.Parse(data, header);

        Assert.Equal(version, parser.LayoutVersion);
        Assert.Equal(12345.5, readings[0].Value);
        Assert.Equal(99999, readings[0].Maximum);
    }

    [Fact]
    public void Label_change_bumps_layout_version()
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var parser = new HwinfoParser();
        parser.Parse(data, header);
        var version = parser.LayoutVersion;

        var labelOffset = (int)header.ReadingOffset + HwinfoLayout.Reading.LabelUserUtf8;
        Encoding.UTF8.GetBytes("Renamed\0").CopyTo(data, labelOffset);
        var (_, readings) = parser.Parse(data, header);

        Assert.True(parser.LayoutVersion > version);
        Assert.Equal("Renamed", readings[0].Label);
    }

    [Fact]
    public void Device_rename_refreshes_device_and_keeps_category()
    {
        var data = Fixture.LoadCapture();
        var header = HwinfoHeader.Read(data);
        var parser = new HwinfoParser();
        var (devicesBefore, _) = parser.Parse(data, header);
        var cpuIndex = Array.FindIndex(devicesBefore, d => d.Category == SensorCategory.Cpu);

        var nameOffset = (int)(header.SensorOffset + (cpuIndex * header.SensorSize)) + HwinfoLayout.Sensor.NameUserUtf8;
        Array.Clear(data, nameOffset, HwinfoLayout.StringLength);
        Encoding.UTF8.GetBytes("Mon processeur").CopyTo(data, nameOffset);
        var (devices, _) = parser.Parse(data, header);

        Assert.Equal("Mon processeur", devices[cpuIndex].Name);
        Assert.Equal(SensorCategory.Cpu, devices[cpuIndex].Category);
    }

    [Fact]
    public void Older_layout_without_utf8_fields_falls_back_to_ansi_fields()
    {
        // Disposition minimale d'avant les champs UTF-8 : composants de 264 octets, relevés de 316 octets.
        var data = new byte[48 + 264 + 316];
        Fixture.WriteUInt32(data, HwinfoLayout.Header.Signature, HwinfoLayout.ActiveSignature);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.Version, 1);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.SensorOffset, 48);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.SensorSize, 264);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.SensorCount, 1);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.ReadingOffset, 48 + 264);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.ReadingSize, 316);
        Fixture.WriteUInt32(data, HwinfoLayout.Header.ReadingCount, 1);

        Fixture.WriteUInt32(data, 48 + HwinfoLayout.Sensor.Id, 0xF0000300);
        Encoding.ASCII.GetBytes("CPU [#0]: Test").CopyTo(data, 48 + HwinfoLayout.Sensor.NameOriginal);

        var reading = 48 + 264;
        Fixture.WriteUInt32(data, reading + HwinfoLayout.Reading.Type, 7);
        Fixture.WriteUInt32(data, reading + HwinfoLayout.Reading.Id, 0x07000000);
        Encoding.ASCII.GetBytes("Total CPU Usage").CopyTo(data, reading + HwinfoLayout.Reading.LabelOriginal);
        Encoding.ASCII.GetBytes("%").CopyTo(data, reading + HwinfoLayout.Reading.Unit);
        Fixture.WriteDouble(data, reading + HwinfoLayout.Reading.Value, 42);

        var header = HwinfoHeader.Read(data);
        Assert.Equal(HeaderValidation.Valid, header.Validate(data.Length));
        Assert.Equal(0u, header.PollingPeriodMs);

        var (devices, readings) = new HwinfoParser().Parse(data, header);

        var device = Assert.Single(devices);
        Assert.Equal("CPU [#0]: Test", device.Name);
        Assert.Equal(SensorCategory.Cpu, device.Category);

        var single = Assert.Single(readings);
        Assert.Equal("Total CPU Usage", single.Label);
        Assert.Equal("%", single.Unit);
        Assert.Equal(SensorReadingType.Usage, single.Type);
        Assert.Equal(42, single.Value);
    }
}
