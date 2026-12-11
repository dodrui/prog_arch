using HotdogSales.Application;
using HotdogSales.Domain;
using Microsoft.EntityFrameworkCore;

namespace HotdogSales.Infrastructure;

public sealed class CatalogReader(SalesDbContext db) : ICatalogReader
{
    public async Task<CatalogSnapshot?> ReadAsync(Guid versionId, CancellationToken ct)
    {
        if (!await db.CatalogVersions.AnyAsync(x => x.Id == versionId, ct)) return null;
        var prices = await db.ProductPrices.AsNoTracking().Where(x => x.CatalogVersionId == versionId)
            .ToDictionaryAsync(x => x.ProductId, x => x.Price, ct);
        var rules = await db.DiscountRules.AsNoTracking().Include(x => x.Products)
            .Where(x => x.CatalogVersionId == versionId).ToListAsync(ct);
        return new(versionId, prices, rules.Select(x => new DiscountRule(x.Percent, x.StartsAt, x.EndsAt,
            x.Products.Select(p => p.ProductId).ToHashSet())).ToArray());
    }
}
