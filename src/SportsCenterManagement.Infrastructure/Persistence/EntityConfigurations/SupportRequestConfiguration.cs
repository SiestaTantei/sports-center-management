using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> b)
    {
        b.ToTable("support_requests");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)             .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.TicketCode)     .HasColumnName("ticket_code").HasMaxLength(30).IsRequired();
        b.Property(x => x.MemberId)       .HasColumnName("member_id").IsRequired();
        b.Property(x => x.CreatedBy)      .HasColumnName("created_by").IsRequired();
        b.Property(x => x.AssignedTo)     .HasColumnName("assigned_to");
        b.Property(x => x.SubscriptionId) .HasColumnName("subscription_id");
        b.Property(x => x.PaymentId)      .HasColumnName("payment_id");
        b.Property(x => x.Category)       .HasColumnName("category").HasMaxLength(30).HasDefaultValue("OTHER").IsRequired();
        b.Property(x => x.Priority)       .HasColumnName("priority").HasMaxLength(15).HasDefaultValue("NORMAL").IsRequired();
        b.Property(x => x.Subject)        .HasColumnName("subject").HasMaxLength(200).IsRequired();
        b.Property(x => x.Description)    .HasColumnName("description").IsRequired();
        b.Property(x => x.Status)         .HasColumnName("status").HasMaxLength(20).HasDefaultValue("PENDING").IsRequired();
        b.Property(x => x.ResolutionNote) .HasColumnName("resolution_note");
        b.Property(x => x.ResolvedAt)     .HasColumnName("resolved_at");
        b.Property(x => x.CreatedAt)      .HasColumnName("created_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)      .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.TicketCode).IsUnique();
        b.HasIndex(x => new { x.Status, x.Priority, x.CreatedAt }).HasDatabaseName("idx_support_requests_status_priority");
        b.HasIndex(x => new { x.MemberId, x.CreatedAt }).HasDatabaseName("idx_support_requests_member");

        b.HasOne(x => x.Member)        .WithMany().HasForeignKey(x => x.MemberId)   .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreatedByStaff).WithMany().HasForeignKey(x => x.CreatedBy)  .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AssignedStaff) .WithMany().HasForeignKey(x => x.AssignedTo) .OnDelete(DeleteBehavior.SetNull);
    }
}
