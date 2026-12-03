using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class MemberCheckinConfiguration : IEntityTypeConfiguration<MemberCheckin>
{
    public void Configure(EntityTypeBuilder<MemberCheckin> b)
    {
        b.ToTable("member_checkins");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)             .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.MemberId)       .HasColumnName("member_id").IsRequired();
        b.Property(x => x.SubscriptionId) .HasColumnName("subscription_id");
        b.Property(x => x.ClassBookingId) .HasColumnName("class_booking_id");
        b.Property(x => x.CheckedInBy)    .HasColumnName("checked_in_by").IsRequired();
        b.Property(x => x.CheckinStatus)  .HasColumnName("checkin_status").HasMaxLength(20).HasDefaultValue("ALLOWED").IsRequired();
        b.Property(x => x.WarningMessage) .HasColumnName("warning_message").HasMaxLength(255);
        b.Property(x => x.CheckedInAt)    .HasColumnName("checked_in_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.CheckedOutAt)   .HasColumnName("checked_out_at");
        b.Property(x => x.Note)           .HasColumnName("note").HasMaxLength(255);

        b.HasIndex(x => x.CheckedInAt).HasDatabaseName("idx_member_checkins_checked_in_at");
        b.HasIndex(x => new { x.MemberId, x.CheckedInAt }).HasDatabaseName("idx_member_checkins_member_date");

        b.HasOne(x => x.Member)          .WithMany().HasForeignKey(x => x.MemberId)       .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Subscription)    .WithMany().HasForeignKey(x => x.SubscriptionId) .OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.ClassBooking)    .WithMany().HasForeignKey(x => x.ClassBookingId) .OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.CheckedInByStaff).WithMany().HasForeignKey(x => x.CheckedInBy)    .OnDelete(DeleteBehavior.Restrict);
    }
}
