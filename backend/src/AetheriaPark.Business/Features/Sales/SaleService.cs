using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;

namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleService(
    ISaleRepository saleRepository,
    ParkClock parkClock,
    ITicketCodeGenerator ticketCodeGenerator)
{
    private const int MaxTicketCodeAttempts = 3;
    public SaleContextResponse GetContext()
    {
        var parkDate = DateOnly.FromDateTime(parkClock.Now.DateTime);
        return new SaleContextResponse(parkDate, parkDate.AddDays(7), parkClock.TimeZoneId);
    }

    public async Task<IReadOnlyList<SaleRideResponse>> GetAvailableRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        List<Ride> rides = await saleRepository.GetActiveAssignedRidesAsync(
            employeeId,
            cancellationToken);
        return rides
            .Select(ride => new SaleRideResponse(ride.Id, ride.Name, ride.TicketPrice))
            .ToList();
    }

    public async Task<IReadOnlyList<SaleSlotResponse>> GetSlotsAsync(
        Guid employeeId,
        Guid rideId,
        DateOnly usageDate,
        CancellationToken cancellationToken)
    {
        Ride ride = await saleRepository.FindAssignedRideAsync(
            rideId,
            employeeId,
            cancellationToken)
            ?? throw new RideAccessDeniedException("No tienes acceso a esta atracción.");
        DateTimeOffset now = parkClock.Now;
        var parkDate = DateOnly.FromDateTime(now.DateTime);
        if (usageDate < parkDate || usageDate > parkDate.AddDays(7))
        {
            throw new SaleDateWindowException(
                "La fecha de consulta debe estar entre la fecha actual del parque "
                + "y 7 días posteriores.");
        }

        if (!ride.IsActive)
        {
            throw new SaleRideUnavailableException(
                "La atracción no está disponible para la venta.");
        }

        List<RideSchedule> schedules = await saleRepository.GetSchedulesAsync(
            rideId,
            cancellationToken);
        Dictionary<TimeOnly, int> ticketCounts =
            await saleRepository.GetSlotTicketCountsAsync(
                rideId,
                usageDate,
                cancellationToken);

        var currentParkTime = TimeOnly.FromDateTime(now.DateTime);
        List<SaleSlotResponse> slots = [];
        foreach (RideSchedule schedule in schedules.Where(schedule =>
            schedule.DayOfWeek is null || schedule.DayOfWeek == (short)usageDate.DayOfWeek))
        {
            for (TimeOnly startTime = schedule.StartTime;
                startTime.AddMinutes(schedule.SlotDurationMinutes) <= schedule.EndTime;
                startTime = startTime.AddMinutes(schedule.SlotDurationMinutes))
            {
                _ = ticketCounts.TryGetValue(startTime, out int soldTickets);
                int remaining = Math.Max(0, schedule.SlotCapacity - soldTickets);
                bool isPast = usageDate == parkDate && startTime < currentParkTime;
                slots.Add(new SaleSlotResponse(
                    startTime,
                    startTime.AddMinutes(schedule.SlotDurationMinutes),
                    schedule.SlotCapacity,
                    remaining,
                    isPast));
            }
        }

        return slots.OrderBy(slot => slot.StartTime).ToList();
    }

    public async Task<PagedResult<SaleListItemResponse>> GetSalesPageAsync(
        Guid employeeId,
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken)
    {
        string normalizedSearch = search?.Trim() ?? string.Empty;
        int totalCount = await saleRepository.CountAsync(
            employeeId,
            normalizedSearch,
            cancellationToken);
        List<SaleListRow> rows = await saleRepository.GetPageAsync(
            employeeId,
            normalizedSearch,
            PageRequest.GetSkip(page, pageSize),
            pageSize,
            cancellationToken);
        return new PagedResult<SaleListItemResponse>(
            rows
                .Select(row => new SaleListItemResponse(
                    row.Id,
                    $"{row.BuyerFirstName} {row.BuyerLastName}",
                    row.BuyerDocumentNumber,
                    row.SaleDate,
                    row.TotalAmount,
                    row.TicketCount))
                .ToList(),
            page,
            pageSize,
            totalCount);
    }

    public async Task<SaleDetailResponse> GetSaleAsync(
        Guid employeeId,
        Guid saleId,
        CancellationToken cancellationToken)
    {
        Sale? sale = await saleRepository.FindAccessibleSaleAsync(
            saleId,
            employeeId,
            cancellationToken);
        if (sale is null)
        {
            if (await saleRepository.SaleExistsAsync(saleId, cancellationToken))
            {
                throw new SaleAccessDeniedException("No tienes acceso a esta venta.");
            }

            throw new SaleNotFoundException("La venta no existe o fue cancelada.");
        }

        DateTimeOffset now = parkClock.Now;
        HashSet<Guid> assignedRideIds = await saleRepository.GetAssignedRideIdsAsync(
            employeeId,
            sale.Tickets.Select(ticket => ticket.RideId).Distinct().ToList(),
            cancellationToken);
        return new SaleDetailResponse(
            sale.Id,
            $"{sale.Employee.FirstName} {sale.Employee.LastName}",
            ToBuyerResponse(sale.Buyer),
            sale.SaleDate,
            sale.TotalAmount,
            sale.Tickets
                .OrderBy(ticket => ticket.UsageDate)
                .ThenBy(ticket => ticket.UsageTime)
                .ThenBy(ticket => ticket.TicketCode)
                .Select(ticket => ToTicketResponse(
                    ticket,
                    ticket.Ride,
                    now,
                    assignedRideIds.Contains(ticket.RideId)))
                .ToList());
    }

    public async Task<SaleResponse> CreateSaleAsync(
        Guid employeeId,
        SaleRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Tickets is null
            || request.Tickets.Count is 0 or > SaleRequestValidator.MaxTicketsPerSale)
        {
            throw new SaleTicketCountException(
                "La venta debe incluir entre 1 y "
                + $"{SaleRequestValidator.MaxTicketsPerSale} tickets.");
        }

        DateTimeOffset now = parkClock.Now;
        var parkDate = DateOnly.FromDateTime(now.DateTime);
        EnsureUsageDatesWithinWindow(parkDate, request.Tickets);
        EnsureUsageSlotsNotInPast(parkDate, now, request.Tickets);
        IReadOnlyCollection<Guid> rideIds = request.Tickets
            .Select(ticket => ticket.RideId)
            .Distinct()
            .ToList();
        _ = await saleRepository.FindBuyerAsync(
            request.BuyerId,
            cancellationToken)
            ?? throw new BuyerNotFoundException("El comprador no existe.");
        foreach (Guid rideId in rideIds)
        {
            Ride precheckedRide = await saleRepository.FindAssignedRideAsync(
                rideId,
                employeeId,
                cancellationToken)
                ?? throw new RideAccessDeniedException("No tienes acceso a esta atracción.");
            if (!precheckedRide.IsActive)
            {
                throw new SaleRideUnavailableException(
                    "La atracción no está disponible para la venta.");
            }
        }

        await using IRideWriteLock rideLock = await saleRepository.LockRidesAsync(
            rideIds,
            cancellationToken);

        Buyer buyer = await saleRepository.FindBuyerAsync(
            request.BuyerId,
            cancellationToken)
            ?? throw new BuyerNotFoundException("El comprador no existe.");
        Dictionary<Guid, Ride> rides = [];
        Dictionary<Guid, List<RideSchedule>> schedulesByRide = [];
        foreach (Guid rideId in rideIds)
        {
            Ride ride = await saleRepository.FindAssignedRideAsync(
                rideId,
                employeeId,
                cancellationToken)
                ?? throw new RideAccessDeniedException("No tienes acceso a esta atracción.");
            if (!ride.IsActive)
            {
                throw new SaleRideUnavailableException(
                    "La atracción no está disponible para la venta.");
            }

            rides[rideId] = ride;
            schedulesByRide[rideId] = await saleRepository.GetSchedulesAsync(
                rideId,
                cancellationToken);
        }

        Dictionary<SaleSlotKey, int> requestedCounts = [];
        foreach (SaleTicketRequest ticket in request.Tickets)
        {
            SaleSlotKey slotKey = new(ticket.RideId, ticket.UsageDate, ticket.UsageTime);
            requestedCounts[slotKey] = requestedCounts.GetValueOrDefault(slotKey) + 1;
        }

        Dictionary<SaleSlotKey, int> existingCounts =
            await saleRepository.CountActiveTicketsAsync(
                requestedCounts.Keys.ToList(),
                cancellationToken);
        foreach (KeyValuePair<SaleSlotKey, int> slotGroup in requestedCounts)
        {
            SaleSlotKey slotKey = slotGroup.Key;
            int capacity = GetSlotCapacity(
                schedulesByRide[slotKey.RideId],
                slotKey.UsageDate,
                slotKey.UsageTime);
            _ = existingCounts.TryGetValue(slotKey, out int existingTickets);
            if (existingTickets + slotGroup.Value > capacity)
            {
                throw new SaleSlotUnavailableException(
                    "La franja seleccionada ya no tiene capacidad disponible.");
            }
        }

        var saleId = Guid.CreateVersion7();
        List<Ticket> tickets = [];
        foreach (SaleTicketRequest ticketRequest in request.Tickets)
        {
            Ride ride = rides[ticketRequest.RideId];
            tickets.Add(new Ticket
            {
                Id = Guid.CreateVersion7(),
                SaleId = saleId,
                RideId = ride.Id,
                TicketCode = ticketCodeGenerator.Generate(parkDate),
                UsageDate = ticketRequest.UsageDate,
                UsageTime = ticketRequest.UsageTime,
                UnitPrice = ride.TicketPrice,
            });
        }

        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = now.ToUniversalTime(),
            TotalAmount = tickets.Sum(ticket => ticket.UnitPrice),
        };
        foreach (Ticket ticket in tickets)
        {
            sale.Tickets.Add(ticket);
        }

        await saleRepository.AddAsync(sale, cancellationToken);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await saleRepository.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (TicketCodeCollisionException exception)
            {
                if (attempt >= MaxTicketCodeAttempts)
                {
                    throw new SaleTicketCodeConflictException(
                        "No se pudo emitir los tickets por un conflicto de códigos. "
                            + "Intenta nuevamente.",
                        exception);
                }

                foreach (Ticket ticket in tickets)
                {
                    ticket.TicketCode = ticketCodeGenerator.Generate(parkDate);
                }
            }
        }

        await rideLock.CommitAsync(cancellationToken);

        return new SaleResponse(
            sale.Id,
            ToBuyerResponse(buyer),
            sale.SaleDate,
            sale.TotalAmount,
            tickets
                .Select(ticket => ToTicketResponse(
                    ticket,
                    rides[ticket.RideId],
                    now,
                    isAssigned: true))
                .ToList());
    }

    private static int GetSlotCapacity(
        IReadOnlyList<RideSchedule> schedules,
        DateOnly usageDate,
        TimeOnly usageTime)
    {
        RideSchedule schedule = schedules.FirstOrDefault(candidate =>
            (candidate.DayOfWeek is null
                || candidate.DayOfWeek == (short)usageDate.DayOfWeek)
            && usageTime >= candidate.StartTime
            && usageTime < candidate.EndTime
            && (usageTime - candidate.StartTime).TotalMinutes
                % candidate.SlotDurationMinutes == 0)
            ?? throw new SaleSlotUnavailableException(
                "La franja seleccionada no está disponible para esta atracción.");

        return schedule.SlotCapacity;
    }

    private static void EnsureUsageSlotsNotInPast(
        DateOnly parkDate,
        DateTimeOffset now,
        IReadOnlyList<SaleTicketRequest> tickets)
    {
        var currentParkTime = TimeOnly.FromDateTime(now.DateTime);
        foreach (SaleTicketRequest ticket in tickets)
        {
            if (ticket.UsageDate == parkDate && ticket.UsageTime < currentParkTime)
            {
                throw new SaleSlotUnavailableException(
                    "La franja seleccionada ya pasó. Elige una franja futura.");
            }
        }
    }

    private static void EnsureUsageDatesWithinWindow(
        DateOnly parkDate,
        IReadOnlyList<SaleTicketRequest> tickets)
    {
        DateOnly latestDate = parkDate.AddDays(7);
        foreach (SaleTicketRequest ticket in tickets)
        {
            if (ticket.UsageDate < parkDate || ticket.UsageDate > latestDate)
            {
                throw new SaleDateWindowException(
                    "La fecha de uso debe estar entre la fecha actual del parque "
                    + "y 7 días posteriores.");
            }
        }
    }

    private static SaleTicketResponse ToTicketResponse(
        Ticket ticket,
        Ride ride,
        DateTimeOffset now,
        bool isAssigned)
    {
        bool canCancel = ticket.CheckedInAt is null
            && isAssigned
            && HasMoreThan24Hours(now, ticket.UsageDate, ticket.UsageTime);
        bool canReschedule = canCancel
            && ticket.RescheduleCount == 0
            && ride.IsActive;

        return new SaleTicketResponse(
            ticket.Id,
            ticket.TicketCode,
            ticket.RideId,
            ride.Name,
            ticket.UsageDate,
            ticket.UsageTime,
            ticket.UnitPrice,
            ticket.RescheduleCount,
            ticket.CheckedInAt,
            canReschedule,
            canCancel);
    }

    private static bool HasMoreThan24Hours(
        DateTimeOffset now,
        DateOnly usageDate,
        TimeOnly usageTime) =>
        usageDate.ToDateTime(usageTime) - now.DateTime > TimeSpan.FromHours(24);

    private static BuyerResponse ToBuyerResponse(Buyer buyer) =>
        new(
            buyer.Id,
            buyer.FirstName,
            buyer.LastName,
            buyer.DocumentNumber,
            buyer.Email,
            buyer.Phone);
}
