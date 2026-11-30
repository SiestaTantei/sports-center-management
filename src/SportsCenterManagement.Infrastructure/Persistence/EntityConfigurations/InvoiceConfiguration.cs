using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("invoices");
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)               .HasColumnName("id").UseIdentityByDefaultColumn();
        b.Property(x => x.InvoiceNumber)    .HasColumnName("invoice_number").HasMaxLength(40).IsRequired();
        b.Property(x => x.PaymentId)        .HasColumnName("payment_id").IsRequired();
        b.Property(x => x.MemberId)         .HasColumnName("member_id").IsRequired();
        b.Property(x => x.IssuedBy)         .HasColumnName("issued_by");
        b.Property(x => x.CustomerSnapshot) .HasColumnName("customer_snapshot").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.LineItems)        .HasColumnName("line_items").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Subtotal)         .HasColumnName("subtotal").HasColumnType("numeric(12,2)").IsRequired();
        b.Property(x => x.DiscountAmount)   .HasColumnName("discount_amount").HasColumnType("numeric(12,2)").HasDefaultValue(0m).IsRequired();
        b.Property(x => x.TotalAmount)      .HasColumnName("total_amount").HasColumnType("numeric(12,2)").IsRequired();
        b.Property(x => x.IssuedAt)         .HasColumnName("issued_at").HasDefaultValueSql("NOW()");

        b.HasIndex(x => x.InvoiceNumber).IsUnique().HasDatabaseName("uq_invoices_number");

        b.HasOne(x => x.Payment).WithOne(x => x.Invoice).HasForeignKey<Invoice>(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Member) .WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
    }
}
