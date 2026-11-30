namespace SportsCenterManagement.Domain.Repositories;

/// <summary>
/// Generic repository contract — CRUD chung cho mọi aggregate.
/// Repository cụ thể kế thừa và bổ sung query đặc thù của nghiệp vụ.
/// </summary>
public interface IBaseRepository<T> where T : class
{
    Task<T?> GetByIdAsync(object id, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
