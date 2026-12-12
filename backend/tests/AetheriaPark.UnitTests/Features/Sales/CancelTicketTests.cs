using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class CancelTicketTests
{
    [Fact]
    public async Task CancelTicket_SoftDeletesTicketAndRecalculatesSaleTotal()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        var canceledTicketId = Guid.CreateVersion7();
        var remainingTicketId = Guid.CreateVersion7();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket canceledTicket = new()
        {
            Id = canceledTicketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-GGGGGGGG",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Ticket remainingTicket = new()
        {
            Id = remainingTicketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-HHHHHHHH",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(11, 0),
            UnitPrice = 25.25m,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
        };
        sale.Tickets.Add(canceledTicket);
        sale.Tickets.Add(remainingTicket);
        SaleActionFakeRepository repository = new() { Sale = sale };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        SaleTicketCancellationResponse response = await service.CancelTicketAsync(
            employeeId,
            saleId,
            canceledTicketId,
            CancellationToken.None);

        // Assert
        Assert.Equal(25.25m, response.TotalAmount);
        Assert.False(response.SaleCanceled);
        Assert.Equal(25.25m, sale.TotalAmount);
        Ticket removedTicket = Assert.Single(repository.RemovedTickets);
        Assert.Equal(canceledTicketId, removedTicket.Id);
        Assert.Empty(repository.RemovedSales);
        Assert.Null(remainingTicket.DeletedAt);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal([ride.Id], repository.LockedRideIds);
        Assert.Equal(1, repository.SaveCalls);
        Assert.Equal(1, repository.CommitCalls);
        Assert.Equal(1, repository.SaveCallsAtCommit);
    }

    [Fact]
    public async Task CancelTicket_AutoCancelsSaleWhenNoActiveTicketsRemain()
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
            TicketCode = "AP-20261207-IIIIIIII",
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
        SaleActionFakeRepository repository = new() { Sale = sale };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        SaleTicketCancellationResponse response = await service.CancelTicketAsync(
            employeeId,
            saleId,
            ticketId,
            CancellationToken.None);

        // Assert
        Assert.Equal(0m, response.TotalAmount);
        Assert.True(response.SaleCanceled);
        Assert.Equal(0m, sale.TotalAmount);
        Assert.Single(repository.RemovedTickets);
        Sale removedSale = Assert.Single(repository.RemovedSales);
        Assert.Equal(saleId, removedSale.Id);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(1, repository.SaveCalls);
        Assert.Equal(1, repository.CommitCalls);
    }

    [Fact]
    public async Task CancelTicket_AllowsDeactivatedAssignedRideAndRejectsUnassignedRide()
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
            IsActive = false,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261207-JJJJJJJJ",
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
        SaleActionFakeRepository repository = new() { Sale = sale };
        SaleService service = CreateService(repository);

        // Act
        RideAccessDeniedException exception =
            await Assert.ThrowsAsync<RideAccessDeniedException>(
                () => service.CancelTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    CancellationToken.None));

        // Assert
        Assert.Equal("No tienes acceso a esta atracción.", exception.Message);
        Assert.Empty(repository.RemovedTickets);
        Assert.Empty(repository.RemovedSales);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Arrange
        repository.AssignedRides[ride.Id] = ride;

        // Act
        SaleTicketCancellationResponse response = await service.CancelTicketAsync(
            employeeId,
            saleId,
            ticketId,
            CancellationToken.None);

        // Assert
        Assert.Equal(0m, response.TotalAmount);
        Assert.True(response.SaleCanceled);
        Assert.Single(repository.RemovedTickets);
        Assert.Single(repository.RemovedSales);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    [Fact]
    public async Task CancelTicket_RejectsTwentyFourHourCutoffOrCheckedInTicket()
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
            TicketCode = "AP-20261207-KKKKKKKK",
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
        SaleActionFakeRepository repository = new() { Sale = sale };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        TicketActionNotAllowedException cutoffException =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.CancelTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "Solo puedes cancelar tickets con más de 24 horas de anticipación.",
            cutoffException.Message);
        Assert.Empty(repository.RemovedTickets);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);

        // Arrange
        ticket.UsageDate = new DateOnly(2026, 12, 9);
        ticket.UsageTime = new TimeOnly(10, 0);
        ticket.CheckedInAt = new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero);
        ticket.CheckedInByEmployeeId = employeeId;

        // Act
        TicketActionNotAllowedException checkedInException =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.CancelTicketAsync(
                    employeeId,
                    saleId,
                    ticketId,
                    CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket ya fue utilizado y no puede cancelarse.",
            checkedInException.Message);
        Assert.Empty(repository.RemovedTickets);
        Assert.Empty(repository.RemovedSales);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
    }

    [Fact]
    public async Task CancelTicket_RejectsSoftDeletedTicket()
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
            TicketCode = "AP-20261207-SSSSSSSS",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
            DeletedAt = new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero),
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
        SaleActionFakeRepository repository = new() { Sale = sale };
        repository.AssignedRides[ride.Id] = ride;
        SaleService service = CreateService(repository);

        // Act
        Func<Task> act = () => service.CancelTicketAsync(
            employeeId,
            saleId,
            ticketId,
            CancellationToken.None);

        // Assert
        TicketNotFoundException exception =
            await Assert.ThrowsAsync<TicketNotFoundException>(act);
        Assert.Equal("El ticket no existe en esta venta.", exception.Message);
        Assert.Empty(repository.RemovedTickets);
        Assert.Equal(0, repository.LockCalls);
        Assert.Equal(0, repository.SaveCalls);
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
