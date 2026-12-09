using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Sales;

public sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        _ = builder.ToTable(
            "sales",
            table => table.HasCheckConstraint(
                "ck_sales_total_amount_non_negative",
                "total_amount >= 0"));
        builder.ConfigureAuditableColumns();

        _ = builder.Property(sale => sale.BuyerId)
            .HasColumnName("buyer_id")
            .IsRequired();
        _ = builder.Property(sale => sale.EmployeeId)
            .HasColumnName("employee_id")
            .IsRequired();
        _ = builder.Property(sale => sale.SaleDate)
            .HasColumnName("sale_date")
            .HasDefaultValueSql("now()")
            .IsRequired();
        _ = builder.Property(sale => sale.TotalAmount)
            .HasColumnName("total_amount")
            .HasPrecision(10, 2)
            .IsRequired();

        _ = builder.HasOne(sale => sale.Buyer)
            .WithMany()
            .HasForeignKey(sale => sale.BuyerId)
            .OnDelete(DeleteBehavior.Restrict);
        _ = builder.HasOne(sale => sale.Employee)
            .WithMany()
            .HasForeignKey(sale => sale.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasIndex(sale => sale.SaleDate)
            .HasDatabaseName("ix_sales_sale_date");
        _ = builder.HasIndex(sale => new { sale.BuyerId, sale.SaleDate })
            .HasDatabaseName("ix_sales_buyer_sale_date");
        _ = builder.HasIndex(sale => sale.EmployeeId)
            .HasDatabaseName("ix_sales_employee_id");
    }
}
