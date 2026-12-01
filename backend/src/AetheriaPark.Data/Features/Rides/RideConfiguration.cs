using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideConfiguration : IEntityTypeConfiguration<Ride>
{
    public void Configure(EntityTypeBuilder<Ride> builder)
    {
        _ = builder.ToTable(
            "rides",
            table => table.HasCheckConstraint(
                "ck_rides_ticket_price_positive",
                "ticket_price > 0"));
        builder.ConfigureAuditableColumns();

        _ = builder.Property(ride => ride.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();
        _ = builder.Property(ride => ride.Description)
            .HasColumnName("description")
            .HasMaxLength(500);
        _ = builder.Property(ride => ride.TicketPrice)
            .HasColumnName("ticket_price")
            .HasPrecision(10, 2)
            .IsRequired();
        _ = builder.Property(ride => ride.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        _ = builder.HasIndex(ride => ride.Name)
            .IsUnique()
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ux_rides_name_active");
    }
}
