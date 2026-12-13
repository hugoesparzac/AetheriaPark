using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Sales;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        _ = builder.ToTable(
            "tickets",
            table =>
            {
                _ = table.HasCheckConstraint(
                    "ck_tickets_unit_price_non_negative",
                    "unit_price >= 0");
                _ = table.HasCheckConstraint(
                    "ck_tickets_reschedule_count",
                    "reschedule_count IN (0, 1)");
                _ = table.HasCheckConstraint(
                    "ck_tickets_checked_in_pair",
                    "(checked_in_at IS NULL) = (checked_in_by_employee_id IS NULL)");
            });
        builder.ConfigureAuditableColumns();

        _ = builder.Property(ticket => ticket.SaleId)
            .HasColumnName("sale_id")
            .IsRequired();
        _ = builder.Property(ticket => ticket.RideId)
            .HasColumnName("ride_id")
            .IsRequired();
        _ = builder.Property(ticket => ticket.TicketCode)
            .HasColumnName("ticket_code")
            .HasMaxLength(32)
            .IsRequired();
        _ = builder.Property(ticket => ticket.UsageDate)
            .HasColumnName("usage_date")
            .IsRequired();
        _ = builder.Property(ticket => ticket.UsageTime)
            .HasColumnName("usage_time")
            .IsRequired();
        _ = builder.Property(ticket => ticket.UnitPrice)
            .HasColumnName("unit_price")
            .HasPrecision(10, 2)
            .IsRequired();
        _ = builder.Property(ticket => ticket.RescheduleCount)
            .HasColumnName("reschedule_count")
            .HasDefaultValue((short)0)
            .IsRequired();
        _ = builder.Property(ticket => ticket.CheckedInAt)
            .HasColumnName("checked_in_at");
        _ = builder.Property(ticket => ticket.CheckedInByEmployeeId)
            .HasColumnName("checked_in_by_employee_id");

        _ = builder.HasOne(ticket => ticket.Sale)
            .WithMany(sale => sale.Tickets)
            .HasForeignKey(ticket => ticket.SaleId)
            .OnDelete(DeleteBehavior.Restrict);
        _ = builder.HasOne(ticket => ticket.Ride)
            .WithMany()
            .HasForeignKey(ticket => ticket.RideId)
            .OnDelete(DeleteBehavior.Restrict);
        _ = builder.HasOne(ticket => ticket.CheckedInByEmployee)
            .WithMany()
            .HasForeignKey(ticket => ticket.CheckedInByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasIndex(ticket => ticket.TicketCode)
            .IsUnique()
            .HasDatabaseName("ux_tickets_ticket_code");
        _ = builder.HasIndex(ticket => ticket.SaleId)
            .HasDatabaseName("ix_tickets_sale_id");
        _ = builder.HasIndex(ticket => new
        {
            ticket.RideId,
            ticket.UsageDate,
            ticket.UsageTime,
        })
            .HasFilter("deleted_at IS NULL")
            .HasDatabaseName("ix_tickets_ride_slot_active");
        _ = builder.HasIndex(ticket => ticket.RideId)
            .HasDatabaseName("ix_tickets_ride_id");
        _ = builder.HasIndex(ticket => ticket.CheckedInByEmployeeId)
            .HasDatabaseName("ix_tickets_checked_in_by_employee_id");
    }
}
