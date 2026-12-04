using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class SessionResultConfiguration : IEntityTypeConfiguration<SessionResult>
{
    public void Configure(EntityTypeBuilder<SessionResult> b)
    {
        b.ToTable("session_results");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.SessionId).HasColumnName("session_id").IsRequired();
        b.Property(x => x.MemberId).HasColumnName("member_id").IsRequired();
        b.Property(x => x.CoachId).HasColumnName("coach_id").IsRequired();
        b.Property(x => x.AttendanceStatus).HasColumnName("attendance_status").HasMaxLength(20).HasDefaultValue("ATTENDED").IsRequired();
        b.Property(x => x.PerformanceScore).HasColumnName("performance_score");
        b.Property(x => x.CoachFeedback).HasColumnName("coach_feedback").HasMaxLength(1000);
        b.Property(x => x.ProgressNote).HasColumnName("progress_note").HasMaxLength(1000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()").IsRequired();
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()").IsRequired();

        b.HasIndex(x => new { x.SessionId, x.MemberId }).IsUnique().HasDatabaseName("uq_session_results_session_member");
        b.HasIndex(x => x.MemberId).HasDatabaseName("idx_session_results_member_id");

        b.HasOne<ClassSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
    }
}
