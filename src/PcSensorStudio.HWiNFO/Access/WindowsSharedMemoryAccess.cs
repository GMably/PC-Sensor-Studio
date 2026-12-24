using System.IO.MemoryMappedFiles;
using PcSensorStudio.HWiNFO.Interop;

namespace PcSensorStudio.HWiNFO.Access;

/// <summary>
/// Accès en lecture seule à <c>Global\HWiNFO_SENS_SM2</c>.
/// </summary>
/// <remarks>
/// La mémoire partagée est ouverte en lecture seule ; l'application n'écrit jamais dedans.
/// La vue couvre toute la zone réservée par HWiNFO (environ 27 Mo d'adresses), mais seules les pages
/// effectivement lues consomment de la mémoire.
/// </remarks>
internal sealed class WindowsSharedMemoryAccess : ISharedMemoryAccess
{
    private MemoryMappedFile? _file;
    private MemoryMappedViewAccessor? _view;
    private Mutex? _mutex;

    public bool IsOpen => _view is not null;

    public long Capacity => _view?.Capacity ?? 0;

    public string? LastError { get; private set; }

    public OpenResult TryOpen()
    {
        Close();
        LastError = null;

        try
        {
            _file = MemoryMappedFile.OpenExisting(HwinfoLayout.MapName, MemoryMappedFileRights.Read);
            _view = _file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        }
        catch (FileNotFoundException)
        {
            Close();
            return OpenResult.NotFound;
        }
        catch (UnauthorizedAccessException ex)
        {
            Close();
            LastError = ex.Message;
            return OpenResult.AccessDenied;
        }
        catch (IOException ex)
        {
            Close();
            LastError = ex.Message;
            return OpenResult.Failed;
        }

        // Le mutex est facultatif : sans lui, la lecture reste possible (risque minime de lire une mise à jour en cours).
        try
        {
            _mutex = Mutex.OpenExisting(HwinfoLayout.MutexName);
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException or IOException)
        {
            _mutex = null;
        }

        return OpenResult.Opened;
    }

    public IDisposable AcquireLock(TimeSpan timeout)
    {
        var mutex = _mutex;
        if (mutex is null)
        {
            return NoLock.Instance;
        }

        try
        {
            return mutex.WaitOne(timeout) ? new MutexLock(mutex) : NoLock.Instance;
        }
        catch (AbandonedMutexException)
        {
            // HWiNFO s'est arrêté en détenant le verrou : il nous appartient désormais, on le rendra.
            return new MutexLock(mutex);
        }
        catch (ObjectDisposedException)
        {
            return NoLock.Instance;
        }
    }

    public void Read(long offset, byte[] destination, int count)
    {
        var view = _view ?? throw new InvalidOperationException(L.T("La mémoire partagée n'est pas ouverte."));
        var read = view.ReadArray(offset, destination, 0, count);
        if (read != count)
        {
            throw new IOException(L.T("Lecture incomplète de la mémoire partagée ({0} octets sur {1}).", read, count));
        }
    }

    public void Close()
    {
        _view?.Dispose();
        _view = null;
        _file?.Dispose();
        _file = null;
        _mutex?.Dispose();
        _mutex = null;
    }

    public void Dispose() => Close();

    private sealed class MutexLock(Mutex mutex) : IDisposable
    {
        private Mutex? _mutex = mutex;

        public void Dispose()
        {
            var held = Interlocked.Exchange(ref _mutex, null);
            if (held is null)
            {
                return;
            }

            try
            {
                held.ReleaseMutex();
            }
            catch (Exception ex) when (ex is ApplicationException or ObjectDisposedException)
            {
                // Verrou déjà rendu ou fermé : rien à faire.
            }
        }
    }

    private sealed class NoLock : IDisposable
    {
        public static readonly NoLock Instance = new();

        public void Dispose()
        {
        }
    }
}
