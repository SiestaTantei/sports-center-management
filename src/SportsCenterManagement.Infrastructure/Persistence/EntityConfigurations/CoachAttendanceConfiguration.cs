using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public sealed class CoachAttendanceConfiguration : IEntityTypeConfiguration<CoachAttendance>
{
    public void Configure(EntityTypeBuilder<CoachAttendance> b)
    {
        b.ToTable("coach_attendances");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)         .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.SessionId)  .HasColumnName("session_id").IsRequired();
        b.Property(x => x.CoachId)    .HasColumnName("coach_id").IsRequired();
        b.Property(x => x.Status)     .HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CheckedInAt).HasColumnName("checked_in_at");
        b.Property(x => x.RecordedBy) .HasColumnName("recorded_by").IsRequired();
        b.Property(x => x.Note)       .HasColumnName("note").HasMaxLength(255);
        b.Property(x => x.CreatedAt)  .HasColumnName("created_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)  .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.SessionId).IsUnique().HasDatabaseName("uq_coach_attendances_session");
        b.HasIndex(x => x.CoachId).HasDatabaseName("idx_coach_attendances_coach_id");

        b.HasOne(x => x.Session)        .WithMany().HasForeignKey(x => x.SessionId) .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Coach)          .WithMany().HasForeignKey(x => x.CoachId)   .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RecordedByStaff).WithMany().HasForeignKey(x => x.RecordedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
