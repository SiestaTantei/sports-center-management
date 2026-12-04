using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class MembershipPlanConfiguration : IEntityTypeConfiguration<MembershipPlan>
{
    public void Configure(EntityTypeBuilder<MembershipPlan> b)
    {
        b.ToTable("membership_plans");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)          .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.Code)        .HasColumnName("code").HasMaxLength(30).IsRequired();
        b.Property(x => x.Name)        .HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.Description) .HasColumnName("description");
        b.Property(x => x.DurationDays).HasColumnName("duration_days").IsRequired();
        b.Property(x => x.MaxClasses)  .HasColumnName("max_classes");
        b.Property(x => x.Price)       .HasColumnName("price").HasColumnType("numeric(12,2)").IsRequired();
        b.Property(x => x.Benefits)    .HasColumnName("benefits").HasColumnType("jsonb").HasDefaultValue("[]");
        b.Property(x => x.IsActive)    .HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        b.Property(x => x.CreatedAt)   .HasColumnName("created_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)   .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("uq_membership_plans_code");
        b.HasIndex(x => x.IsActive).HasDatabaseName("idx_membership_plans_active");
    }
}
