using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Buyers;

public sealed class BuyerConfiguration : IEntityTypeConfiguration<Buyer>
{
    public void Configure(EntityTypeBuilder<Buyer> builder)
    {
        _ = builder.ToTable("buyers");
        builder.ConfigureAuditableColumns();

        _ = builder.Property(buyer => buyer.FirstName)
            .HasColumnName("first_name")
            .HasMaxLength(100)
            .IsRequired();
        _ = builder.Property(buyer => buyer.LastName)
            .HasColumnName("last_name")
            .HasMaxLength(100)
            .IsRequired();
        _ = builder.Property(buyer => buyer.DocumentNumber)
            .HasColumnName("document_number")
            .HasMaxLength(30)
            .IsRequired();
        _ = builder.Property(buyer => buyer.Email)
            .HasColumnName("email")
            .HasMaxLength(255);
        _ = builder.Property(buyer => buyer.Phone)
            .HasColumnName("phone")
            .HasMaxLength(30);
    }
}
