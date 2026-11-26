using Garmetix.Api.Database;
using Garmetix.Core.Models.Inventory;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Garmetix.Api.Tests.Infrastructure;

public sealed class SharedInvoiceItemSchemaTests
{
    private const string BrokenConstraint = "FK_InvoiceItems_SalesInvoices_InvoiceId";

    [Theory]
    [InlineData(typeof(InvoiceItem))]
    [InlineData(typeof(PurchaseInvoiceItem))]
    public void InvoiceIdHasNoForeignKeyBecauseSaleAndPurchaseLinesShareTheTable(Type itemType)
    {
        using var db = CreateOfflineDbContext();
        var entity = db.Model.FindEntityType(itemType)!;

        var foreignKeys = entity.GetForeignKeys()
            .Where(key => key.Properties.Any(property => property.Name == nameof(InvoiceItem.InvoiceId)));

        Assert.Empty(foreignKeys);
    }

    [Fact]
    public void FreshBaselineScriptKeepsTheInvoiceIdIndexWithoutAnInvoiceForeignKey()
    {
        using var db = CreateOfflineDbContext();

        var script = db.Database.GenerateCreateScript();

        Assert.DoesNotContain(BrokenConstraint, script);
        Assert.DoesNotContain("FK_InvoiceItems_PurchaseInvoices", script);
        Assert.Contains("\"IX_InvoiceItems_InvoiceId\"", script);
        Assert.Contains("FK_InvoiceItems_Products_ProductId", script);
    }

    [PostgresFact]
    public async Task SchemaRepairDropsTheOldForeignKeyAndCanRunAgain()
    {
        await using var db = new GarmetixDbContext(new DbContextOptionsBuilder<GarmetixDbContext>()
            .UseNpgsql(PostgresTestDatabase.ConnectionString)
            .Options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        // Recreate the old constraint inside a transaction that is never committed. NOT VALID skips
        // checking existing rows, so this also works when the database already holds purchase lines.
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "InvoiceItems" DROP CONSTRAINT IF EXISTS "FK_InvoiceItems_SalesInvoices_InvoiceId";
            ALTER TABLE "InvoiceItems" ADD CONSTRAINT "FK_InvoiceItems_SalesInvoices_InvoiceId"
                FOREIGN KEY ("InvoiceId") REFERENCES "SalesInvoices" ("Id") ON DELETE CASCADE NOT VALID;
            """);
        Assert.Equal(1, await CountBrokenConstraintsAsync(db));

        await DatabaseSchemaRepairService.RepairSharedInvoiceItemForeignKeyAsync(db, NullLogger.Instance);
        await DatabaseSchemaRepairService.RepairSharedInvoiceItemForeignKeyAsync(db, NullLogger.Instance);

        Assert.Equal(0, await CountBrokenConstraintsAsync(db));
    }

    private static Task<int> CountBrokenConstraintsAsync(GarmetixDbContext db)
        => db.Database
            .SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM pg_constraint WHERE conname = '{BrokenConstraint}'")
            .SingleAsync();

    // Building the model and its create script never opens a connection.
    private static GarmetixDbContext CreateOfflineDbContext()
        => new(new DbContextOptionsBuilder<GarmetixDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=offline;Username=offline")
            .Options);
}
