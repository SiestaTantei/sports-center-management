using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

/// <summary>
/// Generic base — CRUD chung cho mọi aggregate.
/// Repository cụ thể kế thừa và chỉ bổ sung query đặc thù.
/// </summary>
public abstract class BaseRepository<T>(SportsCenterDbContext db) : IBaseRepository<T>
    where T : class
{
    protected readonly SportsCenterDbContext Db = db;
    protected readonly DbSet<T> Set = db.Set<T>();

    public virtual async Task<T?> GetByIdAsync(object id, CancellationToken ct = default) =>
        await Set.FindAsync([id], ct);

    public virtual async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Set.AddAsync(entity, ct);

    public virtual void Update(T entity) =>
        Set.Update(entity);

    public virtual void Remove(T entity) =>
        Set.Remove(entity);

    public virtual async Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        await Db.SaveChangesAsync(ct);
}
