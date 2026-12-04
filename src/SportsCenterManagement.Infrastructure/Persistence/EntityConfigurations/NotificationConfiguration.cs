using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Message).HasColumnName("message").HasMaxLength(1000).IsRequired();
        b.Property(x => x.Type).HasColumnName("type").HasMaxLength(30).HasDefaultValue("GENERAL").IsRequired();
        b.Property(x => x.RelatedUrl).HasColumnName("related_url").HasMaxLength(500);
        b.Property(x => x.IsRead).HasColumnName("is_read").HasDefaultValue(false).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()").IsRequired();
        b.Property(x => x.ReadAt).HasColumnName("read_at");

        b.HasIndex(x => x.UserId).HasDatabaseName("idx_notifications_user_id");
        b.HasIndex(x => new { x.UserId, x.IsRead }).HasDatabaseName("idx_notifications_user_is_read");

        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.SetNull);
    }
}
