using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class CancelSaleTests
{
    [Fact]
    public async Task CancelSale_SoftDeletesSaleAndAllActiveTickets()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        Ride firstRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride secondRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ticket firstTicket = new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = firstRide.Id,
            Ride = firstRide,
            TicketCode = "AP-20261207-LLLLLLLL",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Ticket secondTicket = new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = secondRide.Id,
            Ride = secondRide,
            TicketCode = "AP-20261207-MMMMMMMM",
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
        sale.Tickets.Add(firstTicket);
        sale.Tickets.Add(secondTicket);
        SaleActionFakeRepository repository = new() { Sale = sale };
        repository.AssignedRides[firstRide.Id] = firstRide;
        repository.AssignedRides[secondRide.Id] = secondRide;
        SaleService service = CreateService(repository);

        // Act
        await service.CancelSaleAsync(
            employeeId,
            saleId,
            CancellationToken.None);

        // Assert
        Assert.Equal(2, repository.RemovedTickets.Count);
        Assert.Contains(repository.RemovedTickets, ticket => ticket.Id == firstTicket.Id);
        Assert.Contains(repository.RemovedTickets, ticket => ticket.Id == secondTicket.Id);
        Sale removedSale = Assert.Single(repository.RemovedSales);
        Assert.Equal(saleId, removedSale.Id);
        Assert.Equal(1, repository.LockCalls);
        Assert.Equal(
            new[] { firstRide.Id, secondRide.Id }.Order().ToList(),
            repository.LockedRideIds);
        Assert.Equal(1, repository.SaveCalls);
        Assert.Equal(1, repository.CommitCalls);
        Assert.Equal(1, repository.SaveCallsAtCommit);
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
