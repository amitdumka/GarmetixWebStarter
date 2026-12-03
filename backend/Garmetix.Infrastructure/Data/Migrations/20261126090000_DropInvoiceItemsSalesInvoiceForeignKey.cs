using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Garmetix.Infrastructure.Data.Migrations
{
    // The attributes sit here because this migration has no Designer file; EF skips a migration without them.
    [DbContext(typeof(GarmetixDbContext))]
    [Migration("20261126090000_DropInvoiceItemsSalesInvoiceForeignKey")]
    public partial class DropInvoiceItemsSalesInvoiceForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // InvoiceItems is shared by sale and purchase lines (TPH), so InvoiceId cannot reference SalesInvoices.
            migrationBuilder.Sql("""
                ALTER TABLE "InvoiceItems" DROP CONSTRAINT IF EXISTS "FK_InvoiceItems_SalesInvoices_InvoiceId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty: restoring the constraint fails as soon as any purchase line exists.
        }
    }
}
