using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class CoachProfileConfiguration : IEntityTypeConfiguration<CoachProfile>
{
    public void Configure(EntityTypeBuilder<CoachProfile> b)
    {
        b.ToTable("coach_profiles");
        b.HasKey(x => x.UserId);

        b.Property(x => x.UserId)          .HasColumnName("user_id");
        b.Property(x => x.Bio)             .HasColumnName("bio");
        b.Property(x => x.Specialties)     .HasColumnName("specialties").HasColumnType("jsonb").HasDefaultValue("[]");
        b.Property(x => x.Certifications)  .HasColumnName("certifications");
        b.Property(x => x.ExperienceYears) .HasColumnName("experience_years").HasDefaultValue((short)0).IsRequired();
        b.Property(x => x.UpdatedAt)       .HasColumnName("updated_at").HasDefaultValueSql("NOW()");
    }
}
