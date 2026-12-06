using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AetheriaPark.IntegrationTests.Features.Buyers;

[Collection(PostgreSqlCollection.Name)]
public sealed class BuyerPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly DbContextOptions<AetheriaParkDbContext> _options =
        new DbContextOptionsBuilder<AetheriaParkDbContext>()
            .UseNpgsql(fixture.ConnectionString)
            .Options;

    public async ValueTask InitializeAsync()
    {
        await using AetheriaParkDbContext db = new(_options);
        _ = await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task BuyerPersistence_EnforcesCaseInsensitiveActiveDocumentUniqueness_AndAllowsReuseAfterSoftDelete()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Buyer firstBuyer = CreateBuyer("DOC-CASE-1");
        _ = db.Buyers.Add(firstBuyer);
        _ = await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        _ = db.Buyers.Add(CreateBuyer("doc-case-1"));

        // Act
        Func<Task> duplicateAct = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException duplicateException =
            await Assert.ThrowsAsync<DbUpdateException>(duplicateAct);
        var postgresException = duplicateException.InnerException as PostgresException;
        Assert.NotNull(postgresException);
        Assert.Equal("ux_buyers_document_active", postgresException.ConstraintName);

        // Arrange
        db.ChangeTracker.Clear();
        Buyer storedBuyer = await db.Buyers.SingleAsync(buyer => buyer.Id == firstBuyer.Id);
        storedBuyer.DeletedAt = DateTimeOffset.UtcNow;
        _ = await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        _ = db.Buyers.Add(CreateBuyer("DOC-CASE-1"));

        // Act
        _ = await db.SaveChangesAsync();

        // Assert
        Assert.Equal(1, await db.Buyers.CountAsync());
        Assert.Equal(2, await db.Buyers.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task BuyerRepository_TranslatesDuplicateDocument_ToUniqueViolation()
    {
        // Arrange
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(CreateBuyer("BUY-REPO-DUP-001"));
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        BuyerRepository repository = new(db);
        await repository.AddAsync(
            CreateBuyer("buy-repo-dup-001"),
            CancellationToken.None);

        // Act
        Func<Task> act = () => repository.SaveChangesAsync(CancellationToken.None);

        // Assert
        BuyerDocumentUniqueViolationException exception =
            await Assert.ThrowsAsync<BuyerDocumentUniqueViolationException>(act);
        DbUpdateException updateException =
            Assert.IsType<DbUpdateException>(exception.InnerException);
        PostgresException postgresException =
            Assert.IsType<PostgresException>(updateException.InnerException);
        Assert.Equal("ux_buyers_document_active", postgresException.ConstraintName);
    }

    [Fact]
    public async Task BuyerRepository_TranslatesConcurrencyConflict_ToUpdateConflict()
    {
        // Arrange
        Buyer buyer = CreateBuyer("BUY-CONC-001");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext firstDb = new(_options);
        await using AetheriaParkDbContext secondDb = new(_options);
        BuyerRepository firstRepository = new(firstDb);
        BuyerRepository secondRepository = new(secondDb);
        Buyer? firstCopy = await firstRepository.FindByIdAsync(
            buyer.Id,
            CancellationToken.None);
        Buyer? secondCopy = await secondRepository.FindByIdAsync(
            buyer.Id,
            CancellationToken.None);
        Assert.NotNull(firstCopy);
        Assert.NotNull(secondCopy);
        firstCopy.FirstName = "First";
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        secondCopy.FirstName = "Second";

        // Act
        Func<Task> act = () => secondRepository.SaveChangesAsync(CancellationToken.None);

        // Assert
        BuyerUpdateConflictException exception =
            await Assert.ThrowsAsync<BuyerUpdateConflictException>(act);
        Assert.IsType<DbUpdateConcurrencyException>(exception.InnerException);
    }

    private static Buyer CreateBuyer(string documentNumber) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = documentNumber,
        };
}
