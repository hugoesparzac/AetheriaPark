namespace AetheriaPark.Data.Features.Rides;

public interface IRideWriteLock : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
