using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Data.Features.Buyers;

namespace AetheriaPark.UnitTests.Features.Buyers;

public sealed class BuyerServiceTests
{
    [Fact]
    public async Task BuyerService_CreateAsync_TrimsText_LowercasesEmail_AndNullsBlankOptionals()
    {
        // Arrange
        FakeBuyerRepository repository = new();
        BuyerService service = new(repository);
        BuyerRequest request = new(
            FirstName: "  Ada  ",
            LastName: "  Lovelace  ",
            DocumentNumber: "  DOC-001  ",
            Email: "  ADA@EXAMPLE.COM  ",
            Phone: "   ");

        // Act
        BuyerResponse response = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal("Ada", response.FirstName);
        Assert.Equal("Lovelace", response.LastName);
        Assert.Equal("DOC-001", response.DocumentNumber);
        Assert.Equal("ada@example.com", response.Email);
        Assert.Null(response.Phone);
        Buyer buyer = Assert.Single(repository.Added);
        Assert.Equal("Ada", buyer.FirstName);
        Assert.Equal("Lovelace", buyer.LastName);
        Assert.Equal("DOC-001", buyer.DocumentNumber);
        Assert.Equal("ada@example.com", buyer.Email);
        Assert.Null(buyer.Phone);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task BuyerService_CreateAsync_ThrowsDocumentConflict_ForActiveDocument_IgnoringCaseAndWhitespace()
    {
        // Arrange
        FakeBuyerRepository repository = new();
        repository.ExistingDocumentNumbers.Add("DOC-001");
        BuyerService service = new(repository);
        BuyerRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "  doc-001  ",
            Email: null,
            Phone: null);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        BuyerDocumentConflictException exception =
            await Assert.ThrowsAsync<BuyerDocumentConflictException>(act);
        Assert.Equal(
            "Ya existe un comprador con ese número de documento.",
            exception.Message);
        Assert.Empty(repository.Added);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task BuyerService_UpdateAsync_TrimsAndNormalizesFields()
    {
        // Arrange
        FakeBuyerRepository repository = new();
        Buyer existing = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Old",
            LastName = "Name",
            DocumentNumber = "DOC-OLD",
        };
        repository.Buyers.Add(existing);
        BuyerService service = new(repository);
        BuyerRequest request = new(
            FirstName: "  Grace  ",
            LastName: "  Hopper  ",
            DocumentNumber: "  DOC-NEW  ",
            Email: "  GRACE@EXAMPLE.COM  ",
            Phone: "  ");

        // Act
        BuyerResponse response = await service.UpdateAsync(
            existing.Id,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(existing.Id, response.Id);
        Assert.Equal("Grace", response.FirstName);
        Assert.Equal("Hopper", response.LastName);
        Assert.Equal("DOC-NEW", response.DocumentNumber);
        Assert.Equal("grace@example.com", response.Email);
        Assert.Null(response.Phone);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task BuyerService_GetByIdAsync_ThrowsNotFound()
    {
        // Arrange
        BuyerService service = new(new FakeBuyerRepository());

        // Act
        Func<Task> act = () => service.GetByIdAsync(Guid.CreateVersion7(), CancellationToken.None);

        // Assert
        BuyerNotFoundException exception =
            await Assert.ThrowsAsync<BuyerNotFoundException>(act);
        Assert.Equal("El comprador no existe.", exception.Message);
    }

    [Fact]
    public async Task BuyerService_DeleteAsync_RemovesBuyer()
    {
        // Arrange
        FakeBuyerRepository repository = new();
        Buyer existing = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-DELETE",
        };
        repository.Buyers.Add(existing);
        BuyerService service = new(repository);

        // Act
        await service.DeleteAsync(existing.Id, CancellationToken.None);

        // Assert
        Assert.Contains(existing, repository.Removed);
        Assert.Empty(repository.Buyers);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task BuyerService_TranslatesUniqueViolation_ToDocumentConflict()
    {
        // Arrange
        FakeBuyerRepository repository = new()
        {
            ThrowDocumentUniqueViolationOnSave = true,
        };
        BuyerService service = new(repository);
        BuyerRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "DOC-UNIQUE",
            Email: null,
            Phone: null);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        BuyerDocumentConflictException exception =
            await Assert.ThrowsAsync<BuyerDocumentConflictException>(act);
        Assert.IsType<BuyerDocumentUniqueViolationException>(exception.InnerException);
    }

    [Fact]
    public async Task BuyerService_TranslatesConcurrencyConflict_ToBusinessConflict()
    {
        // Arrange
        FakeBuyerRepository repository = new()
        {
            ThrowConcurrencyConflictOnSave = true,
        };
        Buyer existing = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-CONCURRENT",
        };
        repository.Buyers.Add(existing);
        BuyerService service = new(repository);
        BuyerRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-CONCURRENT",
            Email: null,
            Phone: null);

        // Act
        Func<Task> act = () =>
            service.UpdateAsync(existing.Id, request, CancellationToken.None);

        // Assert
        BuyerConcurrencyConflictException exception =
            await Assert.ThrowsAsync<BuyerConcurrencyConflictException>(act);
        Assert.IsType<BuyerUpdateConflictException>(exception.InnerException);
    }

    private sealed class FakeBuyerRepository : IBuyerRepository
    {
        public List<Buyer> Added { get; } = [];

        public List<Buyer> Buyers { get; } = [];

        public List<Buyer> Removed { get; } = [];

        public List<string> ExistingDocumentNumbers { get; } = [];

        public bool ThrowDocumentUniqueViolationOnSave { get; init; }

        public bool ThrowConcurrencyConflictOnSave { get; init; }

        public int SaveChangesCount { get; private set; }

        public Task<Buyer?> FindByIdAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Buyers.SingleOrDefault(buyer => buyer.Id == buyerId));

        public Task<Buyer?> FindByIdForReadAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Buyers.SingleOrDefault(buyer => buyer.Id == buyerId));

        public Task<List<Buyer>> GetPageAsync(
            string? search,
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult(Buyers.Skip(skip).Take(take).ToList());

        public Task<int> CountAsync(string? search, CancellationToken cancellationToken) =>
            Task.FromResult(Buyers.Count);

        public Task<bool> ExistsByDocumentAsync(
            string documentNumber,
            Guid? excludeBuyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                ExistingDocumentNumbers.Any(existing =>
                    string.Equals(existing, documentNumber, StringComparison.OrdinalIgnoreCase)));

        public Task AddAsync(Buyer buyer, CancellationToken cancellationToken)
        {
            Added.Add(buyer);
            Buyers.Add(buyer);
            return Task.CompletedTask;
        }

        public void Remove(Buyer buyer)
        {
            Removed.Add(buyer);
            _ = Buyers.Remove(buyer);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            if (ThrowDocumentUniqueViolationOnSave)
            {
                throw new BuyerDocumentUniqueViolationException("Documento duplicado.");
            }

            if (ThrowConcurrencyConflictOnSave)
            {
                throw new BuyerUpdateConflictException("Conflicto de actualización.");
            }

            return Task.CompletedTask;
        }
    }
}
