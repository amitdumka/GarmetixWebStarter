# How schema changes reach a database

| Database | What creates its schema |
|---|---|
| Fresh, `Database:SchemaBootstrapMode=FreshBaseline` (production's mode) | `EnsureCreated` from the current model, then the startup repair |
| Fresh, `Migrate` mode (the code default) | `InitialCreate` and later discoverable migrations, then the startup repair |
| Existing, `FreshBaseline` | **Only** the startup repair. `EnsureCreated` does nothing once tables exist, and migrations are not run |
| Existing, `Migrate` mode | Pending discoverable migrations, then the startup repair |

The startup repair is `DatabaseSchemaRepairService.RepairKnownSchemaDriftAsync`. It is required in both modes:
without it, migrations alone leave whole modules (about 30 tables) missing. It logs a warning and lets the API
start if a step fails, so check the log for `schema drift repair check failed`.

Startup migrations run only when `Database:AutoMigrate` is true.

## Making a schema change

1. Change the model.
2. Add an idempotent statement to `DatabaseSchemaRepairService` (`IF NOT EXISTS` / `IF EXISTS`). This is the
   step that reaches existing production databases.
3. Update `GarmetixDbContextModelSnapshot.cs`: run `dotnet ef migrations add <Name>`, keep the regenerated
   snapshot, and either delete both generated migration files or turn the migration into guarded SQL
   (`migrationBuilder.Sql` with `IF EXISTS` / `IF NOT EXISTS`). Do not use `dotnet ef migrations remove`
   after deleting or editing them; it also rewrites the snapshot.
4. A migration without a `.Designer.cs` file needs `[DbContext]` and `[Migration("<id>")]` on the class, or EF
   silently ignores it.

`MigrationConsistencyTests` checks discoverability and the guarded-SQL rule (for migrations from
`20261126000000` on; the nine Final Accounts migrations are discoverable and use generated operations).
Its snapshot check is skipped until the snapshot, which is behind the model, is regenerated once.
With several DbContexts in the project, pass `--context GarmetixDbContext` to `dotnet ef`.

## Inactive migration files

The 16 files listed in `MigrationConsistencyTests` (`20260626172000_AddDigitalBillCrm` to
`20260807120000_AddCommercialNoteItems`, except the Final Accounts ones) have no
`[Migration]` attribute and have never run on any database. They are kept as a record. **Do not add the
attribute**: a database that already has their columns (through the repair or `EnsureCreated`) would fail at
startup with "already exists".
