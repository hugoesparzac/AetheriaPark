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

    private sealed class FakeRideRepository : IRideRepository
    {
        public List<Ride> Added { get; } = [];

        public List<string> ExistingNames { get; } = [];

        public int SaveChangesCount { get; private set; }

        public Task<bool> ExistsByNameAsync(
            string name,
            Guid? excludeRideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(ExistingNames.Any(existing =>
                string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)));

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
