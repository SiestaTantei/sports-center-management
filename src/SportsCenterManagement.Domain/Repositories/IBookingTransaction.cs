namespace SportsCenterManagement.Domain.Repositories;

public interface IBookingTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}
