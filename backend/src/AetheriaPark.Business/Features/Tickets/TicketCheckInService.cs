using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Features.Tickets;

namespace AetheriaPark.Business.Features.Tickets;

public sealed class TicketCheckInService(
    ITicketCheckInRepository ticketCheckInRepository,
    ISaleRepository saleRepository,
    ParkClock parkClock)
{
    public async Task<IReadOnlyList<TicketCheckInRideResponse>> GetRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        List<Ride> rides = await saleRepository.GetActiveAssignedRidesAsync(
            employeeId,
            cancellationToken);
        return rides
            .Select(ride => new TicketCheckInRideResponse(ride.Id, ride.Name))
            .ToList();
    }

    public async Task<TicketCheckInResponse> CheckInAsync(
        Guid employeeId,
        TicketCheckInRequest request,
        CancellationToken cancellationToken)
    {
        Ride ride = await saleRepository.FindAssignedRideAsync(
            request.RideId,
            employeeId,
            cancellationToken)
            ?? throw new RideAccessDeniedException("No tienes acceso a esta atracción.");
        if (!ride.IsActive)
        {
            throw new SaleRideUnavailableException("La atracción no está disponible.");
        }

        string ticketCode = request.TicketCode.Trim().ToUpperInvariant();
        Ticket ticket = await ticketCheckInRepository.FindActiveTicketByCodeAsync(
            ticketCode,
            cancellationToken)
            ?? throw new TicketNotFoundException("El ticket no existe o fue cancelado.");
        if (ticket.RideId != ride.Id)
        {
            _ = await saleRepository.FindAssignedRideAsync(
                    ticket.RideId,
                    employeeId,
                    cancellationToken)
                ?? throw new RideAccessDeniedException("No tienes acceso a esta atracción.");
            throw new TicketActionNotAllowedException(
                "El ticket pertenece a otra atracción.");
        }

        if (ticket.CheckedInAt is not null)
        {
            throw new TicketActionNotAllowedException("El ticket ya fue utilizado.");
        }

        DateTimeOffset now = parkClock.Now;
        var parkDate = DateOnly.FromDateTime(now.DateTime);
        var parkTime = TimeOnly.FromDateTime(now.DateTime);
        if (ticket.UsageDate != parkDate)
        {
            throw new SaleSlotUnavailableException(
                "El ticket no corresponde a la fecha actual del parque.");
        }

        List<RideSchedule> schedules = await saleRepository.GetSchedulesAsync(
            ride.Id,
            cancellationToken);
        RideSchedule schedule = FindSchedule(schedules, ticket.UsageDate, ticket.UsageTime)
            ?? throw new SaleSlotUnavailableException(
                "El ticket no tiene una franja activa para su horario.");
        TimeOnly slotEnd = ticket.UsageTime.AddMinutes(schedule.SlotDurationMinutes);
        if (parkTime < ticket.UsageTime)
        {
            throw new SaleSlotUnavailableException("El turno del ticket aún no ha comenzado.");
        }

        if (parkTime >= slotEnd)
        {
            throw new SaleSlotUnavailableException("El turno del ticket ya terminó.");
        }

        DateTimeOffset checkedInAt = now.ToUniversalTime();
        ticket.CheckedInAt = checkedInAt;
        ticket.CheckedInByEmployeeId = employeeId;
        await SaveChangesAsync(cancellationToken);

        return new TicketCheckInResponse(
            ticket.Id,
            ticket.TicketCode,
            ride.Id,
            ride.Name,
            ticket.UsageDate,
            ticket.UsageTime,
            ticket.Sale.Buyer.FirstName,
            ticket.Sale.Buyer.LastName,
            ticket.Sale.Buyer.DocumentNumber,
            checkedInAt,
            parkClock.TimeZoneId);
    }

    private static RideSchedule? FindSchedule(
        IReadOnlyList<RideSchedule> schedules,
        DateOnly usageDate,
        TimeOnly usageTime) =>
        schedules.FirstOrDefault(candidate =>
            (candidate.DayOfWeek is null
                || candidate.DayOfWeek == (short)usageDate.DayOfWeek)
            && usageTime >= candidate.StartTime
            && usageTime < candidate.EndTime
            && (usageTime - candidate.StartTime).TotalMinutes
                % candidate.SlotDurationMinutes == 0
            && usageTime.AddMinutes(candidate.SlotDurationMinutes) <= candidate.EndTime);

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ticketCheckInRepository.SaveChangesAsync(cancellationToken);
        }
        catch (SaleUpdateConflictException exception)
        {
            throw new TicketActionNotAllowedException(
                "El ticket fue modificado por otro usuario. Intenta nuevamente.",
                exception);
        }
    }
}
