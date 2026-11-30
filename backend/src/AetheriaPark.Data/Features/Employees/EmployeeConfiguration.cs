using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        _ = builder.ToTable(
            "employees",
            table => table.HasCheckConstraint("ck_employees_role", "role IN ('Admin', 'RideOperator')"));
        builder.ConfigureAuditableColumns();

        _ = builder.Property(entity => entity.FirstName)
            .HasColumnName("first_name")
            .HasMaxLength(100)
            .IsRequired();
        _ = builder.Property(entity => entity.LastName)
            .HasColumnName("last_name")
            .HasMaxLength(100)
            .IsRequired();
        _ = builder.Property(entity => entity.DocumentNumber)
            .HasColumnName("document_number")
            .HasMaxLength(30)
            .IsRequired();
        _ = builder.Property(entity => entity.Email)
            .HasColumnName("email")
            .HasMaxLength(255)
            .IsRequired();
        _ = builder.Property(entity => entity.Phone)
            .HasColumnName("phone")
            .HasMaxLength(30);
        _ = builder.Property(entity => entity.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        _ = builder.HasIndex(entity => entity.DocumentNumber)
            .IsUnique()
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ux_employees_document_active");
        _ = builder.HasIndex(entity => entity.Email)
            .IsUnique()
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ux_employees_email_active");
        _ = builder.HasIndex(entity => entity.Role)
            .HasDatabaseName("ix_employees_role");
    }
}
