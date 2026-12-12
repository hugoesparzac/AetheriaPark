using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class RescheduleTicketTests
{
    [Fact]
    public async Task RescheduleTicket_MovesSlotConsumesSingleRescheduleAndPreservesCodePriceAndTotal()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-AAAAAAAA",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        SaleTicketResponse response = await service.RescheduleTicketAsync(
            employeeId,
            saleId,
            ticketId,
            new SaleTicketRescheduleRequest(
                new DateOnly(2026, 12, 9),
                new TimeOnly(8, 0)),
            CancellationToken.None);

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 9), response.UsageDate);
        Assert.Equal(new TimeOnly(8, 0), response.UsageTime);
        Assert.Equal(1, response.RescheduleCount);
        Assert.Equal("AP-20261207-AAAAAAAA", response.TicketCode);
        Assert.Equal(25.25m, response.UnitPrice);
        Assert.False(response.CanReschedule);
        Assert.True(response.CanCancel);
        Assert.Equal(new DateOnly(2026, 12, 9), ticket.UsageDate);
        Assert.Equal(new TimeOnly(8, 0), ticket.UsageTime);
        Assert.Equal(1, ticket.RescheduleCount);
        Assert.Equal(25.25m, sale.TotalAmount);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal([ride.Id], repository.LockedRideIds);
        Assert.Equal(1, repository.SaveCalls);
        Assert.Equal(1, repository.CommitCalls);
        Assert.Equal(1, repository.SaveCallsAtCommit);
    }

    [Fact]
    public async Task RescheduleTicket_RejectsExactlyTwentyFourHoursAndAllowsOneMinuteMore()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-BBBBBBBB",
            UsageDate = new DateOnly(2026, 12, 8),
            UsageTime = new TimeOnly(12, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);
        SaleTicketRescheduleRequest request = new(
            new DateOnly(2026, 12, 9),
            new TimeOnly(8, 0));

        // Act
        TicketActionNotAllowedException exception =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    request,
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "Solo puedes reprogramar tickets con más de 24 horas de anticipación.",
            exception.Message);
        Assert.Equal(new DateOnly(2026, 12, 8), ticket.UsageDate);
        Assert.Equal(new TimeOnly(12, 0), ticket.UsageTime);
        Assert.Equal(0, ticket.RescheduleCount);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Arrange
        ticket.UsageTime = new TimeOnly(12, 1);

        // Act
        SaleTicketResponse response = await service.RescheduleTicketAsync(
            employeeId,
            saleId,
            ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 9), response.UsageDate);
        Assert.Equal(new TimeOnly(8, 0), response.UsageTime);
        Assert.Equal(1, response.RescheduleCount);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    [Fact]
    public async Task RescheduleTicket_RejectsAlreadyRescheduledOrCheckedInTicket()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-CCCCCCCC",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
            RescheduleCount = 1,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);
        SaleTicketRescheduleRequest request = new(
            new DateOnly(2026, 12, 9),
            new TimeOnly(8, 0));

        // Act
        TicketActionNotAllowedException rescheduledException =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    request,
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket ya fue reprogramado una vez.",
            rescheduledException.Message);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Arrange
        ticket.RescheduleCount = 0;
        TicketActionNotAllowedException checkedInException;

        // Act
        ticket.CheckedInAt = new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero);
        ticket.CheckedInByEmployeeId = employeeId;
        checkedInException = await Assert.ThrowsAsync<TicketActionNotAllowedException>(
            () => service.RescheduleTicketAsync(
                employeeId,
                saleId,
                ticketId,
                request,
                CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket ya fue utilizado y no puede reprogramarse.",
            checkedInException.Message);
        Assert.Equal(new DateOnly(2026, 12, 9), ticket.UsageDate);
        Assert.Equal(new TimeOnly(10, 0), ticket.UsageTime);
        Assert.Equal(0, ticket.RescheduleCount);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
    }

    [Fact]
    public async Task RescheduleTicket_RejectsUnassignedOrInactiveRide()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-DDDDDDDD",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        SaleService service = CreateService(repository);
        SaleTicketRescheduleRequest request = new(
            new DateOnly(2026, 12, 9),
            new TimeOnly(8, 0));

        // Act
        RideAccessDeniedException unassignedException =
            await Assert.ThrowsAsync<RideAccessDeniedException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    request,
                    CancellationToken.None));

        // Assert
        Assert.Equal("No tienes acceso a esta atracción.", unassignedException.Message);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Arrange
        repository.AssignedRides[ride.Id] = ride;
        ride.IsActive = false;

        // Act
        SaleRideUnavailableException inactiveException =
            await Assert.ThrowsAsync<SaleRideUnavailableException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    request,
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "La atracción no está disponible para la venta.",
            inactiveException.Message);
        Assert.Equal(new DateOnly(2026, 12, 9), ticket.UsageDate);
        Assert.Equal(new TimeOnly(10, 0), ticket.UsageTime);
        Assert.Equal(0, ticket.RescheduleCount);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
    }

    [Fact]
    public async Task RescheduleTicket_RejectsSamePastOutOfWindowOrUnalignedSlot()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-EEEEEEEE",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        SaleSlotUnavailableException sameSlotException =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    new SaleTicketRescheduleRequest(
                        new DateOnly(2026, 12, 9),
                        new TimeOnly(10, 0)),
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "Selecciona una franja diferente a la actual.",
            sameSlotException.Message);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Act
        SaleSlotUnavailableException pastSlotException =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    new SaleTicketRescheduleRequest(
                        new DateOnly(2026, 12, 7),
                        new TimeOnly(11, 0)),
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "La franja seleccionada ya pasó. Elige una franja futura.",
            pastSlotException.Message);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Act
        SaleDateWindowException beforeWindowException =
            await Assert.ThrowsAsync<SaleDateWindowException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    new SaleTicketRescheduleRequest(
                        new DateOnly(2026, 12, 6),
                        new TimeOnly(10, 0)),
                    CancellationToken.None));
        SaleDateWindowException afterWindowException =
            await Assert.ThrowsAsync<SaleDateWindowException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    new SaleTicketRescheduleRequest(
                        new DateOnly(2026, 12, 15),
                        new TimeOnly(10, 0)),
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "La fecha de uso debe estar entre la fecha actual del parque y 7 días posteriores.",
            beforeWindowException.Message);
        Assert.Equal(beforeWindowException.Message, afterWindowException.Message);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Act
        SaleSlotUnavailableException unalignedException =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    new SaleTicketRescheduleRequest(
                        new DateOnly(2026, 12, 9),
                        new TimeOnly(8, 15)),
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "La franja seleccionada no está disponible para esta atracción.",
            unalignedException.Message);
        Assert.Equal(new DateOnly(2026, 12, 9), ticket.UsageDate);
        Assert.Equal(new TimeOnly(10, 0), ticket.UsageTime);
        Assert.Equal(0, ticket.RescheduleCount);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
    }

    [Fact]
    public async Task RescheduleTicket_RejectsFullTargetSlot()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-FFFFFFFF",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 1,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleTicketRescheduleRequest request = new(
            new DateOnly(2026, 12, 9),
            new TimeOnly(8, 0));
        SaleSlotKey targetSlot = new(
            ride.Id,
            request.UsageDate.GetValueOrDefault(),
            request.UsageTime.GetValueOrDefault());
        repository.ExistingTicketCounts[targetSlot] = 1;
        SaleService service = CreateService(repository);

        // Act
        SaleSlotUnavailableException exception =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.RescheduleTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    request,
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "La franja seleccionada ya no tiene capacidad disponible.",
            exception.Message);
        Assert.Equal(new DateOnly(2026, 12, 9), ticket.UsageDate);
        Assert.Equal(new TimeOnly(10, 0), ticket.UsageTime);
        Assert.Equal(0, ticket.RescheduleCount);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(1, repository.CountCalls);
        Assert.Equal([targetSlot], repository.LastRequestedSlots);
        Assert.Equal(0, repository.SaveCalls);

        // Arrange
        repository.ExistingTicketCounts[targetSlot] = 0;

        // Act
        SaleTicketResponse response = await service.RescheduleTicketAsync(
            employeeId,
            saleId,
            ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 9), response.UsageDate);
        Assert.Equal(new TimeOnly(8, 0), response.UsageTime);
        Assert.Equal(1, response.RescheduleCount);
        Assert.Equal(2, repository.LockCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    [Fact]
    public async Task RescheduleTicket_RevalidatesCheckedInTicketAfterLock()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket precheckTicket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-PPPPPPPP",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Sale precheckSale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        precheckSale.Tickets.Add(precheckTicket);
        Ticket lockedTicket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-PPPPPPPP",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
            CheckedInAt = new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero),
            CheckedInByEmployeeId = employeeId,
        };
        Sale lockedSale = new()
        {
            Id = saleId,
            BuyerId = precheckSale.BuyerId,
            EmployeeId = employeeId,
            SaleDate = precheckSale.SaleDate,
            TotalAmount = 25.25m,
        };
        lockedSale.Tickets.Add(lockedTicket);
        SaleActionFakeRepository repository = new()
        {
            Sale = precheckSale,
            LockedSale = lockedSale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        Func<Task> act = () => service.RescheduleTicketAsync(
            employeeId,
            saleId,
            ticketId,
            new SaleTicketRescheduleRequest(
                new DateOnly(2026, 12, 9),
                new TimeOnly(8, 0)),
            CancellationToken.None);

        // Assert
        TicketActionNotAllowedException exception =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(act);
        Assert.Equal(
            "El ticket ya fue utilizado y no puede reprogramarse.",
            exception.Message);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
        Assert.Equal(new TimeOnly(10, 0), lockedTicket.UsageTime);
    }

    [Fact]
    public async Task RescheduleTicket_RevalidatesCutoffAfterLockCrossing()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-QQQQQQQQ",
            UsageDate = new DateOnly(2026, 12, 8),
            UsageTime = new TimeOnly(12, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 16, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        ParkClock parkClock = new(
            new SequenceTimeProvider(
                new DateTimeOffset(2026, 12, 7, 16, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero)),
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        SaleService service = new(repository, parkClock, new TicketCodeGenerator());

        // Act
        Func<Task> act = () => service.RescheduleTicketAsync(
            employeeId,
            saleId,
            ticketId,
            new SaleTicketRescheduleRequest(
                new DateOnly(2026, 12, 8),
                new TimeOnly(10, 0)),
            CancellationToken.None);

        // Assert
        TicketActionNotAllowedException exception =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(act);
        Assert.Equal(
            "Solo puedes reprogramar tickets con más de 24 horas de anticipación.",
            exception.Message);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
        Assert.Equal(new TimeOnly(12, 0), ticket.UsageTime);
    }

    [Fact]
    public async Task RescheduleTicket_WrapsConcurrencyConflict()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-RRRRRRRR",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(ticket);
        SaleActionFakeRepository repository = new()
        {
            Sale = sale,
            ThrowSaveConflict = true,
            Schedules =
            [
                new RideSchedule
                {
                    Id = Guid.CreateVersion7(),
                    RideId = ride.Id,
                    DayOfWeek = null,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(20, 0),
                    SlotDurationMinutes = 30,
                    SlotCapacity = 10,
                },
            ],
        };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        Func<Task> act = () => service.RescheduleTicketAsync(
            employeeId,
            saleId,
            ticketId,
            new SaleTicketRescheduleRequest(
                new DateOnly(2026, 12, 9),
                new TimeOnly(8, 0)),
            CancellationToken.None);

        // Assert
        SaleConcurrencyConflictException exception =
            await Assert.ThrowsAsync<SaleConcurrencyConflictException>(act);
        Assert.Equal(
            "La venta fue modificada por otro usuario. Recarga e intenta nuevamente.",
            exception.Message);
        _ = Assert.IsType<SaleUpdateConflictException>(exception.InnerException);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    private sealed class SequenceTimeProvider(
        DateTimeOffset firstNow,
        DateTimeOffset subsequentNow) : TimeProvider
    {
        private int _calls;

        public override DateTimeOffset GetUtcNow()
        {
            _calls++;
            return _calls == 1 ? firstNow : subsequentNow;
        }
    }

    private static SaleService CreateService(SaleActionFakeRepository repository)
    {
        ParkClock parkClock = new(
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero)),
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        return new SaleService(repository, parkClock, new TicketCodeGenerator());
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
