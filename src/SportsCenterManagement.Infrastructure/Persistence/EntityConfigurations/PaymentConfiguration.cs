using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("payments");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)            .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.PaymentCode)   .HasColumnName("payment_code").HasMaxLength(40).IsRequired();
        b.Property(x => x.SubscriptionId).HasColumnName("subscription_id").IsRequired();
        b.Property(x => x.MemberId)      .HasColumnName("member_id").IsRequired();
        b.Property(x => x.RecordedBy)    .HasColumnName("recorded_by");
        b.Property(x => x.Amount)        .HasColumnName("amount").HasColumnType("numeric(12,2)").IsRequired();
        b.Property(x => x.RefundedAmount).HasColumnName("refunded_amount").HasColumnType("numeric(12,2)");
        b.Property(x => x.PaymentMethod) .HasColumnName("payment_method").HasMaxLength(20).IsRequired();
        b.Property(x => x.Status)        .HasColumnName("status").HasMaxLength(20).HasDefaultValue("PENDING").IsRequired();
        b.Property(x => x.GatewayRef)    .HasColumnName("gateway_ref").HasMaxLength(100);
        b.Property(x => x.PaidAt)        .HasColumnName("paid_at").HasColumnType("timestamptz");
        b.Property(x => x.Note)          .HasColumnName("note");
        b.Property(x => x.CreatedAt)     .HasColumnName("created_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)     .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.PaymentCode).IsUnique().HasDatabaseName("uq_payments_code");
        b.HasIndex(x => new { x.PaidAt, x.Status }).HasDatabaseName("idx_payments_paid_at_status");

        b.HasOne(x => x.Subscription).WithMany(x => x.Payments).HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Member)      .WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
    }
}
