using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class ClassSessionConfiguration : IEntityTypeConfiguration<ClassSession>
{
    public void Configure(EntityTypeBuilder<ClassSession> b)
    {
        b.ToTable("class_sessions");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)           .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.ClassId)      .HasColumnName("class_id").IsRequired();
        b.Property(x => x.CoachId)      .HasColumnName("coach_id").IsRequired();
        b.Property(x => x.RoomId)       .HasColumnName("room_id").IsRequired();
        b.Property(x => x.StartTime)    .HasColumnName("start_time").HasColumnType("timestamptz").IsRequired();
        b.Property(x => x.EndTime)      .HasColumnName("end_time").HasColumnType("timestamptz").IsRequired();
        b.Property(x => x.MaxCapacity)  .HasColumnName("max_capacity").IsRequired();
        b.Property(x => x.EnrolledCount).HasColumnName("enrolled_count").HasDefaultValue(0).IsRequired();
        b.Property(x => x.Status)       .HasColumnName("status").HasMaxLength(20).HasDefaultValue("SCHEDULED").IsRequired();
        b.Property(x => x.WorkoutPlanId).HasColumnName("workout_plan_id");
        b.Property(x => x.Notes)        .HasColumnName("notes");
        b.Property(x => x.CreatedAt)    .HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)    .HasColumnName("updated_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");

        b.HasIndex(x => new { x.StartTime, x.Status }).HasDatabaseName("idx_sessions_start_status");
        b.HasIndex(x => new { x.CoachId, x.StartTime }).HasDatabaseName("idx_sessions_coach_time");
        b.HasIndex(x => new { x.ClassId, x.StartTime }).HasDatabaseName("idx_sessions_class_time");

        b.HasOne(x => x.Class).WithMany(x => x.Sessions).HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Room) .WithMany(x => x.ClassSessions).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
    }
}
