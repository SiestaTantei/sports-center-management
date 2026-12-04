namespace SportsCenterManagement.Domain.Repositories;

/// <summary>
/// Generic repository contract — CRUD chung cho mọi aggregate.
/// Repository cụ thể kế thừa và bổ sung query đặc thù của nghiệp vụ.
/// </summary>
public interface IBaseRepository<T> where T : class
{
    Task<T?> GetByIdAsync(object id, CancellationToken ct = default);

    /// <summary>
    /// <c>SELECT * FROM {table} WHERE id = @id FOR UPDATE</c> — khoá dòng tới khi transaction kết thúc.
    /// Request khác muốn khoá cùng dòng sẽ phải CHỜ ⇒ chống race-condition
    /// (đặt lớp quá sĩ số, xác nhận thanh toán 2 lần...).
    /// <para>
    /// BẮT BUỘC gọi bên trong <see cref="IUnitOfWork.BeginTransactionAsync"/>, nếu không sẽ throw.
    /// Không kèm Include — cần navigation thì load riêng SAU khi đã khoá.
    /// </para>
    /// </summary>
    Task<T?> GetByIdForUpdateAsync(object id, CancellationToken ct = default);

    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
