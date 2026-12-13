using System.Diagnostics.CodeAnalysis;
using AetheriaPark.Business.Common;
using AetheriaPark.Data.Features.Buyers;

namespace AetheriaPark.Business.Features.Buyers;

public sealed class BuyerService(IBuyerRepository buyerRepository)
{
    public async Task<BuyerResponse> CreateAsync(
        BuyerRequest request,
        CancellationToken cancellationToken)
    {
        string documentNumber = request.DocumentNumber.Trim();
        await EnsureDocumentAvailableAsync(documentNumber, null, cancellationToken);

        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            DocumentNumber = documentNumber,
            Email = NormalizeEmail(request.Email),
            Phone = NormalizePhone(request.Phone),
        };

        await buyerRepository.AddAsync(buyer, cancellationToken);
        await SaveChangesAsync(cancellationToken);

        return ToResponse(buyer);
    }

    public async Task<PagedResult<BuyerResponse>> GetPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        int totalCount = await buyerRepository.CountAsync(search, cancellationToken);
        List<Buyer> buyers = await buyerRepository.GetPageAsync(
            search,
            PageRequest.GetSkip(page, pageSize),
            pageSize,
            cancellationToken);
        var items = buyers.Select(ToResponse).ToList();
        return new PagedResult<BuyerResponse>(items, page, pageSize, totalCount);
    }

    public async Task<BuyerResponse> GetByIdAsync(
        Guid buyerId,
        CancellationToken cancellationToken)
    {
        Buyer buyer = await buyerRepository.FindByIdForReadAsync(buyerId, cancellationToken)
            ?? throw new BuyerNotFoundException("El comprador no existe.");
        return ToResponse(buyer);
    }

    public async Task<BuyerResponse> UpdateAsync(
        Guid buyerId,
        BuyerRequest request,
        CancellationToken cancellationToken)
    {
        Buyer buyer = await buyerRepository.FindByIdAsync(buyerId, cancellationToken)
            ?? throw new BuyerNotFoundException("El comprador no existe.");
        string documentNumber = request.DocumentNumber.Trim();
        await EnsureDocumentAvailableAsync(documentNumber, buyer.Id, cancellationToken);

        buyer.FirstName = request.FirstName.Trim();
        buyer.LastName = request.LastName.Trim();
        buyer.DocumentNumber = documentNumber;
        buyer.Email = NormalizeEmail(request.Email);
        buyer.Phone = NormalizePhone(request.Phone);

        await SaveChangesAsync(cancellationToken);

        return ToResponse(buyer);
    }

    public async Task DeleteAsync(Guid buyerId, CancellationToken cancellationToken)
    {
        Buyer buyer = await buyerRepository.FindByIdAsync(buyerId, cancellationToken)
            ?? throw new BuyerNotFoundException("El comprador no existe.");

        buyerRepository.Remove(buyer);
        await SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureDocumentAvailableAsync(
        string documentNumber,
        Guid? excludeBuyerId,
        CancellationToken cancellationToken)
    {
        bool documentExists = await buyerRepository.ExistsByDocumentAsync(
            documentNumber,
            excludeBuyerId,
            cancellationToken);
        if (documentExists)
        {
            throw new BuyerDocumentConflictException(
                "Ya existe un comprador con ese número de documento.");
        }
    }

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await buyerRepository.SaveChangesAsync(cancellationToken);
        }
        catch (BuyerDocumentUniqueViolationException exception)
        {
            throw new BuyerDocumentConflictException(
                "Ya existe un comprador con ese número de documento.",
                exception);
        }
        catch (BuyerUpdateConflictException exception)
        {
            throw new BuyerConcurrencyConflictException(
                "El comprador fue modificado por otro usuario. Recarga e intenta nuevamente.",
                exception);
        }
    }

    [SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "Email addresses are stored lowercase by project convention.")]
    private static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    private static string? NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    private static BuyerResponse ToResponse(Buyer buyer) =>
        new(
            buyer.Id,
            buyer.FirstName,
            buyer.LastName,
            buyer.DocumentNumber,
            buyer.Email,
            buyer.Phone);
}
