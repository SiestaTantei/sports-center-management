using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class ClassConfiguration : IEntityTypeConfiguration<Class>
{
    public void Configure(EntityTypeBuilder<Class> b)
    {
        b.ToTable("classes");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)              .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.Code)            .HasColumnName("code").HasMaxLength(30).IsRequired();
        b.Property(x => x.SportId)         .HasColumnName("sport_id").IsRequired();
        b.Property(x => x.DefaultCoachId)  .HasColumnName("default_coach_id");
        b.Property(x => x.DefaultRoomId)   .HasColumnName("default_room_id");
        b.Property(x => x.Name)            .HasColumnName("name").HasMaxLength(150).IsRequired();
        b.Property(x => x.Level)           .HasColumnName("level").HasMaxLength(20).HasDefaultValue("ALL").IsRequired();
        b.Property(x => x.DefaultCapacity) .HasColumnName("default_capacity").IsRequired();
        b.Property(x => x.DurationMinutes) .HasColumnName("duration_minutes").IsRequired();
        b.Property(x => x.SchedulePattern) .HasColumnName("schedule_pattern").HasMaxLength(120);
        b.Property(x => x.Description)     .HasColumnName("description");
        b.Property(x => x.Status)          .HasColumnName("status").HasMaxLength(20).HasDefaultValue("ACTIVE").IsRequired();
        b.Property(x => x.CreatedAt)       .HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)       .HasColumnName("updated_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("classes_code_key");

        b.HasOne(x => x.Sport)        .WithMany(x => x.Classes).HasForeignKey(x => x.SportId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DefaultCoach) .WithMany().HasForeignKey(x => x.DefaultCoachId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.DefaultRoom)  .WithMany().HasForeignKey(x => x.DefaultRoomId).OnDelete(DeleteBehavior.SetNull);
    }
}
