using PcSensorStudio.HWiNFO.Access;

namespace PcSensorStudio.HWiNFO.Tests.Support;

/// <summary>Mémoire partagée simulée, alimentée par un tableau d'octets (en général la capture réelle).</summary>
internal sealed class FakeSharedMemoryAccess : ISharedMemoryAccess
{
    /// <summary>Contenu exposé. <c>null</c> : l'objet n'existe pas (HWiNFO fermé ou partage désactivé).</summary>
    public byte[]? Data { get; set; }

    /// <summary>Exception à lever lors de la prochaine lecture.</summary>
    public Exception? NextReadError { get; set; }

    public int OpenCount { get; private set; }

    public int CloseCount { get; private set; }

    public bool IsOpen { get; private set; }

    public long Capacity => IsOpen && Data is not null ? Data.Length : 0;

    public string? LastError => null;

    public OpenResult TryOpen()
    {
        if (Data is null)
        {
            return OpenResult.NotFound;
        }

        OpenCount++;
        IsOpen = true;
        return OpenResult.Opened;
    }

    public IDisposable AcquireLock(TimeSpan timeout) => new Releaser();

    public void Read(long offset, byte[] destination, int count)
    {
        if (NextReadError is { } error)
        {
            NextReadError = null;
            throw error;
        }

        Array.Copy(Data!, offset, destination, 0, count);
    }

    public void Close()
    {
        if (IsOpen)
        {
            CloseCount++;
        }

        IsOpen = false;
    }

    public void Dispose() => Close();

    private sealed class Releaser : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

internal sealed class FakeProcessProbe : IProcessProbe
{
    public bool Running { get; set; }

    public bool IsHwinfoRunning() => Running;
}

/// <summary>Horloge manuelle pour tester les délais sans attendre.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long _ticks = TimeSpan.TicksPerDay;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public override DateTimeOffset GetUtcNow() => new(_ticks, TimeSpan.Zero);

    public void Advance(TimeSpan delta) => _ticks += delta.Ticks;
}
