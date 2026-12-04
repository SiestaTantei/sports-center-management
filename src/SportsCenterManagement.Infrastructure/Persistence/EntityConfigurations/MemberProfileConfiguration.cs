using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class MemberProfileConfiguration : IEntityTypeConfiguration<MemberProfile>
{
    public void Configure(EntityTypeBuilder<MemberProfile> b)
    {
        b.ToTable("member_profiles");
        b.HasKey(x => x.UserId);

        b.Property(x => x.UserId)          .HasColumnName("user_id");
        b.Property(x => x.MemberCode)      .HasColumnName("member_code").HasMaxLength(30).IsRequired();
        b.Property(x => x.FitnessGoal)     .HasColumnName("fitness_goal").HasMaxLength(50).HasDefaultValue("GENERAL_FITNESS").IsRequired();
        b.Property(x => x.ExperienceLevel) .HasColumnName("experience_level").HasMaxLength(20).HasDefaultValue("BEGINNER").IsRequired();
        b.Property(x => x.HeightCm)        .HasColumnName("height_cm").HasColumnType("numeric(5,2)");
        b.Property(x => x.WeightKg)        .HasColumnName("weight_kg").HasColumnType("numeric(5,2)");
        b.Property(x => x.MedicalNotes)    .HasColumnName("medical_notes");
        b.Property(x => x.AiPreferences)   .HasColumnName("ai_preferences").HasColumnType("jsonb").HasDefaultValue("{}");
        b.Property(x => x.EmergencyContact).HasColumnName("emergency_contact").HasMaxLength(150);
        b.Property(x => x.UpdatedAt)       .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.MemberCode).IsUnique().HasDatabaseName("uq_member_profiles_code");
    }
}
