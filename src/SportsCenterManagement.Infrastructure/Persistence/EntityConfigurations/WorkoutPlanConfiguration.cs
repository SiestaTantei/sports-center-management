using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class WorkoutPlanConfiguration : IEntityTypeConfiguration<WorkoutPlan>
{
    public void Configure(EntityTypeBuilder<WorkoutPlan> b)
    {
        b.ToTable("workout_plans");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.CoachId).HasColumnName("coach_id").IsRequired();
        b.Property(x => x.MemberId).HasColumnName("member_id");
        b.Property(x => x.ClassId).HasColumnName("class_id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000);
        b.Property(x => x.Exercises).HasColumnName("exercises").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
        b.Property(x => x.StartDate).HasColumnName("start_date");
        b.Property(x => x.EndDate).HasColumnName("end_date");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("DRAFT").IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()").IsRequired();
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()").IsRequired();

        b.HasIndex(x => x.CoachId).HasDatabaseName("idx_workout_plans_coach_id");
        b.HasIndex(x => x.MemberId).HasDatabaseName("idx_workout_plans_member_id");
        b.HasIndex(x => x.ClassId).HasDatabaseName("idx_workout_plans_class_id");
        b.HasIndex(x => x.Status).HasDatabaseName("idx_workout_plans_status");

        b.HasOne<User>().WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.SetNull);
    }
}
