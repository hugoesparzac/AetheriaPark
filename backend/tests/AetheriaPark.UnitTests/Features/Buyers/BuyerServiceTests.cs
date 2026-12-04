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

    private sealed class FakeBuyerRepository : IBuyerRepository
    {
        public List<Buyer> Added { get; } = [];

        public List<string> ExistingDocumentNumbers { get; } = [];

        public int SaveChangesCount { get; private set; }

        public Task<Buyer?> FindByIdAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Buyer?>(null);

        public Task<Buyer?> FindByIdForReadAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Buyer?>(null);

        public Task<List<Buyer>> GetAllAsync(
            string? search,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<Buyer>>([]);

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
            return Task.CompletedTask;
        }

        public void Remove(Buyer buyer)
        {
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            return Task.CompletedTask;
        }
    }
}
