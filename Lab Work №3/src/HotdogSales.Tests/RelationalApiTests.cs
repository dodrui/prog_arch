using System.Net;
using System.Net.Http.Json;
using HotdogSales.Application;
using HotdogSales.Domain;
using HotdogSales.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace HotdogSales.Tests;

public sealed class AppFactory : WebApplicationFactory<Program>
{
    private readonly string sqliteFile = Path.Combine(Path.GetTempPath(), $"hotdog-lab3-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
        var postgres = Environment.GetEnvironmentVariable("LAB3_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(postgres))
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:Database"] = postgres, ["Demo:Seed"] = "true" }));
            return;
        }
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<SalesDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SalesDbContext>>();
            services.AddDbContext<SalesDbContext>(options => options.UseSqlite($"Data Source={sqliteFile}"));
        });
    }

    public async Task<HttpClient> LoginAsync(string login = "operator")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        var response = await client.PostAsJsonAsync("/api/session", new { login, password = DemoData.Password }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return client;
    }
}

public sealed class RelationalApiTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task FullRequestPersistsSaleAndLines()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        var response = await client.PostAsJsonAsync("/api/sales", command, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<SaleReceipt>(TestContext.Current.CancellationToken);
        Assert.Equal(290m, receipt!.Total);
        Assert.Equal(TimeSpan.Zero, receipt.OccurredAt.Offset);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SalesDbContext>();
        Assert.Equal(1, await db.Sales.CountAsync(x => x.Id == command.OperationId, TestContext.Current.CancellationToken));
        Assert.Equal(2, await db.SaleLines.CountAsync(x => x.SaleId == command.OperationId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConcurrentRepeatedRequestsAreCountedOnce()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => client.PostAsJsonAsync("/api/sales", command, TestContext.Current.CancellationToken)));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created);
        Assert.All(responses, x => Assert.True(x.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, x.StatusCode.ToString()));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SalesDbContext>();
        Assert.Equal(1, await db.Sales.CountAsync(x => x.Id == command.OperationId, TestContext.Current.CancellationToken));
        Assert.Equal(2, await db.SaleLines.CountAsync(x => x.SaleId == command.OperationId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ChangedPayloadReturnsConflict()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/sales", command, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/sales", command with { Zone = "Парк" }, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task AnotherOperatorCannotReadReceiptThroughReplay()
    {
        using var first = await factory.LoginAsync();
        using var second = await factory.LoginAsync("operator2");
        var command = TestData.Command();
        Assert.Equal(HttpStatusCode.Created, (await first.PostAsJsonAsync("/api/sales", command, TestContext.Current.CancellationToken)).StatusCode);
        var response = await second.PostAsJsonAsync("/api/sales", command, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain("operatorId", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnassignedKioskReturnsForbidden()
    {
        using var client = await factory.LoginAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/sales", TestData.Command() with { KioskId = DemoData.Id(12) }, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task SupplierCannotRegisterSale()
    {
        using var client = await factory.LoginAsync("supply");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/sales", TestData.Command(), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task AnonymousRequestReturnsUnauthorized()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/sales", TestData.Command(), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task IncorrectTotalDoesNotSaveAnything()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command() with { ExpectedTotal = 1m };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/sales", command, TestContext.Current.CancellationToken)).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<SalesDbContext>().Sales.AnyAsync(x => x.Id == command.OperationId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OldCatalogVersionRetainsOldPrices()
    {
        using var client = await factory.LoginAsync();
        var old = await client.PostAsJsonAsync("/api/sales", TestData.Command(), TestContext.Current.CancellationToken);
        var current = await client.PostAsJsonAsync("/api/sales", TestData.Command() with { CatalogVersionId = DemoData.Id(102), ExpectedSubtotal = 420m, ExpectedDiscount = 72m, ExpectedTotal = 348m }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, old.StatusCode);
        Assert.Equal(HttpStatusCode.Created, current.StatusCode);
        Assert.Equal(290m, (await old.Content.ReadFromJsonAsync<SaleReceipt>(TestContext.Current.CancellationToken))!.Total);
        Assert.Equal(348m, (await current.Content.ReadFromJsonAsync<SaleReceipt>(TestContext.Current.CancellationToken))!.Total);
    }

    [Fact]
    public async Task DatabaseRepositoryHonorsSameContractAsMemoryRepository()
    {
        using var client = await factory.LoginAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        await RepositoryContract.AssertAsync(scope.ServiceProvider.GetRequiredService<ISaleRepository>());
    }

    [Fact]
    public async Task InvalidLineRollsBackWholeSale()
    {
        using var client = await factory.LoginAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var stored = TestData.Stored();
        stored = stored with { Receipt = stored.Receipt with { Lines = [stored.Receipt.Lines[0], stored.Receipt.Lines[1] with { ProductId = Guid.NewGuid() }] } };
        await Assert.ThrowsAsync<DbUpdateException>(() => scope.ServiceProvider.GetRequiredService<ISaleRepository>().InsertIfAbsentAsync(stored, TestContext.Current.CancellationToken));
        var db = scope.ServiceProvider.GetRequiredService<SalesDbContext>();
        db.ChangeTracker.Clear();
        Assert.False(await db.Sales.AnyAsync(x => x.Id == stored.Receipt.Id, TestContext.Current.CancellationToken));
        Assert.False(await db.SaleLines.AnyAsync(x => x.SaleId == stored.Receipt.Id, TestContext.Current.CancellationToken));
    }
}
