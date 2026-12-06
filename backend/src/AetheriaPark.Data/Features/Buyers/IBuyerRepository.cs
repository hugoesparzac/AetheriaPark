namespace AetheriaPark.Data.Features.Buyers;

public interface IBuyerRepository
{
    Task<Buyer?> FindByIdAsync(Guid buyerId, CancellationToken cancellationToken);

    Task<Buyer?> FindByIdForReadAsync(Guid buyerId, CancellationToken cancellationToken);

    Task<List<Buyer>> GetPageAsync(
        string? search,
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<int> CountAsync(string? search, CancellationToken cancellationToken);

    Task<bool> ExistsByDocumentAsync(
        string documentNumber,
        Guid? excludeBuyerId,
        CancellationToken cancellationToken);

    Task AddAsync(Buyer buyer, CancellationToken cancellationToken);

    void Remove(Buyer buyer);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
