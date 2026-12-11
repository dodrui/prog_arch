using Microsoft.EntityFrameworkCore;

namespace HotdogSales.Infrastructure;

public sealed class SalesDbContext(DbContextOptions<SalesDbContext> options) : DbContext(options)
{
    public DbSet<EmployeeRow> Employees => Set<EmployeeRow>();
    public DbSet<KioskRow> Kiosks => Set<KioskRow>();
    public DbSet<OperatorKioskRow> OperatorKiosks => Set<OperatorKioskRow>();
    public DbSet<CatalogVersionRow> CatalogVersions => Set<CatalogVersionRow>();
    public DbSet<ProductRow> Products => Set<ProductRow>();
    public DbSet<ProductPriceRow> ProductPrices => Set<ProductPriceRow>();
    public DbSet<DiscountRuleRow> DiscountRules => Set<DiscountRuleRow>();
    public DbSet<DiscountProductRow> DiscountProducts => Set<DiscountProductRow>();
    public DbSet<SaleRow> Sales => Set<SaleRow>();
    public DbSet<SaleLineRow> SaleLines => Set<SaleLineRow>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<EmployeeRow>(e =>
        {
            e.ToTable("Employees"); e.HasKey(x => x.Id);
            e.Property(x => x.Login).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Login).IsUnique();
            e.Property(x => x.PasswordHash).HasMaxLength(300).IsRequired();
            e.Property(x => x.Role).HasMaxLength(30).IsRequired();
        });
        m.Entity<KioskRow>(e => { e.ToTable("Kiosks"); e.HasKey(x => x.Id); e.Property(x => x.Name).HasMaxLength(100).IsRequired(); });
        m.Entity<OperatorKioskRow>(e =>
        {
            e.ToTable("OperatorKiosks"); e.HasKey(x => new { x.EmployeeId, x.KioskId });
            e.HasOne<EmployeeRow>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<KioskRow>().WithMany().HasForeignKey(x => x.KioskId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<CatalogVersionRow>(e => { e.ToTable("CatalogVersions"); e.HasKey(x => x.Id); });
        m.Entity<ProductRow>(e => { e.ToTable("Products"); e.HasKey(x => x.Id); e.Property(x => x.Name).HasMaxLength(100).IsRequired(); });
        m.Entity<ProductPriceRow>(e =>
        {
            e.ToTable("ProductPrices", t => t.HasCheckConstraint("CK_ProductPrices_Price", "\"Price\" >= 0"));
            e.HasKey(x => new { x.CatalogVersionId, x.ProductId });
            e.Property(x => x.Price).HasPrecision(18, 2);
            e.HasOne<CatalogVersionRow>().WithMany().HasForeignKey(x => x.CatalogVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ProductRow>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<DiscountRuleRow>(e =>
        {
            e.ToTable("DiscountRules", t =>
            {
                t.HasCheckConstraint("CK_DiscountRules_Percent", "\"Percent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_DiscountRules_Period", "\"StartsAt\" < \"EndsAt\"");
            });
            e.HasKey(x => x.Id); e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Percent).HasPrecision(5, 2);
            e.HasOne<CatalogVersionRow>().WithMany().HasForeignKey(x => x.CatalogVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Products).WithOne().HasForeignKey(x => x.DiscountRuleId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<DiscountProductRow>(e =>
        {
            e.ToTable("DiscountProducts"); e.HasKey(x => new { x.DiscountRuleId, x.ProductId });
            e.HasOne<ProductRow>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SaleRow>(e =>
        {
            e.ToTable("Sales", t =>
            {
                t.HasCheckConstraint("CK_Sales_Coordinates", "\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180");
                t.HasCheckConstraint("CK_Sales_Amounts", "\"Subtotal\" >= 0 AND \"DiscountAmount\" BETWEEN 0 AND \"Subtotal\" AND \"Total\" = \"Subtotal\" - \"DiscountAmount\"");
            });
            e.HasKey(x => x.Id).HasName("PK_Sales");
            e.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.Zone).HasMaxLength(100).IsRequired();
            e.Property(x => x.Latitude).HasPrecision(12, 8); e.Property(x => x.Longitude).HasPrecision(12, 8);
            e.Property(x => x.Subtotal).HasPrecision(18, 2); e.Property(x => x.DiscountAmount).HasPrecision(18, 2); e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => new { x.KioskId, x.OccurredAt });
            e.HasOne<EmployeeRow>().WithMany().HasForeignKey(x => x.OperatorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<KioskRow>().WithMany().HasForeignKey(x => x.KioskId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CatalogVersionRow>().WithMany().HasForeignKey(x => x.CatalogVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<SaleLineRow>(e =>
        {
            e.ToTable("SaleLines", t =>
            {
                t.HasCheckConstraint("CK_SaleLines_Quantity", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_SaleLines_Percent", "\"DiscountPercent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_SaleLines_Amounts", "\"UnitPrice\" >= 0 AND \"Subtotal\" = \"UnitPrice\" * \"Quantity\" AND \"DiscountAmount\" BETWEEN 0 AND \"Subtotal\" AND \"Total\" = \"Subtotal\" - \"DiscountAmount\"");
            });
            e.HasKey(x => new { x.SaleId, x.ProductId });
            e.Property(x => x.UnitPrice).HasPrecision(18, 2); e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            e.Property(x => x.Subtotal).HasPrecision(18, 2); e.Property(x => x.DiscountAmount).HasPrecision(18, 2); e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasOne<ProductRow>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        foreach (var property in m.Model.GetEntityTypes().SelectMany(x => x.GetProperties()).Where(x => x.ClrType == typeof(decimal)))
            property.SetColumnType($"numeric({property.GetPrecision() ?? 18},{property.GetScale() ?? 2})");
    }
}
