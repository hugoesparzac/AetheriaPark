using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Business.Features.Tickets;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.UnitTests.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Tickets;

public sealed class CheckInTests
{
    [Fact]
    public async Task CheckIn_MarksAssignedActiveRideTicketAndRecordsOperatorAndTimestamp()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        TicketCheckInResponse response = await service.CheckInAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(fixture.Ticket.Id, response.TicketId);
        Assert.Equal(fixture.Ticket.TicketCode, response.TicketCode);
        Assert.Equal(fixture.Ride.Id, response.RideId);
        Assert.Equal("Carrusel", response.RideName);
        Assert.Equal(new DateOnly(2026, 12, 12), response.UsageDate);
        Assert.Equal(new TimeOnly(12, 0), response.UsageTime);
        Assert.Equal("Ada", response.BuyerFirstName);
        Assert.Equal("Lovelace", response.BuyerLastName);
        Assert.Equal("BUY-001", response.BuyerDocumentNumber);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 12, 12, 5, 0, TimeSpan.FromHours(-6)),
            response.CheckedInAt);
        Assert.Equal(response.CheckedInAt, fixture.Ticket.CheckedInAt);
        Assert.Equal(employeeId, fixture.Ticket.CheckedInByEmployeeId);
        Assert.Equal(1, fixture.Repository.SaveCalls);
        Assert.Equal(fixture.Ride.Id, fixture.SaleRepository.LastRequestedScheduleRideId);
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public async Task CheckIn_MatchesScheduleDayOfWeek(short dayOfWeek, bool shouldSucceed)
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.Ticket.UsageDate = new DateOnly(2026, 12, 12);
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules =
        [
            CreateSchedule(fixture.Ride.Id, dayOfWeek),
        ];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        if (shouldSucceed)
        {
            TicketCheckInResponse response = await service.CheckInAsync(
                employeeId,
                request,
                CancellationToken.None);
            Assert.NotNull(response);
        }
        else
        {
            SaleSlotUnavailableException exception =
                await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                    () => service.CheckInAsync(employeeId, request, CancellationToken.None));
            Assert.Equal(
                "El ticket no tiene una franja activa para su horario.",
                exception.Message);
        }

        // Assert
        Assert.Equal(shouldSucceed ? 1 : 0, fixture.Repository.SaveCalls);
        Assert.Equal(shouldSucceed, fixture.Ticket.CheckedInAt is not null);
    }

    [Fact]
    public async Task CheckIn_MapsConcurrencyConflictToTicketActionNotAllowed()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.Repository.ThrowSaveConflict = true;
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        TicketActionNotAllowedException exception =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket fue modificado por otro usuario. Intenta nuevamente.",
            exception.Message);
        Assert.Equal(1, fixture.Repository.SaveCalls);
    }

    [Fact]
    public async Task CheckIn_NormalizesTrimmedCaseInsensitiveCode()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(
            fixture.Ride.Id,
            "  ap-20261212-aaaaaaaa  ");

        // Act
        TicketCheckInResponse response = await service.CheckInAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal("AP-20261212-AAAAAAAA", response.TicketCode);
        Assert.Equal("AP-20261212-AAAAAAAA", fixture.Repository.LastRequestedTicketCode);
        Assert.Equal(1, fixture.Repository.SaveCalls);
    }

    [Fact]
    public async Task CheckIn_RejectsUnassignedStation()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        RideAccessDeniedException exception = await Assert.ThrowsAsync<RideAccessDeniedException>(
            () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal("No tienes acceso a esta atracción.", exception.Message);
        Assert.Null(fixture.Repository.LastRequestedTicketCode);
        Assert.Equal(0, fixture.Repository.SaveCalls);
        Assert.Null(fixture.Ticket.CheckedInAt);
    }

    [Fact]
    public async Task CheckIn_RejectsAlreadyCheckedInTicket()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.Ticket.CheckedInAt =
            new DateTimeOffset(2026, 12, 12, 11, 50, 0, TimeSpan.FromHours(-6));
        fixture.Ticket.CheckedInByEmployeeId = Guid.CreateVersion7();
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        TicketActionNotAllowedException exception =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal("El ticket ya fue utilizado.", exception.Message);
        Assert.Equal(0, fixture.Repository.SaveCalls);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 12, 11, 50, 0, TimeSpan.FromHours(-6)),
            fixture.Ticket.CheckedInAt);
    }

    [Fact]
    public async Task CheckIn_RejectsTicketForDifferentRideThanStation()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        Ride otherRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 30m,
            IsActive = true,
        };
        fixture.SaleRepository.AssignedRides[otherRide.Id] = otherRide;
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(otherRide.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(otherRide.Id, fixture.Ticket.TicketCode);

        // Act
        TicketActionNotAllowedException exception =
            await Assert.ThrowsAsync<TicketActionNotAllowedException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal("El ticket pertenece a otra atracción.", exception.Message);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);
    }

    [Fact]
    public async Task CheckIn_RejectsDeactivatedRide()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.Ride.IsActive = false;
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        SaleRideUnavailableException exception =
            await Assert.ThrowsAsync<SaleRideUnavailableException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal("La atracción no está disponible.", exception.Message);
        Assert.Null(fixture.Repository.LastRequestedTicketCode);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);
    }

    [Fact]
    public async Task CheckIn_RejectsWrongParkDate()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 13, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        SaleSlotUnavailableException exception =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket no corresponde a la fecha actual del parque.",
            exception.Message);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);
    }

    [Theory]
    [InlineData(17, 59, "El turno del ticket aún no ha comenzado.")]
    [InlineData(18, 30, "El turno del ticket ya terminó.")]
    public async Task CheckIn_RejectsBeforeSlotStartAndAtSlotEnd(
        int utcHour,
        int utcMinute,
        string expectedMessage)
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, utcHour, utcMinute, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        SaleSlotUnavailableException exception =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal(expectedMessage, exception.Message);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);
    }

    [Fact]
    public async Task CheckIn_RejectsUnalignedOrMissingActiveScheduleSlot()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        fixture.Ticket.UsageTime = new TimeOnly(12, 15);
        fixture.SaleRepository.AssignedRides[fixture.Ride.Id] = fixture.Ride;
        fixture.SaleRepository.Schedules = [CreateSchedule(fixture.Ride.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 20, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(fixture.Ride.Id, fixture.Ticket.TicketCode);

        // Act
        SaleSlotUnavailableException unalignedException =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket no tiene una franja activa para su horario.",
            unalignedException.Message);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);

        // Arrange
        fixture.Ticket.UsageTime = new TimeOnly(12, 0);
        fixture.SaleRepository.Schedules = [];

        // Act
        SaleSlotUnavailableException missingException =
            await Assert.ThrowsAsync<SaleSlotUnavailableException>(
                () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal(
            "El ticket no tiene una franja activa para su horario.",
            missingException.Message);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);
    }

    [Fact]
    public async Task CheckIn_RejectsTicketRideNotAssignedToOperator()
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        TicketCheckInFixture fixture = CreateFixture();
        Ride otherRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 30m,
            IsActive = true,
        };
        fixture.SaleRepository.AssignedRides[otherRide.Id] = otherRide;
        fixture.SaleRepository.Schedules = [CreateSchedule(otherRide.Id)];
        TicketCheckInService service = CreateService(
            fixture.Repository,
            fixture.SaleRepository,
            new DateTimeOffset(2026, 12, 12, 18, 5, 0, TimeSpan.Zero));
        TicketCheckInRequest request = new(otherRide.Id, fixture.Ticket.TicketCode);

        // Act
        RideAccessDeniedException exception = await Assert.ThrowsAsync<RideAccessDeniedException>(
            () => service.CheckInAsync(employeeId, request, CancellationToken.None));

        // Assert
        Assert.Equal("No tienes acceso a esta atracción.", exception.Message);
        Assert.Null(fixture.Ticket.CheckedInAt);
        Assert.Equal(0, fixture.Repository.SaveCalls);
    }

    private static TicketCheckInFixture CreateFixture()
    {
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-001",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            Buyer = buyer,
            EmployeeId = Guid.CreateVersion7(),
            SaleDate = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        Ticket ticket = new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            Sale = sale,
            RideId = ride.Id,
            Ride = ride,
            TicketCode = "AP-20261212-AAAAAAAA",
            UsageDate = new DateOnly(2026, 12, 12),
            UsageTime = new TimeOnly(12, 0),
            UnitPrice = 25.25m,
        };
        return new TicketCheckInFixture(
            new TicketCheckInFakeRepository { Ticket = ticket },
            new SaleActionFakeRepository(),
            ride,
            ticket);
    }

    private static RideSchedule CreateSchedule(Guid rideId, short? dayOfWeek = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            RideId = rideId,
            DayOfWeek = dayOfWeek,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };

    private static TicketCheckInService CreateService(
        TicketCheckInFakeRepository repository,
        SaleActionFakeRepository saleRepository,
        DateTimeOffset utcNow) =>
        new(
            repository,
            saleRepository,
            new ParkClock(
                new FixedTimeProvider(utcNow),
                Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" })));

    private sealed record TicketCheckInFixture(
        TicketCheckInFakeRepository Repository,
        SaleActionFakeRepository SaleRepository,
        Ride Ride,
        Ticket Ticket);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
