using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)        .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.ActorId)   .HasColumnName("actor_id");
        b.Property(x => x.Action)    .HasColumnName("action").HasMaxLength(80).IsRequired();
        b.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(50).IsRequired();
        b.Property(x => x.EntityId)  .HasColumnName("entity_id").HasMaxLength(50).IsRequired();
        b.Property(x => x.OldValues) .HasColumnName("old_values").HasColumnType("jsonb");
        b.Property(x => x.NewValues) .HasColumnName("new_values").HasColumnType("jsonb");
        b.Property(x => x.IpAddress) .HasColumnName("ip_address").HasMaxLength(45);
        b.Property(x => x.CreatedAt) .HasColumnName("created_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.CreatedAt).HasDatabaseName("idx_audit_logs_created_at");
        b.HasIndex(x => new { x.EntityType, x.EntityId }).HasDatabaseName("idx_audit_logs_entity");

        // ActorId FK — SET NULL khi user bị xoá (giữ log)
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.SetNull);
    }
}
