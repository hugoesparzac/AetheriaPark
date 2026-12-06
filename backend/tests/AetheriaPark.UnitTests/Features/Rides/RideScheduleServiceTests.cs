using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.UnitTests.Features.Rides;

public sealed class RideScheduleServiceTests
{
    [Fact]
    public async Task AddAsync_BackToBackWindows_Succeeds()
    {
        // Arrange
        FakeRideRepository repository = new();
        FakeScheduleRepository scheduleRepository = new();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 150m,
            IsActive = true,
        };
        repository.Rides.Add(ride);
        scheduleRepository.Schedules.Add(new RideSchedule
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = 1,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 20,
        });
        RideScheduleService service = new(repository, scheduleRepository);
        RideScheduleRequest request = new(
            1,
            new TimeOnly(12, 0),
            new TimeOnly(14, 0),
            30,
            20);

        // Act
        RideScheduleResponse created = await service.AddAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        RideSchedule schedule = Assert.Single(scheduleRepository.AddedSchedules);
        Assert.Equal(ride.Id, schedule.RideId);
        Assert.Equal(new TimeOnly(12, 0), schedule.StartTime);
        Assert.Equal(new TimeOnly(14, 0), schedule.EndTime);
        Assert.Equal(schedule.Id, created.Id);
        Assert.Equal(1, scheduleRepository.SaveChangesCount);
    }

    [Fact]
    public async Task AddAsync_OverlapsDailyWindow_Throws()
    {
        // Arrange
        FakeRideRepository repository = new();
        FakeScheduleRepository scheduleRepository = new();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 150m,
            IsActive = true,
        };
        repository.Rides.Add(ride);
        scheduleRepository.Schedules.Add(new RideSchedule
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 20,
        });
        RideScheduleService service = new(repository, scheduleRepository);
        RideScheduleRequest request = new(
            1,
            new TimeOnly(11, 0),
            new TimeOnly(13, 0),
            30,
            20);

        // Act
        Func<Task> act = () => service.AddAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        RideScheduleOverlapException exception =
            await Assert.ThrowsAsync<RideScheduleOverlapException>(act);
        Assert.Equal(
            "La franja se superpone con otro horario activo de la atracción.",
            exception.Message);
        Assert.Empty(scheduleRepository.AddedSchedules);
        Assert.Equal(0, scheduleRepository.SaveChangesCount);
    }

    [Fact]
    public async Task AddAsync_OverlapsSameWeekday_Throws()
    {
        // Arrange
        FakeRideRepository repository = new();
        FakeScheduleRepository scheduleRepository = new();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 150m,
            IsActive = true,
        };
        repository.Rides.Add(ride);
        scheduleRepository.Schedules.Add(new RideSchedule
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = 1,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 20,
        });
        RideScheduleService service = new(repository, scheduleRepository);
        RideScheduleRequest request = new(
            1,
            new TimeOnly(11, 0),
            new TimeOnly(13, 0),
            30,
            20);

        // Act
        Func<Task> act = () => service.AddAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<RideScheduleOverlapException>(act);
        Assert.Empty(scheduleRepository.AddedSchedules);
        Assert.Equal(0, scheduleRepository.SaveChangesCount);
    }

    [Fact]
    public async Task AddAsync_DifferentWeekday_Succeeds()
    {
        // Arrange
        FakeRideRepository repository = new();
        FakeScheduleRepository scheduleRepository = new();
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 150m,
            IsActive = true,
        };
        repository.Rides.Add(ride);
        scheduleRepository.Schedules.Add(new RideSchedule
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = 1,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 20,
        });
        RideScheduleService service = new(repository, scheduleRepository);
        RideScheduleRequest request = new(
            2,
            new TimeOnly(10, 0),
            new TimeOnly(12, 0),
            30,
            20);

        // Act
        RideScheduleResponse created = await service.AddAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        RideSchedule schedule = Assert.Single(scheduleRepository.AddedSchedules);
        Assert.Equal((short)2, schedule.DayOfWeek);
        Assert.Equal(schedule.Id, created.Id);
        Assert.Equal(1, scheduleRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_ValidValues_Persists()
    {
        // Arrange
        FakeRideRepository repository = new();
        FakeScheduleRepository scheduleRepository = new();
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
        scheduleRepository.Schedules.Add(schedule);
        RideScheduleService service = new(repository, scheduleRepository);
        RideScheduleRequest request = new(
            3,
            new TimeOnly(15, 0),
            new TimeOnly(17, 0),
            60,
            40);

        // Act
        RideScheduleResponse updated = await service.UpdateAsync(
            ride.Id,
            schedule.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal((short)3, schedule.DayOfWeek);
        Assert.Equal(new TimeOnly(15, 0), schedule.StartTime);
        Assert.Equal(new TimeOnly(17, 0), schedule.EndTime);
        Assert.Equal(60, schedule.SlotDurationMinutes);
        Assert.Equal(40, schedule.SlotCapacity);
        Assert.Equal(schedule.Id, updated.Id);
        Assert.Equal(1, scheduleRepository.SaveChangesCount);
    }

    [Fact]
    public async Task RemoveAsync_SoftDeletesAndFreesWindow()
    {
        // Arrange
        FakeRideRepository repository = new();
        FakeScheduleRepository scheduleRepository = new();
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
        scheduleRepository.Schedules.Add(schedule);
        RideScheduleService service = new(repository, scheduleRepository);
        RideScheduleRequest request = new(
            1,
            new TimeOnly(10, 0),
            new TimeOnly(12, 0),
            30,
            20);

        // Act
        await service.RemoveAsync(
            ride.Id,
            schedule.Id,
            "Admin",
            Guid.Empty,
            CancellationToken.None);
        RideScheduleResponse created = await service.AddAsync(
            ride.Id,
            "Admin",
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        Assert.NotNull(schedule.DeletedAt);
        _ = Assert.Single(scheduleRepository.AddedSchedules);
        Assert.Equal(2, scheduleRepository.SaveChangesCount);
        Assert.Equal(ride.Id, created.RideId);
    }

    private sealed class FakeRideRepository : IRideRepository
    {
        public List<Ride> Rides { get; } = [];

        public Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken) =>
            Task.FromResult(Rides.SingleOrDefault(ride => ride.Id == rideId));

        public Task<Ride?> FindAssignedByIdAsync(
            Guid rideId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Ride?>(null);

        public Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Rides.ToList());

        public Task<List<Ride>> GetPageAsync(
            Guid? assignedEmployeeId,
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult(Rides.Skip(skip).Take(take).ToList());

        public Task<int> CountAsync(
            Guid? assignedEmployeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Rides.Count);

        public Task<List<Ride>> GetAssignedAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<Ride>>([]);

        public Task<bool> ExistsByNameAsync(
            string name,
            Guid? excludeRideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task AddAsync(Ride ride, CancellationToken cancellationToken)
        {
            Rides.Add(ride);
            return Task.CompletedTask;
        }

        public void Remove(Ride ride) => Rides.Remove(ride);

        public Task ClearActiveAssignmentsAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task ClearActiveSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeScheduleRepository : IRideScheduleRepository
    {
        public List<RideSchedule> Schedules { get; } = [];

        public List<RideSchedule> AddedSchedules { get; } = [];

        public int SaveChangesCount { get; private set; }

        public Task<List<RideSchedule>> GetActiveSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Schedules.Where(schedule =>
                    schedule.RideId == rideId && schedule.DeletedAt == null).ToList());

        public Task<RideSchedule?> FindByIdAsync(
            Guid scheduleId,
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Schedules.SingleOrDefault(schedule =>
                    schedule.Id == scheduleId && schedule.RideId == rideId));

        public Task<IRideWriteLock> LockRideAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IRideWriteLock>(new FakeWriteLock());

        public Task AddAsync(RideSchedule schedule, CancellationToken cancellationToken)
        {
            AddedSchedules.Add(schedule);
            Schedules.Add(schedule);
            return Task.CompletedTask;
        }

        public void Remove(RideSchedule schedule) => schedule.DeletedAt = DateTimeOffset.UtcNow;

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            return Task.CompletedTask;
        }

        private sealed class FakeWriteLock : IRideWriteLock
        {
            public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
