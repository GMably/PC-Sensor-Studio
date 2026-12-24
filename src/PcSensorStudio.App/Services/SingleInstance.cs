using System.Windows.Threading;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Garantit qu'une seule copie de l'application tourne par session Windows (la version Dev compte à part).
/// </summary>
/// <remarks>
/// Si l'application est relancée (raccourci, double-clic), la nouvelle copie demande à la première d'afficher sa
/// fenêtre puis se ferme. Les deux copies ne liront donc jamais les capteurs en même temps.
/// </remarks>
public sealed class SingleInstance : IDisposable
{
    private static readonly string MutexName = @"Local\" + AppPaths.AppName + ".Instance";
    private static readonly string EventName = @"Local\" + AppPaths.AppName + ".Show";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequest;
    private RegisteredWaitHandle? _registration;

    private SingleInstance(Mutex mutex, EventWaitHandle showRequest)
    {
        _mutex = mutex;
        _showRequest = showRequest;
    }

    /// <summary>
    /// Tente de devenir la copie principale. Retourne <c>null</c> si une autre copie tourne déjà ; dans ce cas,
    /// si <paramref name="askToShow"/> est vrai, elle est priée d'afficher sa fenêtre.
    /// </summary>
    public static SingleInstance? TryAcquire(bool askToShow)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        if (createdNew)
        {
            return new SingleInstance(mutex, showRequest);
        }

        if (askToShow)
        {
            // Autorise la copie principale à passer sa fenêtre au premier plan (sinon Windows la ferait clignoter).
            Windowing.NativeMethods.AllowSetForegroundWindow(-1);
            showRequest.Set();
        }

        showRequest.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>Exécute <paramref name="onShowRequested"/> sur le fil de l'interface quand une autre copie est lancée.</summary>
    public void ListenForShowRequests(Dispatcher dispatcher, Action onShowRequested)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showRequest,
            (_, _) => dispatcher.BeginInvoke(onShowRequested),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _showRequest.Dispose();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Libéré depuis un autre fil : Windows le libère de toute façon à la fin du processus.
        }

        _mutex.Dispose();
    }
}
