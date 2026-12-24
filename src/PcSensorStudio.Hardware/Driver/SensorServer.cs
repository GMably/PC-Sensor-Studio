using System.Diagnostics;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace PcSensorStudio.Hardware.Driver;

/// <summary>
/// Côté service : envoie les mesures à chaque programme qui se connecte, puis raccroche. Rien de ce que le programme envoie n'est lu :
/// le service, très privilégié, ne peut recevoir aucun ordre.
/// </summary>
/// <param name="read">Lit les capteurs.</param>
/// <param name="pipeName">Nom du canal (les tests ont le leur).</param>
internal sealed class SensorServer(Func<ServiceAnswer> read, string pipeName = SensorServer.PipeName)
{
    public const string PipeName = "PcSensorStudio.Sensors";

    /// <summary>Deux programmes à la fois reçoivent la même lecture : le matériel n'est pas interrogé plus souvent.</summary>
    private static readonly TimeSpan MinimumAge = TimeSpan.FromMilliseconds(200);

    /// <summary>Temps laissé à un programme pour recevoir sa réponse, avant de passer au suivant.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private byte[] _answer = [];
    private long _answeredAt;

    /// <summary>Répond jusqu'à l'arrêt demandé, ou jusqu'à ce que plus personne ne se connecte pendant <paramref name="idle"/>.</summary>
    public async Task RunAsync(TimeSpan idle, CancellationToken token)
    {
        // Une seule place, et refus si le nom est déjà pris : aucun autre programme ne peut répondre à la place du service.
        using var pipe = NamedPipeServerStreamAcl.Create(
            pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 0, 64 * 1024, Access());
        while (true)
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
            wait.CancelAfter(idle);
            try
            {
                await pipe.WaitForConnectionAsync(wait.Token).ConfigureAwait(false);
                await AnswerAsync(pipe, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (wait.IsCancellationRequested && !pipe.IsConnected)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException)
            {
                // Programme fermé en pleine réponse, ou trop lent. La pause évite de tourner à vide si l'erreur se répète.
                await Task.Delay(50, CancellationToken.None).ConfigureAwait(false);
            }

            if (token.IsCancellationRequested)
            {
                return;
            }

            try
            {
                pipe.Disconnect();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException)
            {
                // Déjà déconnecté.
            }
        }
    }

    private async Task AnswerAsync(NamedPipeServerStream pipe, CancellationToken token)
    {
        if (_answer.Length == 0 || Stopwatch.GetElapsedTime(_answeredAt) >= MinimumAge)
        {
            _answer = read().ToBytes();
            _answeredAt = Stopwatch.GetTimestamp();
        }

        using var patience = CancellationTokenSource.CreateLinkedTokenSource(token);
        patience.CancelAfter(Patience);
        await pipe.WriteAsync(_answer, patience.Token).ConfigureAwait(false);

        // Raccrocher effacerait ce qui n'est pas encore reçu : c'est le programme qui raccroche, une fois servi.
        await pipe.ReadAsync(new byte[1], patience.Token).ConfigureAwait(false);
    }

    /// <summary>Lecture seule pour les utilisateurs présents devant ce PC et les administrateurs ; aucun accès depuis le réseau.</summary>
    private static PipeSecurity Access()
    {
        using var self = WindowsIdentity.GetCurrent();
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(self.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        foreach (var reader in new[] { WellKnownSidType.InteractiveSid, WellKnownSidType.BuiltinAdministratorsSid })
        {
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(reader, null), PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        }

        return security;
    }
}
