using HotdogSales.Application;
using HotdogSales.Domain;
using Microsoft.EntityFrameworkCore;

namespace HotdogSales.Infrastructure;

public sealed class SaleRepository(SalesDbContext db) : ISaleRepository
{
    public async Task<StoredSale?> FindAsync(Guid operationId, CancellationToken ct)
    {
        var row = await db.Sales.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == operationId, ct);
        return row is null ? null : ToStored(row);
    }

    public async Task<RegistrationResultWithHash> InsertIfAbsentAsync(StoredSale sale, CancellationToken ct)
    {
        db.Sales.Add(ToRow(sale));
        try
        {
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            return new(sale, true);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var existing = await FindAsync(sale.Receipt.Id, ct);
            if (existing is null) throw;
            return new(existing, false);
        }
    }

    private static SaleRow ToRow(StoredSale stored)
    {
        var s = stored.Receipt;
        return new()
        {
            Id = s.Id, OperatorId = s.OperatorId, KioskId = s.KioskId, CatalogVersionId = s.CatalogVersionId,
            OccurredAt = s.OccurredAt, Zone = s.Zone, Latitude = s.Latitude, Longitude = s.Longitude,
            Subtotal = s.Subtotal, DiscountAmount = s.DiscountAmount, Total = s.Total, RequestHash = stored.RequestHash,
            Lines = s.Lines.Select(x => new SaleLineRow { SaleId = s.Id, ProductId = x.ProductId, Quantity = x.Quantity,
                UnitPrice = x.UnitPrice, DiscountPercent = x.DiscountPercent, Subtotal = x.Subtotal,
                DiscountAmount = x.DiscountAmount, Total = x.Total }).ToList()
        };
    }

    private static StoredSale ToStored(SaleRow s) => new(new(s.Id, s.OperatorId, s.KioskId, s.CatalogVersionId,
        s.OccurredAt, s.Zone, s.Latitude, s.Longitude, s.Subtotal, s.DiscountAmount, s.Total,
        s.Lines.OrderBy(x => x.ProductId).Select(x => new PricedLine(x.ProductId, x.Quantity, x.UnitPrice,
            x.DiscountPercent, x.Subtotal, x.DiscountAmount, x.Total)).ToArray()), s.RequestHash);
}
