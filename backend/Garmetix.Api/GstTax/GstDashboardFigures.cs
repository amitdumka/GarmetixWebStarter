using Garmetix.Api.Workspace;
using Garmetix.Core.Enums;
using Garmetix.Core.Models.Inventory;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Garmetix.Api.GstTax;

/// <summary>
/// The dashboard's monthly figures. Totals use the same rules as the GST Returns invoice register (sales by
/// BookDate with sale returns negative, purchases by OnDate, cancelled invoices out), so the two agree.
/// Mismatch counts use the same per-line rate check as the Sale and Purchase GST Review pages.
/// </summary>
public static class GstDashboardFigures
{
    public sealed record Month(
        decimal TaxableSales,
        decimal OutputGst,
        decimal TaxablePurchases,
        decimal InputGst,
        int SaleMismatchLines,
        int PurchaseMismatchLines);

    public static async Task<Month> LoadAsync(
        GarmetixDbContext db,
        GstRateResolutionService rateResolver,
        HttpContext context,
        DateTime monthStart,
        DateTime monthEnd,
        CancellationToken cancellationToken)
    {
        var sales = WorkspaceScope.ApplyTo(db.SalesInvoices.AsNoTracking().Where(i => !i.Deleted && i.InvoiceStatus != InvoiceStatus.Cancelled), context);
        var purchases = WorkspaceScope.ApplyTo(db.PurchaseInvoices.AsNoTracking().Where(i => !i.Deleted && i.InvoiceStatus != InvoiceStatus.Cancelled), context);

        var filedSales = await sales
            .Where(i => i.BookDate >= monthStart && i.BookDate < monthEnd)
            .Select(i => new { i.ReturnInvoice, i.NetAmount, i.TaxAmount })
            .ToListAsync(cancellationToken);
        var filedPurchases = await purchases
            .Where(i => i.OnDate >= monthStart && i.OnDate < monthEnd)
            .Select(i => new { i.NetAmount, i.TaxAmount })
            .ToListAsync(cancellationToken);

        var saleDates = await sales
            .Where(i => i.OnDate >= monthStart && i.OnDate < monthEnd)
            .Select(i => new InvoiceDate(i.Id, i.OnDate, i.InterState))
            .ToListAsync(cancellationToken);
        var purchaseDates = await purchases
            .Where(i => i.OnDate >= monthStart && i.OnDate < monthEnd)
            .Select(i => new InvoiceDate(i.Id, i.OnDate, i.InterState))
            .ToListAsync(cancellationToken);

        var saleIds = saleDates.Select(i => i.Id).ToList();
        var purchaseIds = purchaseDates.Select(i => i.Id).ToList();
        var saleLines = await db.InvoiceItems.AsNoTracking().Where(l => saleIds.Contains(l.InvoiceId)).ToListAsync(cancellationToken);
        var purchaseLines = await db.PurchaseInvoiceItems.AsNoTracking().Where(l => purchaseIds.Contains(l.InvoiceId)).ToListAsync(cancellationToken);

        return new Month(
            filedSales.Sum(i => (i.ReturnInvoice ? -1m : 1m) * i.NetAmount),
            filedSales.Sum(i => (i.ReturnInvoice ? -1m : 1m) * i.TaxAmount),
            filedPurchases.Sum(i => i.NetAmount),
            filedPurchases.Sum(i => i.TaxAmount),
            await CountRateMismatchesAsync(db, rateResolver, saleLines, saleDates, cancellationToken),
            await CountRateMismatchesAsync(db, rateResolver, purchaseLines, purchaseDates, cancellationToken));
    }

    private sealed record InvoiceDate(Guid Id, DateTime OnDate, bool InterState);

    private static async Task<int> CountRateMismatchesAsync(
        GarmetixDbContext db,
        GstRateResolutionService rateResolver,
        IReadOnlyList<InvoiceItem> lines,
        IReadOnlyList<InvoiceDate> invoices,
        CancellationToken cancellationToken)
    {
        var invoicesById = invoices.ToDictionary(i => i.Id);
        var categoryIds = lines.Where(l => l.ProductCategoryId.HasValue).Select(l => l.ProductCategoryId!.Value).Distinct().ToList();
        var categoryNames = await db.ProductCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => (Guid)c.Id, c => c.Name, cancellationToken);

        var mismatches = 0;
        foreach (var line in lines)
        {
            var unitValue = GstLineMath.UnitTaxableValue(line.BasePrice, line.BilledQuantity);
            if (unitValue is null || !invoicesById.TryGetValue(line.InvoiceId, out var invoice))
            {
                continue;
            }

            var categoryName = line.ProductCategoryId.HasValue ? categoryNames.GetValueOrDefault(line.ProductCategoryId.Value) : null;
            var resolved = await rateResolver.ResolveAsync(
                new GstRateResolveRequest(line.HSNCode, categoryName, unitValue.Value, invoice.OnDate, !invoice.InterState),
                cancellationToken);
            if (resolved.Success && Math.Abs(resolved.TaxRate - line.TaxPercentage) > 0.01m)
            {
                mismatches++;
            }
        }

        return mismatches;
    }
}
