using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class ClassBookingConfiguration : IEntityTypeConfiguration<ClassBooking>
{
    public void Configure(EntityTypeBuilder<ClassBooking> b)
    {
        b.ToTable("class_bookings");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)            .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.SessionId)     .HasColumnName("session_id").IsRequired();
        b.Property(x => x.MemberId)      .HasColumnName("member_id").IsRequired();
        b.Property(x => x.SubscriptionId).HasColumnName("subscription_id").IsRequired();
        b.Property(x => x.BookedBy)      .HasColumnName("booked_by").IsRequired();
        b.Property(x => x.Status)        .HasColumnName("status").HasMaxLength(20).HasDefaultValue("BOOKED").IsRequired();
        b.Property(x => x.BookedAt)      .HasColumnName("booked_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.CancelledAt)   .HasColumnName("cancelled_at");
        b.Property(x => x.CancelReason)  .HasColumnName("cancel_reason").HasMaxLength(255);
        b.Property(x => x.CheckedInAt)   .HasColumnName("checked_in_at");

        b.HasIndex(x => new { x.MemberId, x.Status }).HasDatabaseName("idx_bookings_member_status");
        b.HasIndex(x => new { x.SessionId, x.Status }).HasDatabaseName("idx_bookings_session_status");

        b.HasOne(x => x.Session)     .WithMany(x => x.Bookings).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Member)      .WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Subscription).WithMany(x => x.ClassBookings).HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
    }
}
