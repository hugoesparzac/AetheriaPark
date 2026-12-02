using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeRideConfiguration : IEntityTypeConfiguration<EmployeeRide>
{
    public void Configure(EntityTypeBuilder<EmployeeRide> builder)
    {
        _ = builder.ToTable("employee_rides");
        builder.ConfigureAuditableColumns();

        _ = builder.Property(assignment => assignment.EmployeeId)
            .HasColumnName("employee_id")
            .IsRequired();
        _ = builder.Property(assignment => assignment.RideId)
            .HasColumnName("ride_id")
            .IsRequired();

        _ = builder.HasOne(assignment => assignment.Employee)
            .WithMany(employee => employee.RideAssignments)
            .HasForeignKey(assignment => assignment.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
        _ = builder.HasOne(assignment => assignment.Ride)
            .WithMany()
            .HasForeignKey(assignment => assignment.RideId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasIndex(assignment => new
        {
            assignment.EmployeeId,
            assignment.RideId,
        })
            .IsUnique()
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ux_employee_rides_employee_ride_active");
        _ = builder.HasIndex(assignment => assignment.RideId)
            .HasDatabaseName("ix_employee_rides_ride_id");
    }
}
