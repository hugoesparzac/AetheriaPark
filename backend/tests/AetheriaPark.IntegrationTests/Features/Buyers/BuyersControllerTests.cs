using AetheriaPark.API.Features.Buyers;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Data.Features.Buyers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.IntegrationTests.Features.Buyers;

public sealed class BuyersControllerTests
{
    [Fact]
    public async Task BuyersController_MapsCreateConcurrencyConflict_To409()
    {
        // Arrange
        BuyerService service = new(new ConcurrencyConflictBuyerRepository());
        BuyersController controller = new(service, new BuyerRequestValidator());
        BuyerRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "BUY-CONCURRENT",
            Email: "ada@example.com",
            Phone: null);

        // Act
        ActionResult<BuyerResponse> result = await controller.CreateBuyer(
            request,
            CancellationToken.None);

        // Assert
        ConflictObjectResult conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        ProblemDetails problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("Conflicto de actualización", problem.Title);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    private sealed class ConcurrencyConflictBuyerRepository : IBuyerRepository
    {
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
            Task.FromResult(false);

        public Task AddAsync(Buyer buyer, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public void Remove(Buyer buyer)
        {
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            throw new BuyerUpdateConflictException("Conflicto de actualización.");
    }
}
