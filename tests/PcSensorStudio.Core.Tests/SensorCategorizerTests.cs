using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Tests;

public class SensorCategorizerTests
{
    [Theory]
    [InlineData("CPU [#0]: AMD Ryzen 7 7800X3D", SensorCategory.Cpu)]
    [InlineData("CPU [#0]: AMD Ryzen 7 7800X3D: Enhanced", SensorCategory.Cpu)]
    [InlineData("GPU [#0]: NVIDIA GeForce RTX 4080", SensorCategory.Gpu)]
    [InlineData("dGPU [#0]: AMD Radeon RX 7900 XT", SensorCategory.Gpu)]
    [InlineData("iGPU [#0]: AMD Radeon Graphics", SensorCategory.Gpu)]
    [InlineData("S.M.A.R.T.: Samsung SSD 990 PRO", SensorCategory.Storage)]
    [InlineData("Drive: Samsung SSD 990 PRO", SensorCategory.Storage)]
    [InlineData("Network: Intel Ethernet", SensorCategory.Network)]
    [InlineData("DDR5 DIMM [#1]: Corsair", SensorCategory.Memory)]
    [InlineData("Memory Timings", SensorCategory.Memory)]
    [InlineData("Battery: Li-ion", SensorCategory.Battery)]
    [InlineData("Corsair PSU", SensorCategory.PowerSupply)]
    [InlineData("System: ASRock B850M", SensorCategory.System)]
    [InlineData("ASUS ROG (Nuvoton NCT6798D)", SensorCategory.Motherboard)]
    [InlineData("Gigabyte (ITE IT8689E)", SensorCategory.Motherboard)]
    [InlineData("ASRock B850M (AMD Chipset)", SensorCategory.Motherboard)]
    [InlineData("RTSS", SensorCategory.Other)]
    [InlineData("Windows Hardware Errors (WHEA)", SensorCategory.Other)]
    public void Device_categories(string name, SensorCategory expected)
    {
        Assert.Equal(expected, SensorCategorizer.CategorizeDevice(name));
    }

    [Fact]
    public void Fan_readings_go_to_fans_whatever_their_device()
    {
        Assert.Equal(
            SensorCategory.Fans,
            SensorCategorizer.CategorizeReading(SensorCategory.Motherboard, SensorReadingType.Fan, "CPU"));
        Assert.Equal(
            SensorCategory.Fans,
            SensorCategorizer.CategorizeReading(SensorCategory.Gpu, SensorReadingType.Fan, "GPU Fan"));
    }

    [Theory]
    [InlineData("Physical Memory Load", SensorCategory.Memory)]
    [InlineData("Virtual Memory Committed", SensorCategory.Memory)]
    [InlineData("Page File Usage", SensorCategory.Memory)]
    [InlineData("Uptime", SensorCategory.System)]
    public void System_memory_readings_go_to_memory(string label, SensorCategory expected)
    {
        Assert.Equal(expected, SensorCategorizer.CategorizeReading(SensorCategory.System, SensorReadingType.Other, label));
    }

    [Fact]
    public void Other_readings_keep_their_device_category()
    {
        Assert.Equal(
            SensorCategory.Gpu,
            SensorCategorizer.CategorizeReading(SensorCategory.Gpu, SensorReadingType.Temperature, "GPU Temperature"));
    }
}
