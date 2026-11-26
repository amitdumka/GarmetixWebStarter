using Garmetix.Api.Workspace;
using Garmetix.Core.Models.GstTax;
using Garmetix.Infrastructure.Data;

namespace Garmetix.Api.GstTax;

/// <summary>
/// Which audit findings the caller may see or change. A finding row only records a company, so store and
/// store-group limits are enforced through the invoice or product the finding is about.
/// </summary>
public static class GstFindingScope
{
    public static IQueryable<GstAuditFinding> VisibleTo(GarmetixDbContext db, HttpContext context)
    {
        var findings = WorkspaceScope.ApplyTo(db.GstAuditFindings.Where(f => !f.Deleted), context);
        if (WorkspaceScope.HasFullAccess(context))
        {
            return findings;
        }

        var sales = WorkspaceScope.ApplyTo(db.SalesInvoices.AsQueryable(), context);
        var purchases = WorkspaceScope.ApplyTo(db.PurchaseInvoices.AsQueryable(), context);
        var products = WorkspaceScope.ApplyTo(db.Products.AsQueryable(), context);

        return findings.Where(f =>
            (f.InvoiceId == null || sales.Any(i => i.Id == f.InvoiceId))
            && (f.PurchaseInvoiceId == null || purchases.Any(i => i.Id == f.PurchaseInvoiceId))
            && (f.EntityType != "Product" || products.Any(p => p.Id == f.EntityId)));
    }
}
