using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Users;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        _ = builder.ToTable("users");
        builder.ConfigureAuditableColumns();

        _ = builder.Property(user => user.EmployeeId)
            .HasColumnName("employee_id")
            .IsRequired();
        _ = builder.Property(user => user.Username)
            .HasColumnName("username")
            .HasMaxLength(50)
            .IsRequired();
        _ = builder.Property(user => user.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(255)
            .IsRequired();
        _ = builder.Property(user => user.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();
        _ = builder.Property(user => user.LastLoginAt)
            .HasColumnName("last_login_at");

        _ = builder.HasOne(user => user.Employee)
            .WithOne()
            .HasForeignKey<User>(user => user.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasIndex(user => user.EmployeeId)
            .IsUnique()
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ux_users_employee_id_active");
        _ = builder.HasIndex(user => user.Username)
            .IsUnique()
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ux_users_username_active");
    }
}
