using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace SportsCenterManagement.Infrastructure.Realtime;

/// <summary>Bắt mọi SaveChanges để biết entity nào vừa đổi (gồm cả job nền).</summary>
public sealed class RealtimeSaveChangesInterceptor(RealtimeChangeCollector collector) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null) collector.Stage(eventData.Context.ChangeTracker);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null) collector.Stage(eventData.Context.ChangeTracker);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        collector.Promote();
        if (eventData.Context?.Database.CurrentTransaction is null)
            collector.FlushAsync().GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        collector.Promote();
        // Đang trong transaction ⇒ đợi COMMIT (RealtimeTransactionInterceptor) mới đẩy.
        if (eventData.Context?.Database.CurrentTransaction is null)
            await collector.FlushAsync(cancellationToken);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => collector.DropStaged();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        collector.DropStaged();
        return Task.CompletedTask;
    }
}

/// <summary>Đẩy sự kiện sau COMMIT; bỏ khi ROLLBACK.</summary>
public sealed class RealtimeTransactionInterceptor(RealtimeChangeCollector collector) : DbTransactionInterceptor
{
    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        collector.FlushAsync().GetAwaiter().GetResult();

    public override Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        collector.FlushAsync(cancellationToken);

    public override void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) =>
        collector.DiscardAll();

    public override Task TransactionRolledBackAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        collector.DiscardAll();
        return Task.CompletedTask;
    }
}
