using System.IO.Pipes;
using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware.Driver;

namespace PcSensorStudio.Hardware.Tests;

/// <summary>Le service et l'application se parlent vraiment, sur un canal propre à chaque test, sans pilote ni service installé.</summary>
public sealed class SensorServiceTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);
    private static readonly RawDevice Cpu = new("/amdcpu/0", "Ryzen", SensorCategory.Cpu, [new(SensorType.Temperature, 2, "Core (Tctl/Tdie)", 54.4), new(SensorType.Voltage, 0, "Vcore", double.NaN)]);

    private readonly string _pipe = "pcss-test-" + Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _stop = new();

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    [Fact]
    public async Task Les_mesures_du_service_arrivent_intactes()
    {
        var server = Serve(() => new ServiceAnswer(ServiceAnswer.CurrentVersion, true, [Cpu]));
        var client = Client();

        var answer = await client.AskAsync();
        var again = await client.AskAsync();

        Assert.Equal(DriverState.Live, client.State);
        Assert.Equal(("/amdcpu/0", "Ryzen", SensorCategory.Cpu), (answer!.Devices[0].Id, answer.Devices[0].Name, answer.Devices[0].Category));
        Assert.Equal(Cpu.Sensors, answer.Devices[0].Sensors);
        Assert.Equal(Cpu.Sensors, again!.Devices[0].Sensors);

        await _stop.CancelAsync();
        await server.WaitAsync(Long);
    }

    [Theory]
    [InlineData(ServiceAnswer.CurrentVersion, false, DriverState.DriverMissing)]
    [InlineData(ServiceAnswer.CurrentVersion - 1, true, DriverState.Outdated)]
    public async Task Un_service_sans_pilote_ou_trop_ancien_est_signale(int version, bool isReady, DriverState expected)
    {
        _ = Serve(() => new ServiceAnswer(version, isReady, [Cpu]));
        var client = Client();

        await client.AskAsync();

        Assert.Equal(expected, client.State);
        Assert.Empty(client.Read(Long));
    }

    [Fact]
    public async Task Un_service_arrete_est_demarre_une_seule_fois_puis_repond()
    {
        var starts = 0;
        var client = Client(() => starts++);

        Assert.Null(await client.AskAsync());
        Assert.Null(await client.AskAsync());
        Assert.Equal((DriverState.Starting, 1), (client.State, starts));

        _ = Serve(() => new ServiceAnswer(ServiceAnswer.CurrentVersion, true, [Cpu]));
        Assert.NotNull(await client.AskAsync());
        Assert.Equal(DriverState.Live, client.State);
    }

    [Fact]
    public async Task Sans_service_installe_rien_n_est_demarre()
    {
        var client = new SensorServiceClient { PipeName = _pipe, IsInstalled = () => false, Start = () => Assert.Fail("démarré"), IsEnabled = true };

        await client.AskAsync();
        Assert.Equal(DriverState.NotInstalled, client.State);

        client.IsEnabled = false;
        await client.AskAsync();
        Assert.Equal(DriverState.Off, client.State);
    }

    [Fact]
    public async Task Un_programme_qui_ne_lit_pas_ne_bloque_pas_les_autres()
    {
        _ = Serve(() => new ServiceAnswer(ServiceAnswer.CurrentVersion, true, [Cpu]));
        await using var silent = new NamedPipeClientStream(".", _pipe, PipeDirection.In);
        await silent.ConnectAsync(5000);

        var client = Client();
        for (var i = 0; i < 40 && client.State != DriverState.Live; i++)
        {
            await client.AskAsync();
        }

        Assert.Equal(DriverState.Live, client.State);
    }

    [Fact]
    public async Task Le_service_s_arrete_quand_plus_personne_ne_lit()
    {
        var server = new SensorServer(() => new ServiceAnswer(ServiceAnswer.CurrentVersion, true, []), _pipe).RunAsync(TimeSpan.FromMilliseconds(100), _stop.Token);

        await server.WaitAsync(Long);

        Assert.True(server.IsCompletedSuccessfully);
    }

    [Theory]
    [InlineData(new byte[] { 255, 255, 255, 127 })]
    [InlineData(new byte[] { 0, 0, 0, 0 })]
    [InlineData(new byte[] { 2, 0, 0, 0, (byte)'{', (byte)'}' })]
    [InlineData(new byte[] { 3, 0, 0, 0, (byte)'a', (byte)'b', (byte)'c' })]
    public async Task Une_reponse_qui_n_est_pas_du_service_est_refusee(byte[] bytes) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => ServiceAnswer.ReadAsync(new MemoryStream(bytes), CancellationToken.None));

    private Task Serve(Func<ServiceAnswer> read) => new SensorServer(read, _pipe).RunAsync(Long, _stop.Token);

    private SensorServiceClient Client(Action? start = null) =>
        new() { PipeName = _pipe, IsInstalled = () => true, Start = start ?? (() => { }), IsEnabled = true };
}
