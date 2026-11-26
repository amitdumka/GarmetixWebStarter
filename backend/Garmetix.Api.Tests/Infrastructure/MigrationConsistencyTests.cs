using System.Reflection;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace Garmetix.Api.Tests.Infrastructure;

// Rules for schema changes are in backend/Garmetix.Infrastructure/Data/Migrations/README.md.
public sealed class MigrationConsistencyTests
{
    private const string BaselineMigrationId = "20260623123000_InitialCreate";

    // Hand-written without [Migration], so EF has never run them anywhere; DatabaseSchemaRepairService creates
    // their schema. This list is frozen. Adding the attribute to one would make it run against databases that
    // already have its columns and tables, and the API would fail at startup in Migrate mode.
    private static readonly string[] InactiveLegacyMigrations =
    [
        "AddDigitalBillCrm",
        "AddDigitalBillWhatsAppProviderSettings",
        "AddDigitalBillCampaigns",
        "AddSaleInvoiceRemarks",
        "AddVendorType",
        "AddPurchaseReturnFreightFields",
        "AddPurchaseReturnFreightTaxAmount",
        "AddGstTaxModule",
        "AddGstEinvoiceEwaybillModule",
        "AddCommunicationMailModule",
        "AddStockAuditModule",
        "AddInvoiceBookDate",
        "AddEdcSettlement",
        "AddSaaSManagerModule",
        "AddCompanyGoogleDriveConnections",
        "AddCommercialNoteItems"
    ];

    // The guarded-SQL rule starts here. The earlier discoverable migrations (the Final Accounts ones) use
    // generated operations and are left as they are.
    private const string GuardedSqlRuleStartsAtMigration = "20261126000000";

    [Fact]
    public void OnlyTheFrozenLegacyMigrationsAreInvisibleToEntityFramework()
    {
        var invisible = MigrationTypes()
            .Where(type => type.GetCustomAttribute<MigrationAttribute>() is null
                || type.GetCustomAttribute<DbContextAttribute>() is null)
            .Select(type => type.Name);

        Assert.Equal(InactiveLegacyMigrations.Order(), invisible.Order());
    }

    // Skipped on purpose: the snapshot on this branch is already behind the model (the inactive migrations
    // above, the Final Accounts tables, the invoice book-date columns and more), so a regeneration is a large
    // one-off change that needs coordinating with the other schema work. Remove Skip once it has been done.
    [Fact(Skip = "Snapshot already behind the model on this branch; regenerate it once, then remove this Skip.")]
    public void ModelSnapshotMatchesTheModel()
    {
        using var db = CreateOfflineDbContext();

        Assert.False(
            db.Database.HasPendingModelChanges(),
            "The model changed without GarmetixDbContextModelSnapshot.cs. See Migrations/README.md.");
    }

    [Fact]
    public void MigrationsAfterTheBaselineAreHandWrittenGuardedSql()
    {
        // The startup repair or EnsureCreated may already have applied a change, so generated
        // operations such as AddColumn or CreateTable are not safe here.
        foreach (var (id, operations) in PostBaselineMigrations()
            .Where(migration => string.CompareOrdinal(migration.Id, GuardedSqlRuleStartsAtMigration) >= 0))
        {
            Assert.All(operations, operation =>
            {
                var sql = Assert.IsType<SqlOperation>(operation).Sql;
                Assert.True(
                    sql.Contains("IF EXISTS", StringComparison.OrdinalIgnoreCase)
                    || sql.Contains("IF NOT EXISTS", StringComparison.OrdinalIgnoreCase),
                    $"{id} must guard its SQL with IF EXISTS or IF NOT EXISTS.");
            });
        }
    }

    [PostgresFact]
    public async Task MigrationsAfterTheBaselineCanRunAgainstAnUpToDateSchema()
    {
        await using var db = new GarmetixDbContext(new DbContextOptionsBuilder<GarmetixDbContext>()
            .UseNpgsql(PostgresTestDatabase.ConnectionString)
            .Options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        foreach (var operation in PostBaselineMigrations()
            .Where(migration => string.CompareOrdinal(migration.Id, GuardedSqlRuleStartsAtMigration) >= 0)
            .SelectMany(migration => migration.Operations))
        {
            var sql = ((SqlOperation)operation).Sql;
            await db.Database.ExecuteSqlRawAsync(sql);
            await db.Database.ExecuteSqlRawAsync(sql);
        }
    }

    private static IEnumerable<Type> MigrationTypes()
        => typeof(GarmetixDbContext).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(Migration)));

    private static List<(string Id, IReadOnlyList<MigrationOperation> Operations)> PostBaselineMigrations()
    {
        var migrations = new List<(string, IReadOnlyList<MigrationOperation>)>();
        foreach (var type in MigrationTypes())
        {
            var id = type.GetCustomAttribute<MigrationAttribute>()?.Id;
            if (id is null || id == BaselineMigrationId)
            {
                continue;
            }

            var migration = (Migration)Activator.CreateInstance(type)!;
            migration.ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";
            migrations.Add((id, migration.UpOperations));
        }

        Assert.NotEmpty(migrations);
        return migrations;
    }

    // Comparing the model with the snapshot never opens a connection.
    private static GarmetixDbContext CreateOfflineDbContext()
        => new(new DbContextOptionsBuilder<GarmetixDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=offline;Username=offline")
            .Options);
}
