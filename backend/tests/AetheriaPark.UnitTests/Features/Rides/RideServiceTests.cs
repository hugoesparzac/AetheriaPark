using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.UnitTests.Features.Rides;

public sealed class RideServiceTests
{
    [Fact]
    public async Task GetPageAsync_RideOperator_ReturnsOnlyAssignedRides()
    {
        // Arrange
        FakeRideRepository repository = new();
        Ride assigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 150m,
            IsActive = true,
        };
        Ride other = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 80m,
            IsActive = true,
        };
        repository.Rides.AddRange([assigned, other]);
        repository.AssignedRideIds.Add(assigned.Id);
        RideService service = new(repository);
        var employeeId = Guid.CreateVersion7();

        // Act
        PagedResult<RideResponse> rides = await service.GetPageAsync(
            "RideOperator",
            employeeId,
            PageRequest.DefaultPage,
            PageRequest.DefaultPageSize,
            CancellationToken.None);

        // Assert
        RideResponse ride = Assert.Single(rides.Items);
        Assert.Equal(assigned.Id, ride.Id);
        Assert.Equal("Montaña Rusa", ride.Name);
    }

    [Fact]
    public async Task CreateAsync_TrimsNameAndStoresBlankDescriptionAsNull()
    {
        // Arrange
        FakeRideRepository repository = new();
        RideService service = new(repository);
        RideRequest request = new("  Montaña Rusa  ", "   ", 150m);

        // Act
        RideResponse created = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        Ride persisted = Assert.Single(repository.Added);
        Assert.Equal("Montaña Rusa", persisted.Name);
        Assert.Null(persisted.Description);
        Assert.Equal(150m, persisted.TicketPrice);
        Assert.Equal(persisted.Id, created.Id);
        Assert.Equal(150m, created.TicketPrice);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Theory]
    [InlineData("montaña rusa")]
    [InlineData("  MONTAÑA RUSA  ")]
    public async Task CreateAsync_RejectsDuplicateNameIgnoringCaseAndSurroundingWhitespace(
        string duplicateName)
    {
        // Arrange
        FakeRideRepository repository = new();
        repository.ExistingNames.Add("Montaña Rusa");
        RideService service = new(repository);
        RideRequest request = new(duplicateName, null, 150m);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        RideNameConflictException exception =
            await Assert.ThrowsAsync<RideNameConflictException>(act);
        Assert.Equal("Ya existe una atracción con ese nombre.", exception.Message);
        Assert.Empty(repository.Added);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_AllowsKeepingItsOwnName_CaseInsensitive()
    {
        // Arrange
        FakeRideRepository repository = new();
        Ride existing = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            Description = "Clásica",
            TicketPrice = 100m,
            IsActive = true,
        };
        repository.Rides.Add(existing);
        RideService service = new(repository);
        RideRequest request = new("  MONTAÑA RUSA  ", null, 150m, false);

        // Act
        RideResponse updated = await service.UpdateAsync(
            existing.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(existing.Id, updated.Id);
        Assert.Equal("MONTAÑA RUSA", updated.Name);
        Assert.Null(updated.Description);
        Assert.Equal(150m, updated.TicketPrice);
        Assert.False(updated.IsActive);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_RejectsNameTakenByAnotherRide()
    {
        // Arrange
        FakeRideRepository repository = new();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 80m,
            IsActive = true,
        };
        Ride other = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 120m,
            IsActive = true,
        };
        repository.Rides.Add(ride);
        repository.Rides.Add(other);
        RideService service = new(repository);
        RideRequest request = new(" montaña rusa ", null, 80m, true);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        RideNameConflictException exception =
            await Assert.ThrowsAsync<RideNameConflictException>(act);
        Assert.Equal("Ya existe una atracción con ese nombre.", exception.Message);
        Assert.Equal("Carrusel", ride.Name);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsNotFound_WhenRideDoesNotExist()
    {
        // Arrange
        FakeRideRepository repository = new();
        RideService service = new(repository);
        RideRequest request = new("Montaña Rusa", null, 100m);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            Guid.CreateVersion7(),
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        RideNotFoundException exception = await Assert.ThrowsAsync<RideNotFoundException>(act);
        Assert.Equal("La atracción no existe.", exception.Message);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteAsync_ClearsActiveSchedules()
    {
        // Arrange
        FakeRideRepository repository = new();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 150m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = 1,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 20,
        };
        repository.Rides.Add(ride);
        repository.Schedules.Add(schedule);
        RideService service = new(repository);

        // Act
        await service.DeleteAsync(ride.Id, CancellationToken.None);

        // Assert
        Assert.NotNull(schedule.DeletedAt);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsNotFound_WhenRideDoesNotExist()
    {
        // Arrange
        FakeRideRepository repository = new();
        RideService service = new(repository);

        // Act
        Func<Task> act = () => service.DeleteAsync(
            Guid.CreateVersion7(),
            CancellationToken.None);

        // Assert
        RideNotFoundException exception = await Assert.ThrowsAsync<RideNotFoundException>(act);
        Assert.Equal("La atracción no existe.", exception.Message);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task CreateAsync_TranslatesUniqueViolation_ToNameConflict()
    {
        // Arrange
        FakeRideRepository repository = new() { ThrowUniqueViolationOnSave = true };
        RideService service = new(repository);
        RideRequest request = new("Montaña Rusa", null, 150m);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        RideNameConflictException exception =
            await Assert.ThrowsAsync<RideNameConflictException>(act);
        Assert.Equal("Ya existe una atracción con ese nombre.", exception.Message);
        Assert.IsType<RideNameUniqueViolationException>(exception.InnerException);
    }

    [Fact]
    public async Task UpdateAsync_TranslatesConcurrencyConflict_ToConcurrencyConflict()
    {
        // Arrange
        FakeRideRepository repository = new() { ThrowConcurrencyConflictOnSave = true };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 100m,
            IsActive = true,
        };
        repository.Rides.Add(ride);
        RideService service = new(repository);
        RideRequest request = new("Montaña Rusa Extrema", null, 150m);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        RideConcurrencyConflictException exception =
            await Assert.ThrowsAsync<RideConcurrencyConflictException>(act);
        Assert.Equal(
            "La atracción fue modificada por otro usuario. Recarga e intenta nuevamente.",
            exception.Message);
        Assert.IsType<RideUpdateConflictException>(exception.InnerException);
    }

    private sealed class FakeRideRepository : IRideRepository
    {
        public List<Ride> Added { get; } = [];

        public List<Ride> Rides { get; } = [];

        public List<RideSchedule> Schedules { get; } = [];

        public List<string> ExistingNames { get; } = [];

        public HashSet<Guid> AssignedRideIds { get; } = [];

        public bool ThrowUniqueViolationOnSave { get; init; }

        public bool ThrowConcurrencyConflictOnSave { get; init; }

        public int SaveChangesCount { get; private set; }

        public Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken) =>
            Task.FromResult(Rides.SingleOrDefault(ride => ride.Id == rideId));

        public Task<Ride?> FindAssignedByIdAsync(
            Guid rideId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Rides.SingleOrDefault(ride =>
                    ride.Id == rideId && AssignedRideIds.Contains(ride.Id)));

        public Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Rides.ToList());

        public Task<List<Ride>> GetPageAsync(
            Guid? assignedEmployeeId,
            int skip,
            int take,
            CancellationToken cancellationToken)
        {
            IEnumerable<Ride> query = assignedEmployeeId is null
                ? Rides
                : Rides.Where(ride => AssignedRideIds.Contains(ride.Id));
            return Task.FromResult(query.Skip(skip).Take(take).ToList());
        }

        public Task<int> CountAsync(
            Guid? assignedEmployeeId,
            CancellationToken cancellationToken)
        {
            int count = assignedEmployeeId is null
                ? Rides.Count
                : Rides.Count(ride => AssignedRideIds.Contains(ride.Id));
            return Task.FromResult(count);
        }

        public Task<List<Ride>> GetAssignedAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Rides.Where(ride => AssignedRideIds.Contains(ride.Id))
                    .OrderBy(ride => ride.Name, StringComparer.Ordinal)
                    .ToList());

        public Task<bool> ExistsByNameAsync(
            string name,
            Guid? excludeRideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                ExistingNames.Any(existing =>
                    string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                || Rides.Any(ride =>
                    ride.Id != excludeRideId
                    && string.Equals(ride.Name, name, StringComparison.OrdinalIgnoreCase)));

        public Task AddAsync(Ride ride, CancellationToken cancellationToken)
        {
            Added.Add(ride);
            return Task.CompletedTask;
        }

        public void Remove(Ride ride) => Rides.Remove(ride);

        public Task ClearActiveAssignmentsAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task ClearActiveSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken)
        {
            foreach (RideSchedule schedule in Schedules.Where(schedule =>
                schedule.RideId == rideId))
            {
                schedule.DeletedAt = DateTimeOffset.UtcNow;
            }

            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            if (ThrowUniqueViolationOnSave)
            {
                throw new RideNameUniqueViolationException("Nombre duplicado.");
            }

            if (ThrowConcurrencyConflictOnSave)
            {
                throw new RideUpdateConflictException("Conflicto de actualización.");
            }

            return Task.CompletedTask;
        }
    }
}
