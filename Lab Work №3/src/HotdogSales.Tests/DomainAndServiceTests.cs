using HotdogSales.Application;
using HotdogSales.Domain;
using HotdogSales.Infrastructure;

namespace HotdogSales.Tests;

public sealed class DomainAndServiceTests
{
    [Fact]
    public void MaximumDiscountIsChosenForEachProduct()
    {
        var sale = TestData.Calculator().Calculate(TestData.Command(), DemoData.Id(1), TestData.Catalog());
        Assert.Equal(350m, sale.Subtotal);
        Assert.Equal(60m, sale.DiscountAmount);
        Assert.Equal(290m, sale.Total);
        Assert.Equal(20m, sale.Lines.Single(x => x.ProductId == DemoData.Id(21)).DiscountPercent);
        Assert.Equal(0m, sale.Lines.Single(x => x.ProductId == DemoData.Id(22)).DiscountPercent);
    }

    [Fact]
    public void DifferentProductsCanHaveDifferentDiscounts()
    {
        var catalog = TestData.Catalog();
        catalog = catalog with { Rules = [.. catalog.Rules, TestData.Rule(50m) with { ProductIds = new HashSet<Guid> { DemoData.Id(22) } }] };
        var command = TestData.Command() with { ExpectedDiscount = 85m, ExpectedTotal = 265m };
        var sale = TestData.Calculator().Calculate(command, DemoData.Id(1), catalog);
        Assert.Equal(265m, sale.Total);
    }

    [Fact]
    public void DiscountEndIsExclusive()
    {
        var command = TestData.Command() with { OccurredAt = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), ExpectedDiscount = 0m, ExpectedTotal = 350m };
        Assert.Equal(350m, TestData.Calculator().Calculate(command, DemoData.Id(1), TestData.Catalog()).Total);
    }

    [Theory]
    [InlineData("0.005", "0.01")]
    [InlineData("1.234", "1.23")]
    [InlineData("1.235", "1.24")]
    public void MoneyIsRoundedToKopecks(string input, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            Money.Round(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveQuantityIsRejected(int quantity) =>
        Assert.Throws<SaleValidationException>(() => TestData.Calculator().Calculate(
            TestData.Command() with { Items = [new(DemoData.Id(21), quantity)] }, DemoData.Id(1), TestData.Catalog()));

    [Fact]
    public void DuplicateProductIsRejected() => Assert.Throws<SaleValidationException>(() =>
        TestData.Calculator().Calculate(TestData.Command() with { Items = [new(DemoData.Id(21), 1), new(DemoData.Id(21), 1)] }, DemoData.Id(1), TestData.Catalog()));

    [Fact]
    public void UnknownProductIsRejected() => Assert.Throws<SaleValidationException>(() =>
        TestData.Calculator().Calculate(TestData.Command() with { Items = [new(Guid.NewGuid(), 1)] }, DemoData.Id(1), TestData.Catalog()));

    [Fact]
    public async Task ReorderedLinesAndDecimalScaleDoNotCreateConflict()
    {
        var service = new SalesService(new FixedCatalogReader(), new MemorySaleRepository(), TestData.Calculator());
        var command = TestData.Command();
        Assert.True((await service.RegisterAsync(command, DemoData.Id(1), TestContext.Current.CancellationToken)).IsNew);
        var replay = await service.RegisterAsync(command with { Items = command.Items.Reverse().ToArray(), ExpectedTotal = 290.00m }, DemoData.Id(1), TestContext.Current.CancellationToken);
        Assert.False(replay.IsNew);
        Assert.Equal(290m, replay.Receipt.Total);
    }

    [Fact]
    public async Task ChangedPayloadWithSameIdIsRejected()
    {
        var service = new SalesService(new FixedCatalogReader(), new MemorySaleRepository(), TestData.Calculator());
        var command = TestData.Command();
        await service.RegisterAsync(command, DemoData.Id(1), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IdempotencyConflictException>(() => service.RegisterAsync(command with { Zone = "Парк" }, DemoData.Id(1), TestContext.Current.CancellationToken));
    }

    [Fact]
    public Task MemoryRepositoryHonorsContract() => RepositoryContract.AssertAsync(new MemorySaleRepository());
}
