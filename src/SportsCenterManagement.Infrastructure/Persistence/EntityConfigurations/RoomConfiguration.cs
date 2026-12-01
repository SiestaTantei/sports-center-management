using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> b)
    {
        b.ToTable("rooms");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)       .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.Code)     .HasColumnName("code").HasMaxLength(30).IsRequired();
        b.Property(x => x.Name)     .HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(x => x.Capacity) .HasColumnName("capacity").IsRequired();
        b.Property(x => x.Location) .HasColumnName("location").HasMaxLength(150);
        b.Property(x => x.Status)   .HasColumnName("status").HasMaxLength(20).HasDefaultValue("ACTIVE").IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("rooms_code_key");
    }
}
