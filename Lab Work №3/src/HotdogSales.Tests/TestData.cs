using System.Collections.Concurrent;
using HotdogSales.Application;
using HotdogSales.Domain;
using HotdogSales.Infrastructure;

namespace HotdogSales.Tests;

internal static class TestData
{
    public static RegisterSaleCommand Command() => new(Guid.NewGuid(), DemoData.Id(11), DemoData.Id(101),
        new(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(5)), "Центр", 58.0105m, 56.2502m,
        [new(DemoData.Id(21), 2), new(DemoData.Id(22), 1)], 350m, 60m, 290m);

    public static CatalogSnapshot Catalog() => new(DemoData.Id(101),
        new Dictionary<Guid, decimal> { [DemoData.Id(21)] = 150m, [DemoData.Id(22)] = 50m },
        [Rule(10m), Rule(20m)]);

    public static DiscountRule Rule(decimal percent) => new(percent,
        new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new HashSet<Guid> { DemoData.Id(21) });

    public static SaleCalculator Calculator() => new(new LargestPercentageDiscountPolicy());
    public static StoredSale Stored() => new(Calculator().Calculate(Command(), DemoData.Id(1), Catalog()), new string('A', 64));
}

internal sealed class MemorySaleRepository : ISaleRepository
{
    private readonly ConcurrentDictionary<Guid, StoredSale> sales = new();
    public Task<StoredSale?> FindAsync(Guid operationId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(sales.GetValueOrDefault(operationId));
    }
    public Task<RegistrationResultWithHash> InsertIfAbsentAsync(StoredSale sale, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var inserted = sales.TryAdd(sale.Receipt.Id, sale);
        return Task.FromResult(new RegistrationResultWithHash(sales[sale.Receipt.Id], inserted));
    }
}

internal sealed class FixedCatalogReader : ICatalogReader
{
    public Task<CatalogSnapshot?> ReadAsync(Guid versionId, CancellationToken ct) => Task.FromResult<CatalogSnapshot?>(TestData.Catalog());
}

internal static class RepositoryContract
{
    public static async Task AssertAsync(ISaleRepository repository)
    {
        var original = TestData.Stored();
        Assert.Null(await repository.FindAsync(original.Receipt.Id, TestContext.Current.CancellationToken));
        var first = await repository.InsertIfAbsentAsync(original, TestContext.Current.CancellationToken);
        var second = await repository.InsertIfAbsentAsync(
            original with { Receipt = original.Receipt with { Zone = "Другая зона" }, RequestHash = new string('B', 64) }, TestContext.Current.CancellationToken);
        Assert.True(first.IsNew);
        Assert.False(second.IsNew);
        Assert.Equal(original.RequestHash, second.Sale.RequestHash);
        Assert.Equal(original.Receipt.Zone, second.Sale.Receipt.Zone);
        Assert.Equal(2, (await repository.FindAsync(original.Receipt.Id, TestContext.Current.CancellationToken))!.Receipt.Lines.Count);
    }
}
