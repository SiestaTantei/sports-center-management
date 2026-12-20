using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class PaymentEventConfiguration : IEntityTypeConfiguration<PaymentEvent>
{
    public void Configure(EntityTypeBuilder<PaymentEvent> b)
    {
        b.ToTable("payment_events");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)             .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.PaymentId)      .HasColumnName("payment_id").IsRequired();
        b.Property(x => x.PreviousStatus) .HasColumnName("previous_status").HasMaxLength(20);
        b.Property(x => x.Status)         .HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.Action)         .HasColumnName("action").HasMaxLength(60).IsRequired();
        b.Property(x => x.Amount)         .HasColumnName("amount").HasColumnType("numeric(12,2)");
        b.Property(x => x.Note)           .HasColumnName("note");
        b.Property(x => x.ActorId)        .HasColumnName("actor_id");
        b.Property(x => x.CreatedAt)      .HasColumnName("created_at").HasColumnType("timestamptz").HasDefaultValueSql("NOW()");

        b.HasIndex(x => new { x.PaymentId, x.CreatedAt }).HasDatabaseName("idx_payment_events_payment");
        b.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Cascade);
    }
}
