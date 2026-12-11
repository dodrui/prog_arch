using HotdogSales.Application;
using HotdogSales.Domain;
using HotdogSales.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "HotdogSales.Lab3";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddDbContext<SalesDbContext>((services, options) => options.UseNpgsql(
    services.GetRequiredService<IConfiguration>().GetConnectionString("Database")));
builder.Services.AddScoped<EmployeeRepository>();
builder.Services.AddScoped<IOperatorAssignmentReader>(sp => sp.GetRequiredService<EmployeeRepository>());
builder.Services.AddScoped<IEmployeeLoginReader>(sp => sp.GetRequiredService<EmployeeRepository>());
builder.Services.AddScoped<IOperatorAccess, AccessControl>();
builder.Services.AddScoped<ICatalogReader, CatalogReader>();
builder.Services.AddScoped<ISaleRepository, SaleRepository>();
builder.Services.AddSingleton<IDiscountPolicy, LargestPercentageDiscountPolicy>();
builder.Services.AddSingleton<SaleCalculator>();
builder.Services.AddScoped<SalesService>();

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Demo:Seed"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<SalesDbContext>();
    await db.Database.EnsureCreatedAsync();
    await DemoData.SeedAsync(db);
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.Run();

public partial class Program;
