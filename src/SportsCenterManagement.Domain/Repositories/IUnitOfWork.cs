namespace SportsCenterManagement.Domain.Repositories;

/// <summary>
/// Unit of Work — gom nhiều thao tác của nhiều repository vào CÙNG MỘT transaction DB.
///
/// Mọi repository được inject trong 1 request đều dùng chung 1 DbContext (Scoped),
/// nên chỉ cần mở transaction ở đây là toàn bộ repository tự động tham gia.
///
/// Cách dùng chuẩn (xem docs/04-unit-of-work-guide.md):
/// <code>
/// await using var tx = await unitOfWork.BeginTransactionAsync(ct);
///
/// var session = await sessionRepo.GetByIdForUpdateAsync(id, ct); // SELECT ... FOR UPDATE
/// if (session is null) return ServiceResult.Failure(...);         // return sớm → tự ROLLBACK
///
/// session.EnrolledCount++;
/// await unitOfWork.SaveChangesAsync(ct);
/// await tx.CommitAsync(ct);                                        // chỉ COMMIT khi mọi thứ hợp lệ
/// </code>
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Mở transaction mới. Nếu đang ở trong một transaction khác (service A gọi service B),
    /// trả về scope "tham gia" transaction ngoài — Commit/Rollback của scope trong là no-op,
    /// quyền quyết định COMMIT thuộc về scope ngoài cùng.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);

    /// <summary>Lưu mọi thay đổi đang được track của toàn bộ repository.</summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>
/// Transaction đang mở. Dispose mà chưa Commit ⇒ tự động ROLLBACK
/// (kể cả khi return sớm hoặc có exception), nên luôn dùng với <c>await using</c>.
/// </summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
