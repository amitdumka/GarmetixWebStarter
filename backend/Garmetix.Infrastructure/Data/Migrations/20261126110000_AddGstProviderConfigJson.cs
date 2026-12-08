using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Garmetix.Infrastructure.Data.Migrations
{
    // The attributes sit here because this migration has no Designer file; EF skips a migration without them.
    [DbContext(typeof(GarmetixDbContext))]
    [Migration("20261126110000_AddGstProviderConfigJson")]
    public partial class AddGstProviderConfigJson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Guarded both ways: the startup schema repair adds this column too and may have run first, and on a
            // brand-new database the table itself is only created by that repair, after the migrations have run.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF to_regclass('"GstApiProviders"') IS NOT NULL THEN
                        ALTER TABLE "GstApiProviders" ADD COLUMN IF NOT EXISTS "ConfigJson" text NULL;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF to_regclass('"GstApiProviders"') IS NOT NULL THEN
                        ALTER TABLE "GstApiProviders" DROP COLUMN IF EXISTS "ConfigJson";
                    END IF;
                END $$;
                """);
        }
    }
}
