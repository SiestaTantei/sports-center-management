using Microsoft.EntityFrameworkCore.Storage;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation của <see cref="IUnitOfWork"/>.
/// Scoped theo request ⇒ dùng chung DbContext với mọi repository trong cùng request.
/// </summary>
public sealed class UnitOfWork(SportsCenterDbContext db) : IUnitOfWork
{
    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default)
    {
        // Đã có transaction bên ngoài ⇒ tham gia luôn, không mở transaction lồng nhau.
        if (db.Database.CurrentTransaction is not null)
            return JoinedTransaction.Instance;

        // READ COMMITTED (mặc định của PostgreSQL) + SELECT ... FOR UPDATE là đủ cho các nghiệp vụ hiện tại.
        var tx = await db.Database.BeginTransactionAsync(ct);
        return new EfTransaction(db, tx);
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    // ─────────────────────────────────────────────────────────────────────────

    private sealed class EfTransaction(SportsCenterDbContext db, IDbContextTransaction tx) : IUnitOfWorkTransaction
    {
        private bool _completed;

        public async Task CommitAsync(CancellationToken ct = default)
        {
            await tx.CommitAsync(ct);
            _completed = true;
        }

        public async Task RollbackAsync(CancellationToken ct = default)
        {
            if (_completed) return;
            await tx.RollbackAsync(ct);
            _completed = true;
            // Bỏ các entity đã sửa trong bộ nhớ để không vô tình SaveChanges lại sau rollback.
            db.ChangeTracker.Clear();
        }

        public async ValueTask DisposeAsync()
        {
            // Dispose khi chưa Commit (return sớm / exception) ⇒ ROLLBACK.
            if (!_completed)
            {
                try { await RollbackAsync(); }
                catch { /* connection có thể đã hỏng — dispose bên dưới sẽ tự huỷ transaction */ }
            }
            await tx.DisposeAsync();
        }
    }

    /// <summary>Scope tham gia transaction bên ngoài — Commit/Rollback do scope ngoài quyết định.</summary>
    private sealed class JoinedTransaction : IUnitOfWorkTransaction
    {
        public static readonly JoinedTransaction Instance = new();
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
