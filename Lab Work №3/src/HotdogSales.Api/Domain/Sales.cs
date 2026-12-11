namespace HotdogSales.Domain;

public sealed record SaleItem(Guid ProductId, int Quantity);
public sealed record RegisterSaleCommand(
    Guid OperationId, Guid KioskId, Guid CatalogVersionId, DateTimeOffset OccurredAt,
    string Zone, decimal Latitude, decimal Longitude, IReadOnlyList<SaleItem> Items,
    decimal ExpectedSubtotal, decimal ExpectedDiscount, decimal ExpectedTotal)
{
    public void Validate()
    {
        if (OperationId == Guid.Empty || KioskId == Guid.Empty || CatalogVersionId == Guid.Empty)
            throw new SaleValidationException("ID операции, киоска и версии каталога обязательны.");
        if (OccurredAt == default || string.IsNullOrWhiteSpace(Zone) || Zone.Length > 100)
            throw new SaleValidationException("Укажите время продажи и зону длиной до 100 символов.");
        if (Latitude is < -90 or > 90 || Longitude is < -180 or > 180)
            throw new SaleValidationException("Недопустимые координаты киоска.");
        if (decimal.Round(Latitude, 8) != Latitude || decimal.Round(Longitude, 8) != Longitude)
            throw new SaleValidationException("Координаты должны содержать не более 8 знаков после точки.");
        if (Items is null || Items.Count == 0 || Items.Any(x => x is null || x.ProductId == Guid.Empty || x.Quantity <= 0))
            throw new SaleValidationException("Нужен хотя бы один товар с положительным количеством.");
        if (Items.Select(x => x.ProductId).Distinct().Count() != Items.Count)
            throw new SaleValidationException("Объедините повторяющиеся товары в одну строку.");
    }
}

public sealed record DiscountRule(decimal Percent, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    IReadOnlySet<Guid> ProductIds);
public sealed record CatalogSnapshot(Guid Id, IReadOnlyDictionary<Guid, decimal> Prices,
    IReadOnlyList<DiscountRule> Rules);
public sealed record PricedLine(Guid ProductId, int Quantity, decimal UnitPrice, decimal DiscountPercent,
    decimal Subtotal, decimal DiscountAmount, decimal Total);
public sealed record SaleReceipt(Guid Id, Guid OperatorId, Guid KioskId, Guid CatalogVersionId,
    DateTimeOffset OccurredAt, string Zone, decimal Latitude, decimal Longitude,
    decimal Subtotal, decimal DiscountAmount, decimal Total, IReadOnlyList<PricedLine> Lines);
public sealed record StoredSale(SaleReceipt Receipt, string RequestHash);
public sealed record RegistrationResult(SaleReceipt Receipt, bool IsNew);

public sealed class SaleValidationException(string message) : Exception(message);
public sealed class IdempotencyConflictException() : Exception("Этот ID операции уже использован для другой продажи.");

public static class Money
{
    public static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}

public interface IDiscountPolicy
{
    decimal GetPercent(Guid productId, DateTimeOffset occurredAt, IReadOnlyList<DiscountRule> rules);
}

public sealed class LargestPercentageDiscountPolicy : IDiscountPolicy
{
    public decimal GetPercent(Guid productId, DateTimeOffset occurredAt, IReadOnlyList<DiscountRule> rules) =>
        rules.Where(r => r.ProductIds.Contains(productId) && r.StartsAt <= occurredAt && occurredAt < r.EndsAt)
            .Select(r => r.Percent).DefaultIfEmpty(0m).Max();
}

public sealed class SaleCalculator(IDiscountPolicy discounts)
{
    public SaleReceipt Calculate(RegisterSaleCommand command, Guid operatorId, CatalogSnapshot catalog)
    {
        command.Validate();
        var lines = new List<PricedLine>();
        foreach (var item in command.Items.OrderBy(x => x.ProductId))
        {
            if (!catalog.Prices.TryGetValue(item.ProductId, out var price))
                throw new SaleValidationException("Товар отсутствует в указанной версии каталога.");
            var percent = discounts.GetPercent(item.ProductId, command.OccurredAt, catalog.Rules);
            if (percent is < 0 or > 100)
                throw new SaleValidationException("Процент скидки должен быть от 0 до 100.");
            var subtotal = Money.Round(price * item.Quantity);
            var discount = Money.Round(subtotal * percent / 100m);
            lines.Add(new(item.ProductId, item.Quantity, price, percent, subtotal, discount, subtotal - discount));
        }
        var totalBefore = lines.Sum(x => x.Subtotal);
        var totalDiscount = lines.Sum(x => x.DiscountAmount);
        var total = totalBefore - totalDiscount;
        if (totalBefore > 9999999999999999.99m)
            throw new SaleValidationException("Сумма превышает допустимую точность хранения.");
        if (command.ExpectedSubtotal != totalBefore || command.ExpectedDiscount != totalDiscount || command.ExpectedTotal != total)
            throw new SaleValidationException("Суммы клиента не совпадают с расчётом по версии каталога.");
        var utc = command.OccurredAt.ToUniversalTime();
        utc = utc.AddTicks(-(utc.Ticks % 10));
        return new(command.OperationId, operatorId, command.KioskId, command.CatalogVersionId,
            utc, command.Zone.Trim(), command.Latitude, command.Longitude,
            totalBefore, totalDiscount, total, lines);
    }
}
