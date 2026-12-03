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
            // Guarded: the startup schema repair adds this column too, and may have run first.
            migrationBuilder.Sql("""
                ALTER TABLE "GstApiProviders" ADD COLUMN IF NOT EXISTS "ConfigJson" text NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "GstApiProviders" DROP COLUMN IF EXISTS "ConfigJson";
                """);
        }
    }
}
