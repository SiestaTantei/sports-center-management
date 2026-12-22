using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> b)
    {
        b.ToTable("subscriptions");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)                   .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.MemberId)             .HasColumnName("member_id").IsRequired();
        b.Property(x => x.PlanId)               .HasColumnName("plan_id").IsRequired();
        b.Property(x => x.SourceSubscriptionId) .HasColumnName("source_subscription_id");
        b.Property(x => x.StartDate)            .HasColumnName("start_date").HasColumnType("date").IsRequired();
        b.Property(x => x.EndDate)              .HasColumnName("end_date").HasColumnType("date").IsRequired();
        b.Property(x => x.RemainingClasses)     .HasColumnName("remaining_classes");
        b.Property(x => x.Status)               .HasColumnName("status").HasMaxLength(20).HasDefaultValue("PENDING_PAYMENT").IsRequired();
        b.Property(x => x.FrozenAt)             .HasColumnName("frozen_at").HasColumnType("date");
        b.Property(x => x.FrozenUntil)          .HasColumnName("frozen_until").HasColumnType("date");
        b.Property(x => x.FrozenDaysUsed)       .HasColumnName("frozen_days_used").HasDefaultValue(0).IsRequired();
        b.Property(x => x.FreezeReason)         .HasColumnName("freeze_reason").HasMaxLength(255);
        b.Property(x => x.PurchaseType)         .HasColumnName("purchase_type").HasMaxLength(20);
        b.Property(x => x.CarriedOverClasses)   .HasColumnName("carried_over_classes").HasDefaultValue(0).IsRequired();
        b.Property(x => x.PlanPrice)            .HasColumnName("plan_price").HasColumnType("numeric(12,2)");
        b.Property(x => x.PlanMaxClasses)       .HasColumnName("plan_max_classes");
        b.Property(x => x.PlanDurationDays)     .HasColumnName("plan_duration_days");
        b.Property(x => x.CreatedBy)            .HasColumnName("created_by");
        b.Property(x => x.CreatedAt)            .HasColumnName("created_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)            .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => new { x.MemberId, x.Status }).HasDatabaseName("idx_subscriptions_member_status");

        b.HasOne(x => x.Member).WithMany(x => x.Subscriptions).HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Plan)  .WithMany(x => x.Subscriptions).HasForeignKey(x => x.PlanId)  .OnDelete(DeleteBehavior.Restrict);
    }
}
