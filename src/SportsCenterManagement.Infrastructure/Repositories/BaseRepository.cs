using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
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

    public virtual async Task<T?> GetByIdForUpdateAsync(object id, CancellationToken ct = default)
    {
        if (Db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                $"{typeof(T).Name}: GetByIdForUpdateAsync phải được gọi bên trong transaction " +
                "(IUnitOfWork.BeginTransactionAsync). Ngoài transaction, khoá sẽ nhả ngay lập tức.");

        var (table, keyColumn, keyProperty) = ResolveTableAndKey();
        var key = Convert.ChangeType(id, keyProperty.ClrType);

        // Nếu entity đã được track từ trước, dữ liệu trong bộ nhớ có thể cũ hơn dữ liệu
        // mà request khác vừa commit trong lúc ta chờ khoá ⇒ cần reload sau khi khoá.
        var wasTracked = Db.ChangeTracker.Entries<T>()
            .Any(e => Equals(e.Property(keyProperty.Name).CurrentValue, key));

        // table/keyColumn lấy từ EF metadata (không phải input người dùng); id truyền bằng tham số {0}.
        // Dùng ToListAsync (không compose thêm) để EF gửi nguyên câu SQL có FOR UPDATE.
        var sql = $"SELECT * FROM {table} WHERE \"{keyColumn}\" = {{0}} FOR UPDATE";
        var entity = (await Set.FromSqlRaw(sql, key).ToListAsync(ct)).FirstOrDefault();

        if (entity is not null && wasTracked)
            await Db.Entry(entity).ReloadAsync(ct);

        return entity;
    }

    public virtual async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Set.AddAsync(entity, ct);

    public virtual void Update(T entity) =>
        Set.Update(entity);

    public virtual void Remove(T entity) =>
        Set.Remove(entity);

    public virtual async Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        await Db.SaveChangesAsync(ct);

    private (string Table, string KeyColumn, IProperty KeyProperty) ResolveTableAndKey()
    {
        var entityType = Db.Model.FindEntityType(typeof(T))
            ?? throw new InvalidOperationException($"{typeof(T).Name} không được map trong DbContext.");

        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException($"{typeof(T).Name} không map tới bảng.");
        var schema = entityType.GetSchema();

        var keyProperty = entityType.FindPrimaryKey()?.Properties.SingleOrDefault()
            ?? throw new InvalidOperationException($"{typeof(T).Name} phải có khoá chính 1 cột để dùng FOR UPDATE.");
        var keyColumn = keyProperty.GetColumnName(StoreObjectIdentifier.Table(tableName, schema))!;

        var table = schema is null ? $"\"{tableName}\"" : $"\"{schema}\".\"{tableName}\"";
        return (table, keyColumn, keyProperty);
    }
}
