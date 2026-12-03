using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Garmetix.Infrastructure.Data.Migrations
{
    // The attributes sit here because this migration has no Designer file; EF skips a migration without them.
    [DbContext(typeof(GarmetixDbContext))]
    [Migration("20261126100000_DropVendorPaymentsSalesInvoiceForeignKey")]
    public partial class DropVendorPaymentsSalesInvoiceForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // VendorPayments.InvoiceId is not a sales invoice reference; purchases link through PurchaseInvoiceId.
            migrationBuilder.Sql("""
                ALTER TABLE "VendorPayments" DROP CONSTRAINT IF EXISTS "FK_VendorPayments_SalesInvoices_InvoiceId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty: restoring the constraint fails once a vendor payment without a sales invoice exists.
        }
    }
}
