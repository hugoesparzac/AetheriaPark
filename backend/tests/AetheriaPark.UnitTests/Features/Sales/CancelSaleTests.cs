using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class CancelSaleTests
{
    public enum IneligibleTicket
    {
        CheckedIn,
        Within24Hours,
        UnassignedRide,
    }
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

    [Theory]
    [InlineData(IneligibleTicket.CheckedIn)]
    [InlineData(IneligibleTicket.Within24Hours)]
    [InlineData(IneligibleTicket.UnassignedRide)]
    public async Task CancelSale_RejectsAtomicallyWhenAnyTicketIsIneligible(
        IneligibleTicket ineligibleTicket)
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
        Ticket validTicket = new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = firstRide.Id,
            Ride = firstRide,
            TicketCode = "AP-20261207-NNNNNNNN",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };
        Ticket ineligible = new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = secondRide.Id,
            Ride = secondRide,
            TicketCode = "AP-20261207-OOOOOOOO",
            UsageDate = new DateOnly(2026, 12, 9),
            UsageTime = new TimeOnly(11, 0),
            UnitPrice = 25.25m,
        };
        if (ineligibleTicket == IneligibleTicket.CheckedIn)
        {
            ineligible.CheckedInAt =
                new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero);
            ineligible.CheckedInByEmployeeId = employeeId;
        }

        if (ineligibleTicket == IneligibleTicket.Within24Hours)
        {
            ineligible.UsageDate = new DateOnly(2026, 12, 8);
            ineligible.UsageTime = new TimeOnly(12, 0);
        }

        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
        };
        sale.Tickets.Add(validTicket);
        sale.Tickets.Add(ineligible);
        SaleActionFakeRepository repository = new() { Sale = sale };
        repository.AssignedRides[firstRide.Id] = firstRide;
        if (ineligibleTicket != IneligibleTicket.UnassignedRide)
        {
            repository.AssignedRides[secondRide.Id] = secondRide;
        }

        SaleService service = CreateService(repository);

        // Act
        Func<Task> act = () => service.CancelSaleAsync(
            employeeId,
            saleId,
            CancellationToken.None);

        // Assert
        if (ineligibleTicket == IneligibleTicket.UnassignedRide)
        {
            _ = await Assert.ThrowsAsync<RideAccessDeniedException>(act);
        }
        else
        {
            _ = await Assert.ThrowsAsync<TicketActionNotAllowedException>(act);
        }

        Assert.Empty(repository.RemovedTickets);
        Assert.Empty(repository.RemovedSales);
        Assert.Null(validTicket.DeletedAt);
        Assert.Null(ineligible.DeletedAt);
        Assert.Equal(50.50m, sale.TotalAmount);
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
