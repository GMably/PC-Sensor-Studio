using LibreHardwareMonitor.Hardware;

namespace PcSensorStudio.Hardware.Tests;

public sealed class HardwareCaptureTests
{
    [Fact]
    public void Un_composant_en_panne_ne_bloque_pas_les_autres()
    {
        var failures = new List<string>();
        var capture = new HardwareCapture((name, _) => failures.Add(name));
        var broken = new FakeHardware("En panne") { Broken = true };
        var healthy = new FakeHardware("Sain");

        Assert.Equal(["En panne", "Sain"], Read());
        Read();
        Assert.Equal(1, failures.Count(f => f == "En panne"));

        // Réparé puis de nouveau en panne : la seconde panne est signalée aussi.
        broken.Broken = false;
        Read();
        broken.Broken = true;
        Read();
        Assert.Equal(["En panne", "En panne"], failures);
        Assert.Equal(4, healthy.Updates);

        List<string> Read()
        {
            var devices = new List<RawDevice>();
            capture.Capture(broken, devices);
            capture.Capture(healthy, devices);
            return [.. devices.Select(d => d.Name)];
        }
    }

    [Theory]
    [InlineData("Ethernet", true)]
    [InlineData("Wi-Fi 2", true)]
    [InlineData("Connexion au réseau local* 8", false)]
    [InlineData("Ethernet-QoS Packet Scheduler-0000", false)]
    public void Les_cartes_reseau_internes_de_Windows_sont_ignorees(string name, bool kept)
    {
        var devices = new List<RawDevice>();
        new HardwareCapture(null).Capture(new FakeHardware(name, HardwareType.Network), devices);

        Assert.Equal(kept, devices.Count == 1);
    }

    [Theory]
    [InlineData(SensorType.Temperature, 0f, false)]
    [InlineData(SensorType.Temperature, -273.15f, false)]
    [InlineData(SensorType.Temperature, 41f, true)]
    [InlineData(SensorType.Fan, 0f, true)]
    public void Une_valeur_inventee_est_ecartee(SensorType type, float value, bool kept) =>
        Assert.Equal(kept, double.IsFinite(HardwareCapture.Clean(type, value)));

    [Theory]
    [InlineData(HardwareType.Cpu, SensorType.Load, true)]
    [InlineData(HardwareType.Cpu, SensorType.Temperature, false)]
    [InlineData(HardwareType.Cpu, SensorType.Voltage, false)]
    [InlineData(HardwareType.GpuNvidia, SensorType.Temperature, true)]
    public void Sans_pilote_seule_l_utilisation_du_processeur_est_gardee(HardwareType hardware, SensorType sensor, bool kept) =>
        Assert.Equal(kept, HardwareCapture.IsTrusted(hardware, sensor));

    private sealed class FakeHardware(string name, HardwareType type = HardwareType.GpuNvidia)
        : LibreHardwareMonitor.Hardware.Hardware(name, new Identifier("test", "0"), new NoSettings())
    {
        public bool Broken { get; set; }

        public int Updates { get; private set; }

        public override HardwareType HardwareType => type;

        public override void Update()
        {
            Updates++;
            if (Broken)
            {
                throw new InvalidOperationException("panne");
            }
        }
    }

    private sealed class NoSettings : ISettings
    {
        public bool Contains(string name) => false;

        public string GetValue(string name, string value) => value;

        public void Remove(string name)
        {
        }

        public void SetValue(string name, string value)
        {
        }
    }
}
