using System.Security.Cryptography;
using System.Text.Json;
using System.Globalization;
using HotdogSales.Domain;

namespace HotdogSales.Application;

public sealed class SalesService(ICatalogReader catalogs, ISaleRepository sales, SaleCalculator calculator)
{
    public async Task<RegistrationResult> RegisterAsync(RegisterSaleCommand command, Guid operatorId, CancellationToken ct)
    {
        command.Validate();
        var hash = Fingerprint(command, operatorId);
        var existing = await sales.FindAsync(command.OperationId, ct);
        if (existing is not null)
            return Replay(existing, hash);

        var catalog = await catalogs.ReadAsync(command.CatalogVersionId, ct)
            ?? throw new SaleValidationException("Версия каталога не найдена. Синхронизируйте каталог.");
        var receipt = calculator.Calculate(command, operatorId, catalog);
        var saved = await sales.InsertIfAbsentAsync(new(receipt, hash), ct);
        return saved.IsNew ? new(saved.Sale.Receipt, true) : Replay(saved.Sale, hash);
    }

    private static RegistrationResult Replay(StoredSale stored, string hash)
    {
        if (stored.RequestHash != hash)
            throw new IdempotencyConflictException();
        return new(stored.Receipt, false);
    }

    private static string Fingerprint(RegisterSaleCommand c, Guid operatorId)
    {
        var normalized = new
        {
            operatorId, c.KioskId, c.CatalogVersionId,
            OccurredAt = c.OccurredAt.ToUniversalTime(), Zone = c.Zone.Trim(),
            Latitude = Number(c.Latitude), Longitude = Number(c.Longitude),
            Items = c.Items.OrderBy(x => x.ProductId).ToArray(),
            ExpectedSubtotal = Number(c.ExpectedSubtotal), ExpectedDiscount = Number(c.ExpectedDiscount), ExpectedTotal = Number(c.ExpectedTotal)
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(normalized)));
    }

    private static string Number(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);
}
