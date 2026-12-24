using LibreHardwareMonitor.Hardware;

namespace PcSensorStudio.Hardware.Tests;

public sealed class HardwareCaptureTests
{
    [Fact]
    public void Un_composant_en_panne_ne_bloque_pas_les_autres()
    {
        var failures = new List<string>();
        var capture = new HardwareCapture(LowLevelAccess.Available, (name, _) => failures.Add(name));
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
        new HardwareCapture(LowLevelAccess.Available, null).Capture(new FakeHardware(name, HardwareType.Network), devices);

        Assert.Equal(kept, devices.Count == 1);
    }

    [Theory]
    [InlineData(SensorType.Temperature, 0f, true, false)]
    [InlineData(SensorType.Temperature, -273.15f, true, false)]
    [InlineData(SensorType.Temperature, 41f, true, true)]
    [InlineData(SensorType.Fan, 0f, true, true)]
    [InlineData(SensorType.Factor, 0f, false, false)]
    [InlineData(SensorType.Factor, 12f, true, true)]
    public void Une_valeur_inventee_est_ecartee(SensorType type, float value, bool countersReadable, bool kept) =>
        Assert.Equal(kept, double.IsFinite(HardwareCapture.Clean(type, value, countersReadable)));

    [Theory]
    [InlineData(LowLevelAccess.Available, 55, 3)]
    [InlineData(LowLevelAccess.Available, double.NaN, 1)]
    [InlineData(LowLevelAccess.DriverMissing, 55, 1)]
    [InlineData(LowLevelAccess.AdministratorRequired, 55, 1)]
    public void Sans_pilote_seule_l_utilisation_du_processeur_est_gardee(LowLevelAccess access, double temperature, int expected)
    {
        List<RawSensor> sensors =
        [
            new(SensorType.Load, 0, "CPU Total", 12),
            new(SensorType.Temperature, 2, "Core (Tctl/Tdie)", temperature),
            new(SensorType.Voltage, 1, "Core (SVI2 TFN)", 1.55),
        ];

        Assert.Equal(expected, HardwareCapture.TrustedCpu(sensors, access).Count);
    }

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
