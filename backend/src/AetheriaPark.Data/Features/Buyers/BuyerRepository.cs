using System.Diagnostics.CodeAnalysis;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AetheriaPark.Data.Features.Buyers;

public sealed class BuyerRepository(AetheriaParkDbContext dbContext) : IBuyerRepository
{
    public Task<Buyer?> FindByIdAsync(Guid buyerId, CancellationToken cancellationToken) =>
        dbContext.Buyers.SingleOrDefaultAsync(
            buyer => buyer.Id == buyerId,
            cancellationToken);

    public Task<Buyer?> FindByIdForReadAsync(
        Guid buyerId,
        CancellationToken cancellationToken) =>
        dbContext.Buyers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                buyer => buyer.Id == buyerId,
                cancellationToken);

    public Task<List<Buyer>> GetPageAsync(
        string? search,
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        BuildSearchQuery(search)
            .OrderBy(buyer => buyer.LastName)
            .ThenBy(buyer => buyer.FirstName)
            .ThenBy(buyer => buyer.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(string? search, CancellationToken cancellationToken) =>
        BuildSearchQuery(search).CountAsync(cancellationToken);

    private IQueryable<Buyer> BuildSearchQuery(string? search)
    {
        IQueryable<Buyer> query = dbContext.Buyers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{EscapeLikePattern(search.Trim())}%";
            query = query.Where(buyer =>
                EF.Functions.ILike(buyer.FirstName, pattern, "\\")
                || EF.Functions.ILike(buyer.LastName, pattern, "\\")
                || EF.Functions.ILike(buyer.FirstName + " " + buyer.LastName, pattern, "\\")
                || EF.Functions.ILike(buyer.DocumentNumber, pattern, "\\")
                || (buyer.Email != null && EF.Functions.ILike(buyer.Email, pattern, "\\"))
                || (buyer.Phone != null && EF.Functions.ILike(buyer.Phone, pattern, "\\")));
        }

        return query;
    }

    [SuppressMessage(
        "Globalization",
        "CA1304:Specify CultureInfo",
        Justification = "The expression is translated to PostgreSQL LOWER(document_number).")]
    [SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "The document-number index is defined on LOWER(document_number).")]
    [SuppressMessage(
        "Globalization",
        "CA1311:Specify a culture",
        Justification = "The expression is translated to PostgreSQL LOWER(document_number).")]
    [SuppressMessage(
        "Performance",
        "CA1862:Use StringComparison",
        Justification = "The comparison executes in PostgreSQL through LOWER(document_number).")]
    public Task<bool> ExistsByDocumentAsync(
        string documentNumber,
        Guid? excludeBuyerId,
        CancellationToken cancellationToken)
    {
        string normalizedDocument = documentNumber.ToLowerInvariant();
        return dbContext.Buyers.AnyAsync(
            buyer => buyer.DocumentNumber.ToLower() == normalizedDocument
                && (excludeBuyerId == null || buyer.Id != excludeBuyerId),
            cancellationToken);
    }

    public Task AddAsync(Buyer buyer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = dbContext.Buyers.Add(buyer);
        return Task.CompletedTask;
    }

    public void Remove(Buyer buyer) => _ = dbContext.Buyers.Remove(buyer);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new BuyerUpdateConflictException(
                "The buyer was modified by another user.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_buyers_document_active",
            })
        {
            throw new BuyerDocumentUniqueViolationException(
                "A buyer with the same document number already exists.",
                exception);
        }
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
