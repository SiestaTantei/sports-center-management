using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.ToTable("roles");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)         .HasColumnName("id");
        b.Property(x => x.Code)       .HasColumnName("code").HasMaxLength(30).IsRequired();
        b.Property(x => x.Name)       .HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.Permissions).HasColumnName("permissions").HasColumnType("jsonb").HasDefaultValue("[]");
        b.Property(x => x.UpdatedAt)  .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("uq_roles_code");
    }
}
