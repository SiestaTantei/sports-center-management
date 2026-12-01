using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class SportConfiguration : IEntityTypeConfiguration<Sport>
{
    public void Configure(EntityTypeBuilder<Sport> b)
    {
        b.ToTable("sports");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)         .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.Code)       .HasColumnName("code").HasMaxLength(30).IsRequired();
        b.Property(x => x.Name)       .HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.IsActive)   .HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        b.Property(x => x.CreatedAt)  .HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("sports_code_key");
    }
}
