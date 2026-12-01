using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.UnitTests.Features.Rides;

public sealed class RideServiceTests
{
    [Fact]
    public async Task CreateAsync_TrimsNameAndStoresBlankDescriptionAsNull()
    {
        // Arrange
        FakeRideRepository repository = new();
        RideService service = new(repository);
        RideRequest request = new("  Montaña Rusa  ", "   ", 150m);

        // Act
        Ride created = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        Ride persisted = Assert.Single(repository.Added);
        Assert.Equal("Montaña Rusa", persisted.Name);
        Assert.Null(persisted.Description);
        Assert.Equal(150m, persisted.TicketPrice);
        Assert.Same(persisted, created);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    private sealed class FakeRideRepository : IRideRepository
    {
        public List<Ride> Added { get; } = [];

        public int SaveChangesCount { get; private set; }

        public Task AddAsync(Ride ride, CancellationToken cancellationToken)
        {
            Added.Add(ride);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            return Task.CompletedTask;
        }
    }
}
