namespace HotdogSales.Infrastructure;

public sealed class EmployeeRow
{
    public Guid Id { get; set; }
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";
}
public sealed class KioskRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class OperatorKioskRow
{
    public Guid EmployeeId { get; set; }
    public Guid KioskId { get; set; }
}
public sealed class CatalogVersionRow
{
    public Guid Id { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
}
public sealed class ProductRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class ProductPriceRow
{
    public Guid CatalogVersionId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Price { get; set; }
}
public sealed class DiscountRuleRow
{
    public Guid Id { get; set; }
    public Guid CatalogVersionId { get; set; }
    public string Name { get; set; } = "";
    public decimal Percent { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public List<DiscountProductRow> Products { get; set; } = [];
}
public sealed class DiscountProductRow
{
    public Guid DiscountRuleId { get; set; }
    public Guid ProductId { get; set; }
}
public sealed class SaleRow
{
    public Guid Id { get; set; }
    public Guid OperatorId { get; set; }
    public Guid KioskId { get; set; }
    public Guid CatalogVersionId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string Zone { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Total { get; set; }
    public string RequestHash { get; set; } = "";
    public List<SaleLineRow> Lines { get; set; } = [];
}
public sealed class SaleLineRow
{
    public Guid SaleId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Total { get; set; }
}
