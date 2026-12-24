using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;

namespace PcSensorStudio.Hardware.Driver;

/// <summary>Où en est la lecture par le service.</summary>
public enum DriverState
{
    /// <summary>L'utilisateur ne s'en sert pas.</summary>
    Off,

    /// <summary>Le service n'est pas installé.</summary>
    NotInstalled,

    /// <summary>Le service démarre.</summary>
    Starting,

    /// <summary>Les capteurs sont lus.</summary>
    Live,

    /// <summary>Le service répond, mais PawnIO n'est plus installé ou ne répond pas.</summary>
    DriverMissing,

    /// <summary>Le service est trop ancien pour cette version de l'application.</summary>
    Outdated,

    /// <summary>Le service ne répond pas. Une nouvelle tentative suit.</summary>
    Unreachable,
}

/// <summary>Côté application : demande les mesures au service, sans jamais attendre sa réponse.</summary>
/// <param name="onFailure">Prévenu quand le service devient illisible, une seule fois par panne.</param>
internal sealed class SensorServiceClient(Action<string, Exception>? onFailure = null)
{
    private const int ConnectionTimeoutMs = 300;

    /// <summary>La première réponse est la plus longue : le service cherche les composants.</summary>
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Au-delà, le service qui ne s'ouvre pas est en panne, et plus en train de démarrer.</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(20);

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    private readonly HardwareCapture _failures = new(onFailure);
    private Task<ServiceAnswer?>? _pending;
    private IReadOnlyList<RawDevice> _devices = [];
    private long _receivedAt;
    private long _startedAt;
    private long _firstStartAt;
    private volatile bool _isEnabled;
    private volatile DriverState _state;

    /// <summary>Pour les tests : canal, présence du service et façon de le démarrer.</summary>
    internal string PipeName { get; init; } = SensorServer.PipeName;

    internal Func<bool> IsInstalled { get; init; } = () => DriverService.IsInstalled;

    internal Action Start { get; init; } = DriverService.Start;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            _isEnabled = value;
            _state = value ? DriverState.Starting : DriverState.Off;
        }
    }

    public DriverState State => _state;

    /// <summary>Dernières mesures reçues, et demande des suivantes. Vide si le service ne répond plus : rien ne reste figé.</summary>
    /// <param name="interval">Temps entre deux lectures : une réponse manquée ne vide pas les widgets.</param>
    public IReadOnlyList<RawDevice> Read(TimeSpan interval)
    {
        if (!_isEnabled)
        {
            _devices = [];
            return _devices;
        }

        if (_pending is null or { IsCompleted: true })
        {
            if (_pending?.Result is { } answer)
            {
                _devices = answer.Version >= ServiceAnswer.CurrentVersion && answer.IsDriverReady ? answer.Devices : [];
                _receivedAt = Stopwatch.GetTimestamp();
            }

            _pending = Task.Run(AskAsync);
        }

        if (_devices.Count > 0 && Stopwatch.GetElapsedTime(_receivedAt) > (3 * interval) + TimeSpan.FromSeconds(1))
        {
            _devices = [];
        }

        return _devices;
    }

    /// <summary>Une demande complète. Ne lève jamais d'exception : vide si le service n'a pas répondu.</summary>
    internal async Task<ServiceAnswer?> AskAsync()
    {
        ServiceAnswer? answer = null;
        var state = DriverState.Unreachable;
        try
        {
            if (!IsInstalled())
            {
                state = DriverState.NotInstalled;
            }
            else if (await ConnectAsync().ConfigureAwait(false) is { } pipe)
            {
                await using (pipe.ConfigureAwait(false))
                {
                    using var patience = new CancellationTokenSource(AnswerTimeout);
                    answer = await ServiceAnswer.ReadAsync(pipe, patience.Token).ConfigureAwait(false);
                }

                _firstStartAt = 0;
                state = answer switch
                {
                    { Version: < ServiceAnswer.CurrentVersion } => DriverState.Outdated,
                    { IsDriverReady: false } => DriverState.DriverMissing,
                    _ => DriverState.Live,
                };
                _failures.Try("Service de lecture", () => { });
            }
            else if (_firstStartAt == 0 || Stopwatch.GetElapsedTime(_firstStartAt) < StartTimeout)
            {
                state = DriverState.Starting;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _failures.Try("Service de lecture", () => throw ex);
        }

        // Désactivé pendant la demande : l'état reste « désactivé ».
        if (_isEnabled)
        {
            _state = state;
        }

        return answer;
    }

    /// <summary>Se connecte au service, ou le démarre s'il est arrêté (la demande suivante aboutira).</summary>
    private async Task<NamedPipeClientStream?> ConnectAsync()
    {
        // Anonyme : si un autre programme se faisait passer pour le service, il ne pourrait pas agir au nom de l'utilisateur.
        var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.In, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
        try
        {
            await pipe.ConnectAsync(ConnectionTimeoutMs).ConfigureAwait(false);
            return pipe;
        }
        catch (TimeoutException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        if (_startedAt == 0 || Stopwatch.GetElapsedTime(_startedAt) >= RetryDelay)
        {
            _startedAt = Stopwatch.GetTimestamp();
            _firstStartAt = _firstStartAt == 0 ? _startedAt : _firstStartAt;
            Start();
        }

        return null;
    }
}
