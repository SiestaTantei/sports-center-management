using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)         .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.RoleId)     .HasColumnName("role_id").IsRequired();
        b.Property(x => x.Phone)      .HasColumnName("phone").HasMaxLength(20).IsRequired();
        b.Property(x => x.Email)      .HasColumnName("email").HasMaxLength(150);
        b.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
        b.Property(x => x.FullName)   .HasColumnName("full_name").HasMaxLength(120).IsRequired();
        b.Property(x => x.Gender)     .HasColumnName("gender").HasMaxLength(10);
        b.Property(x => x.DateOfBirth).HasColumnName("date_of_birth");
        b.Property(x => x.AvatarUrl)  .HasColumnName("avatar_url");
        b.Property(x => x.GoogleId)   .HasColumnName("google_id").HasMaxLength(128);
        b.Property(x => x.Status)     .HasColumnName("status").HasMaxLength(20).HasDefaultValue("ACTIVE").IsRequired();
        b.Property(x => x.CreatedBy)  .HasColumnName("created_by");
        b.Property(x => x.CreatedAt)  .HasColumnName("created_at").HasDefaultValueSql("NOW()");
        b.Property(x => x.UpdatedAt)  .HasColumnName("updated_at").HasDefaultValueSql("NOW()");

        b.Ignore(x => x.IsActive);

        b.HasIndex(x => x.Phone).IsUnique().HasDatabaseName("uq_users_phone");
        b.HasIndex(x => x.Email).IsUnique().HasDatabaseName("uq_users_email").HasFilter("email IS NOT NULL");
        b.HasIndex(x => x.GoogleId).IsUnique().HasDatabaseName("uq_users_google_id").HasFilter("google_id IS NOT NULL");
        b.HasIndex(x => new { x.RoleId, x.Status }).HasDatabaseName("idx_users_role_status");
        b.HasIndex(x => x.CreatedBy).HasDatabaseName("idx_users_created_by");

        b.HasOne(x => x.CreatedByUser)
         .WithMany()
         .HasForeignKey(x => x.CreatedBy)
         .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.Role)
         .WithMany(x => x.Users)
         .HasForeignKey(x => x.RoleId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.MemberProfile)
         .WithOne(x => x.User)
         .HasForeignKey<MemberProfile>(x => x.UserId)
         .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.CoachProfile)
         .WithOne(x => x.User)
         .HasForeignKey<CoachProfile>(x => x.UserId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}
