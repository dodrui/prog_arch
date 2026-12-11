using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HotdogSales.Infrastructure;

public static class DemoData
{
    public static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");
    public const string Password = "lab3-demo";

    public static async Task SeedAsync(SalesDbContext db)
    {
        if (await db.Employees.AnyAsync()) return;
        var hasher = new PasswordHasher<EmployeeRow>();
        foreach (var (n, login, role) in new[] { (1, "operator", "Operator"), (2, "operator2", "Operator"), (3, "supply", "Supply") })
        {
            var employee = new EmployeeRow { Id = Id(n), Login = login, Role = role };
            employee.PasswordHash = hasher.HashPassword(employee, Password);
            db.Employees.Add(employee);
        }
        db.Kiosks.AddRange(new KioskRow { Id = Id(11), Name = "Киоск в центре" },
            new KioskRow { Id = Id(12), Name = "Киоск у парка" });
        db.OperatorKiosks.AddRange(new OperatorKioskRow { EmployeeId = Id(1), KioskId = Id(11) },
            new OperatorKioskRow { EmployeeId = Id(2), KioskId = Id(11) },
            new OperatorKioskRow { EmployeeId = Id(2), KioskId = Id(12) });
        db.Products.AddRange(new ProductRow { Id = Id(21), Name = "Хот-дог" }, new ProductRow { Id = Id(22), Name = "Чай" });
        db.CatalogVersions.AddRange(new CatalogVersionRow { Id = Id(101), PublishedAt = At(1) },
            new CatalogVersionRow { Id = Id(102), PublishedAt = At(10) });
        foreach (var (version, hotdog, tea) in new[] { (101, 150m, 50m), (102, 180m, 60m) })
        {
            db.ProductPrices.AddRange(new ProductPriceRow { CatalogVersionId = Id(version), ProductId = Id(21), Price = hotdog },
                new ProductPriceRow { CatalogVersionId = Id(version), ProductId = Id(22), Price = tea });
        }
        db.DiscountRules.AddRange(Rule(201, 101, 10m), Rule(202, 101, 20m), Rule(203, 102, 20m));
        await db.SaveChangesAsync();
    }

    private static DateTimeOffset At(int day) => new(2026, 12, day, 0, 0, 0, TimeSpan.Zero);
    private static DiscountRuleRow Rule(int id, int version, decimal percent) => new()
    {
        Id = Id(id), CatalogVersionId = Id(version), Name = $"Скидка {percent}%", Percent = percent,
        StartsAt = At(1), EndsAt = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
        Products = [new() { DiscountRuleId = Id(id), ProductId = Id(21) }]
    };
}
