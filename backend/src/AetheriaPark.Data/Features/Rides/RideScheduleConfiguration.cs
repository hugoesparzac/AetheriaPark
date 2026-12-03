using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideScheduleConfiguration : IEntityTypeConfiguration<RideSchedule>
{
    public void Configure(EntityTypeBuilder<RideSchedule> builder)
    {
        _ = builder.ToTable(
            "ride_schedules",
            table =>
            {
                _ = table.HasCheckConstraint(
                    "ck_ride_schedules_day_of_week_range",
                    "day_of_week IS NULL OR day_of_week BETWEEN 0 AND 6");
                _ = table.HasCheckConstraint(
                    "ck_ride_schedules_time_window",
                    "end_time > start_time");
                _ = table.HasCheckConstraint(
                    "ck_ride_schedules_slot_duration_positive",
                    "slot_duration_minutes > 0");
                _ = table.HasCheckConstraint(
                    "ck_ride_schedules_slot_capacity_positive",
                    "slot_capacity > 0");
            });
        builder.ConfigureAuditableColumns();

        _ = builder.Property(schedule => schedule.RideId)
            .HasColumnName("ride_id")
            .IsRequired();
        _ = builder.Property(schedule => schedule.DayOfWeek)
            .HasColumnName("day_of_week");
        _ = builder.Property(schedule => schedule.StartTime)
            .HasColumnName("start_time")
            .IsRequired();
        _ = builder.Property(schedule => schedule.EndTime)
            .HasColumnName("end_time")
            .IsRequired();
        _ = builder.Property(schedule => schedule.SlotDurationMinutes)
            .HasColumnName("slot_duration_minutes")
            .IsRequired();
        _ = builder.Property(schedule => schedule.SlotCapacity)
            .HasColumnName("slot_capacity")
            .IsRequired();

        _ = builder.HasOne(schedule => schedule.Ride)
            .WithMany()
            .HasForeignKey(schedule => schedule.RideId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasIndex(schedule => new
        {
            schedule.RideId,
            schedule.DayOfWeek,
            schedule.StartTime,
            schedule.EndTime,
        }).HasDatabaseName("ix_ride_schedules_ride_day_time");
    }
}
