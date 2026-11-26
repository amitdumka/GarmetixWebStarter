using System.Text.RegularExpressions;
using Garmetix.Api.Workspace;
using Garmetix.Core.Enums;
using Garmetix.Core.Models.GstTax;
using Garmetix.Core.Models.Inventory;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Garmetix.Api.GstTax;

/// <summary>
/// The configurable GST audit engine (spec section 11): runs the enabled rules from the Stage GST-1 seed
/// catalog against Product/Customer/Vendor masters and Sale/Purchase invoices, writing gst_audit_findings.
/// A run over a large date range is capped at about 2000 lines per module. The cap only ever drops whole
/// invoices (oldest first) and the run result says how many were left out of the line-level checks.
/// </summary>
public sealed class GstAuditEngineService(GarmetixDbContext db, GstRateResolutionService rateResolver)
{
    private const int MaxLinesPerRun = 2000;
    private static readonly Regex GstinFormatPattern = new(@"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Findings that must not be raised again: anything still open, plus anything a reviewer chose to ignore or
    // accept. A finding marked Fixed is deliberately not in this set, so a problem that comes back is reported.
    private HashSet<(string RuleCode, string EntityType, Guid EntityId)> _suppressed = [];

    public async Task<GstAuditRunResultDto> RunAsync(HttpContext context, string? moduleArea, DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken)
    {
        var rules = await db.GstAuditRules.AsNoTracking().Where(r => r.IsEnabled).ToListAsync(cancellationToken);
        var rulesByCode = rules.ToDictionary(r => r.RuleCode, StringComparer.OrdinalIgnoreCase);

        var existing = await db.GstAuditFindings.AsNoTracking()
            .Where(f => !f.Deleted && f.Status != "Fixed" && f.EntityId != null)
            .Select(f => new { f.RuleCode, f.EntityType, EntityId = f.EntityId!.Value })
            .ToListAsync(cancellationToken);
        _suppressed = existing.Select(f => (f.RuleCode, f.EntityType, f.EntityId)).ToHashSet();

        var notes = new List<string>();
        var created = 0;
        var scanned = 0;
        var (from, toExclusive) = GstLineMath.DateRange(fromDate, toDate, DateTime.Today);

        if (moduleArea is null or "Product")
        {
            var (c, s) = await RunProductChecksAsync(context, rulesByCode, cancellationToken);
            created += c;
            scanned += s;
        }

        if (moduleArea is null or "Customer")
        {
            var (c, s) = await RunPartyChecksAsync(context, rulesByCode, isVendor: false, cancellationToken);
            created += c;
            scanned += s;
        }

        if (moduleArea is null or "Vendor")
        {
            var (c, s) = await RunPartyChecksAsync(context, rulesByCode, isVendor: true, cancellationToken);
            created += c;
            scanned += s;
        }

        if (moduleArea is null or "Sale")
        {
            var (c, s) = await RunSaleChecksAsync(context, rulesByCode, from, toExclusive, notes, cancellationToken);
            created += c;
            scanned += s;
        }

        if (moduleArea is null or "Purchase")
        {
            var (c, s) = await RunPurchaseChecksAsync(context, rulesByCode, from, toExclusive, notes, cancellationToken);
            created += c;
            scanned += s;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new GstAuditRunResultDto(created, scanned, notes);
    }

    private async Task<(int Created, int Scanned)> RunProductChecksAsync(
        HttpContext context,
        Dictionary<string, GstAuditRule> rules,
        CancellationToken cancellationToken)
    {
        var products = await WorkspaceScope.ApplyTo(db.Products.AsNoTracking().Where(p => !p.Deleted), context).ToListAsync(cancellationToken);
        var hsnCodes = products.Where(p => !string.IsNullOrWhiteSpace(p.HSNCode)).Select(p => p.HSNCode!).Distinct().ToArray();
        var hsnRows = await db.GstHsnMasters.AsNoTracking().Where(h => hsnCodes.Contains(h.HsnCode)).ToListAsync(cancellationToken);
        // Older CSV imports could store the same code twice, so never assume codes are unique here.
        var hsnMasters = hsnRows
            .GroupBy(h => h.HsnCode)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(h => h.IsActive).ThenByDescending(h => h.UpdatedAt).First());
        var categoryNames = await LoadCategoryNamesAsync(products.Select(p => p.ProductCategoryId), cancellationToken);

        var created = 0;
        foreach (var product in products)
        {
            if (string.IsNullOrWhiteSpace(product.HSNCode))
            {
                created += Raise(rules, "HSN_MISSING", "Product", product.Id, product.CompanyId,
                    $"Product '{product.Name}' has no HSN/SAC code.");
                continue;
            }

            if (!hsnMasters.TryGetValue(product.HSNCode, out var hsn))
            {
                created += Raise(rules, "HSN_INVALID", "Product", product.Id, product.CompanyId,
                    $"Product '{product.Name}' uses HSN '{product.HSNCode}', which is not in the local HSN/SAC master.",
                    actualValue: product.HSNCode);
            }
            else if (string.IsNullOrWhiteSpace(hsn.DefaultUqc))
            {
                created += Raise(rules, "UQC_MISSING", "Product", product.Id, product.CompanyId,
                    $"HSN '{product.HSNCode}' (used by '{product.Name}') has no default Unit Quantity Code set.",
                    hsnCode: product.HSNCode);
            }

            if (product.TaxRate <= 0)
            {
                created += Raise(rules, "GST_RATE_MISSING", "Product", product.Id, product.CompanyId,
                    $"Product '{product.Name}' has no usable GST rate configured.",
                    hsnCode: product.HSNCode);
                continue;
            }

            // Price slabs are judged on the price before tax; MRP includes tax.
            var priceBeforeTax = GstLineMath.TaxExclusive(product.MRP, product.TaxRate);
            var categoryName = categoryNames.GetValueOrDefault(product.ProductCategoryId);
            var resolved = await rateResolver.ResolveAsync(new GstRateResolveRequest(product.HSNCode, categoryName, priceBeforeTax, DateTime.Today, true), cancellationToken);
            if (resolved.Success && Math.Abs(resolved.TaxRate - product.TaxRate) > 0.01m)
            {
                created += Raise(rules, "GST_RATE_MISMATCH", "Product", product.Id, product.CompanyId,
                    $"Product '{product.Name}' is set to {product.TaxRate:0.##}% GST, but the Rate Master resolves {resolved.TaxRate:0.##}% ({resolved.RuleName}) for its HSN/category at {priceBeforeTax:0.00} (MRP before tax).",
                    hsnCode: product.HSNCode,
                    expectedValue: resolved.TaxRate.ToString("0.###"),
                    actualValue: product.TaxRate.ToString("0.###"));
            }
        }

        return (created, products.Count);
    }

    private async Task<(int Created, int Scanned)> RunPartyChecksAsync(
        HttpContext context,
        Dictionary<string, GstAuditRule> rules,
        bool isVendor,
        CancellationToken cancellationToken)
    {
        var created = 0;
        var scanned = 0;

        if (isVendor)
        {
            var vendors = await WorkspaceScope.ApplyTo(db.Vendors.AsNoTracking().Where(v => !v.Deleted), context).ToListAsync(cancellationToken);
            scanned = vendors.Count;
            foreach (var vendor in vendors)
            {
                created += await RunSinglePartyChecksAsync(rules, "Vendor", vendor.Id, vendor.CompanyId, vendor.Name, vendor.GSTIN, vendor.GSTVerified, vendor.GSTRegistrationStatus, null, cancellationToken);
            }
        }
        else
        {
            var customers = await WorkspaceScope.ApplyTo(db.Customers.AsNoTracking().Where(c => !c.Deleted), context).ToListAsync(cancellationToken);
            scanned = customers.Count;
            foreach (var customer in customers)
            {
                created += await RunSinglePartyChecksAsync(rules, "Customer", customer.Id, customer.CompanyId, customer.Name, customer.GSTIN, customer.GSTVerified, customer.GSTRegistrationStatus, customer.State, cancellationToken);
            }
        }

        return (created, scanned);
    }

    private async Task<int> RunSinglePartyChecksAsync(
        Dictionary<string, GstAuditRule> rules,
        string moduleArea,
        Guid entityId,
        Guid entityCompanyId,
        string partyName,
        string? gstin,
        bool gstVerified,
        string? registrationStatus,
        string? declaredState,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(gstin))
        {
            return 0;
        }

        var created = 0;
        var normalized = gstin.Trim().ToUpperInvariant();

        if (!GstinFormatPattern.IsMatch(normalized))
        {
            return Raise(rules, "GSTIN_FORMAT_INVALID", moduleArea, entityId, entityCompanyId,
                $"{moduleArea} '{partyName}' has a GSTIN that does not match the required format.",
                gstin: normalized);
        }

        if (gstVerified && !string.IsNullOrWhiteSpace(registrationStatus) && !registrationStatus.Contains("active", StringComparison.OrdinalIgnoreCase))
        {
            created += Raise(rules, "GSTIN_INACTIVE", moduleArea, entityId, entityCompanyId,
                $"{moduleArea} '{partyName}' GSTIN shows registration status '{registrationStatus}', not Active.",
                gstin: normalized,
                actualValue: registrationStatus);
        }

        if (!string.IsNullOrWhiteSpace(declaredState))
        {
            var gstinStateCode = normalized[..2];
            var stateNameForCode = await db.GstStateCodes.AsNoTracking().Where(s => s.StateCode == gstinStateCode).Select(s => s.StateName).FirstOrDefaultAsync(cancellationToken);
            if (stateNameForCode is not null && !string.Equals(stateNameForCode, declaredState, StringComparison.OrdinalIgnoreCase)
                && !stateNameForCode.Contains(declaredState, StringComparison.OrdinalIgnoreCase) && !declaredState.Contains(stateNameForCode, StringComparison.OrdinalIgnoreCase))
            {
                created += Raise(rules, "GSTIN_STATE_MISMATCH", moduleArea, entityId, entityCompanyId,
                    $"{moduleArea} '{partyName}' is recorded in '{declaredState}', but the GSTIN's state code corresponds to '{stateNameForCode}'.",
                    gstin: normalized,
                    expectedValue: declaredState,
                    actualValue: stateNameForCode);
            }
        }

        return created;
    }

    private async Task<(int Created, int Scanned)> RunSaleChecksAsync(
        HttpContext context,
        Dictionary<string, GstAuditRule> rules,
        DateTime from,
        DateTime toExclusive,
        List<string> notes,
        CancellationToken cancellationToken)
    {
        var invoices = await WorkspaceScope.ApplyTo(db.SalesInvoices.AsNoTracking().Where(i => !i.Deleted), context)
            .Where(i => i.OnDate >= from && i.OnDate < toExclusive && i.InvoiceStatus != InvoiceStatus.Cancelled)
            .OrderByDescending(i => i.OnDate)
            .ToListAsync(cancellationToken);

        var created = 0;
        foreach (var invoice in invoices)
        {
            created += RaiseHeaderTaxSplitFindings(rules, "Sale", invoice, invoiceId: invoice.Id, purchaseInvoiceId: null);

            if (invoice.SaleInvoiceType == SaleInvoiceType.B2B && string.IsNullOrWhiteSpace(invoice.CustomerGSTIN))
            {
                created += Raise(rules, "B2B_GSTIN_REQUIRED", "Sale", invoice.Id, invoice.CompanyId,
                    $"B2B sale invoice '{invoice.InvoiceNumber}' has no customer GSTIN recorded.",
                    invoiceId: invoice.Id);
            }
        }

        var invoiceIds = invoices.Select(i => i.Id).ToList();
        var lineCounts = await db.InvoiceItems.AsNoTracking()
            .Where(l => invoiceIds.Contains(l.InvoiceId))
            .GroupBy(l => l.InvoiceId)
            .Select(g => new { InvoiceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.InvoiceId, g => g.Count, cancellationToken);
        var checkedIds = TakeCheckedInvoices("sale", invoiceIds, lineCounts, notes);

        var lines = await db.InvoiceItems.AsNoTracking()
            .Where(l => checkedIds.Contains(l.InvoiceId))
            .ToListAsync(cancellationToken);
        var invoicesById = invoices.ToDictionary(i => (Guid)i.Id, i => (BaseInvoice)i);

        created += await RunLineChecksAsync(rules, "Sale", "SALE_LINE_TAX_MISMATCH", lines, invoicesById, isPurchase: false, cancellationToken);
        created += RaiseInvoiceTotalMismatchFindings(rules, "Sale", invoices.Where(i => checkedIds.Contains(i.Id)), lines, isPurchase: false);

        return (created, invoices.Count);
    }

    private async Task<(int Created, int Scanned)> RunPurchaseChecksAsync(
        HttpContext context,
        Dictionary<string, GstAuditRule> rules,
        DateTime from,
        DateTime toExclusive,
        List<string> notes,
        CancellationToken cancellationToken)
    {
        var invoices = await WorkspaceScope.ApplyTo(db.PurchaseInvoices.AsNoTracking().Where(i => !i.Deleted), context)
            .Where(i => i.OnDate >= from && i.OnDate < toExclusive && i.InvoiceStatus != InvoiceStatus.Cancelled)
            .OrderByDescending(i => i.OnDate)
            .ToListAsync(cancellationToken);

        var created = 0;
        foreach (var invoice in invoices)
        {
            created += RaiseHeaderTaxSplitFindings(rules, "Purchase", invoice, invoiceId: null, purchaseInvoiceId: invoice.Id);
        }

        var invoiceIds = invoices.Select(i => i.Id).ToList();
        var lineCounts = await db.PurchaseInvoiceItems.AsNoTracking()
            .Where(l => invoiceIds.Contains(l.InvoiceId))
            .GroupBy(l => l.InvoiceId)
            .Select(g => new { InvoiceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.InvoiceId, g => g.Count, cancellationToken);
        var checkedIds = TakeCheckedInvoices("purchase", invoiceIds, lineCounts, notes);

        var lines = await db.PurchaseInvoiceItems.AsNoTracking()
            .Where(l => checkedIds.Contains(l.InvoiceId))
            .ToListAsync(cancellationToken);
        var invoicesById = invoices.ToDictionary(i => (Guid)i.Id, i => (BaseInvoice)i);

        created += await RunLineChecksAsync(rules, "Purchase", "PURCHASE_LINE_TAX_MISMATCH", lines, invoicesById, isPurchase: true, cancellationToken);
        created += RaiseInvoiceTotalMismatchFindings(rules, "Purchase", invoices.Where(i => checkedIds.Contains(i.Id)), lines, isPurchase: true);

        return (created, invoices.Count);
    }

    private static HashSet<Guid> TakeCheckedInvoices(string label, IReadOnlyList<Guid> newestFirstIds, IReadOnlyDictionary<Guid, int> lineCounts, List<string> notes)
    {
        var taken = GstLineMath.TakeWholeInvoices(newestFirstIds.Select(id => (id, lineCounts.GetValueOrDefault(id))), MaxLinesPerRun);
        var skipped = newestFirstIds.Count - taken.Count;
        if (skipped > 0)
        {
            notes.Add($"Line checks were limited to about {MaxLinesPerRun} {label} lines: the oldest {skipped} {label} invoice(s) in this range had only their header checked. Narrow the date range to check them.");
        }

        return taken.ToHashSet();
    }

    private int RaiseHeaderTaxSplitFindings(
        Dictionary<string, GstAuditRule> rules,
        string moduleArea,
        BaseInvoice invoice,
        Guid? invoiceId,
        Guid? purchaseInvoiceId)
    {
        var created = 0;
        var cgst = invoice.CGSTAmount;
        var sgst = invoice.SGSTAmount;
        var igst = invoice.IGSTAmount;

        void Add(string ruleCode, string message)
            => created += Raise(rules, ruleCode, moduleArea, invoice.Id, invoice.CompanyId, message,
                invoiceId: invoiceId, purchaseInvoiceId: purchaseInvoiceId);

        if (!invoice.InterState)
        {
            if ((igst ?? 0m) > GstLineMath.TaxTolerance)
            {
                Add("INTRASTATE_IGST_USED", $"Intra-state invoice '{invoice.InvoiceNumber}' has IGST of {igst:0.00}.");
            }

            if (cgst.HasValue && sgst.HasValue && Math.Abs(cgst.Value - sgst.Value) > GstLineMath.TaxTolerance)
            {
                Add("CGST_SGST_NOT_EQUAL", $"CGST ({cgst:0.00}) and SGST ({sgst:0.00}) are not equal on intra-state invoice '{invoice.InvoiceNumber}'.");
            }
        }
        else if ((cgst ?? 0m) > GstLineMath.TaxTolerance || (sgst ?? 0m) > GstLineMath.TaxTolerance)
        {
            Add("INTERSTATE_CGST_SGST_USED", $"Inter-state invoice '{invoice.InvoiceNumber}' has CGST ({cgst:0.00}) / SGST ({sgst:0.00}) instead of IGST.");
        }

        return created;
    }

    private async Task<int> RunLineChecksAsync(
        Dictionary<string, GstAuditRule> rules,
        string moduleArea,
        string mismatchRuleCode,
        IReadOnlyList<InvoiceItem> lines,
        IReadOnlyDictionary<Guid, BaseInvoice> invoicesById,
        bool isPurchase,
        CancellationToken cancellationToken)
    {
        var created = 0;
        var categoryNames = await LoadCategoryNamesAsync(lines.Where(l => l.ProductCategoryId.HasValue).Select(l => l.ProductCategoryId!.Value), cancellationToken);

        foreach (var line in lines)
        {
            if (!invoicesById.TryGetValue(line.InvoiceId, out var invoice))
            {
                continue;
            }

            Guid? invoiceId = isPurchase ? null : line.InvoiceId;
            Guid? purchaseInvoiceId = isPurchase ? line.InvoiceId : null;
            var hasHsn = !string.IsNullOrWhiteSpace(line.HSNCode);

            if (!hasHsn)
            {
                created += Raise(rules, "HSN_MISSING", moduleArea, line.Id, invoice.CompanyId,
                    $"Line for barcode '{line.Barcode}' on invoice '{invoice.InvoiceNumber}' has no HSN/SAC code.",
                    invoiceId: invoiceId, purchaseInvoiceId: purchaseInvoiceId, lineId: line.Id);
            }

            if (GstLineMath.IsTaxMismatch(line.BasePrice, line.TaxPercentage, line.TaxAmount))
            {
                var expectedTax = GstLineMath.ExpectedTax(line.BasePrice, line.TaxPercentage);
                created += Raise(rules, mismatchRuleCode, moduleArea, line.Id, invoice.CompanyId,
                    $"Line for barcode '{line.Barcode}' on invoice '{invoice.InvoiceNumber}': {line.TaxPercentage:0.##}% on taxable value {line.BasePrice:0.00} is {expectedTax:0.00}, but {line.TaxAmount:0.00} is stored.",
                    hsnCode: line.HSNCode,
                    expectedValue: expectedTax.ToString("0.##"),
                    actualValue: line.TaxAmount.ToString("0.##"),
                    invoiceId: invoiceId, purchaseInvoiceId: purchaseInvoiceId, lineId: line.Id);
            }

            var categoryName = line.ProductCategoryId.HasValue ? categoryNames.GetValueOrDefault(line.ProductCategoryId.Value) : null;
            var unitValue = GstLineMath.UnitTaxableValue(line.BasePrice, line.BilledQuantity);
            if (unitValue is null || (!hasHsn && categoryName is null))
            {
                continue;
            }

            var resolved = await rateResolver.ResolveAsync(new GstRateResolveRequest(line.HSNCode, categoryName, unitValue.Value, invoice.OnDate, !invoice.InterState), cancellationToken);
            if (resolved.Success && Math.Abs(resolved.TaxRate - line.TaxPercentage) > 0.01m)
            {
                var isGarmentThreshold = string.Equals(categoryName, "Garments", StringComparison.OrdinalIgnoreCase) && resolved.Source == "Rate Master";
                created += Raise(rules, isGarmentThreshold ? "GARMENT_THRESHOLD_RATE_MISMATCH" : "GST_RATE_MISMATCH", moduleArea, line.Id, invoice.CompanyId,
                    $"Line for barcode '{line.Barcode}' on invoice '{invoice.InvoiceNumber}' is billed at {line.TaxPercentage:0.##}%, but the Rate Master resolves {resolved.TaxRate:0.##}% ({resolved.RuleName}) for a per-piece value of {unitValue:0.00} before tax.",
                    hsnCode: line.HSNCode,
                    expectedValue: resolved.TaxRate.ToString("0.###"),
                    actualValue: line.TaxPercentage.ToString("0.###"),
                    invoiceId: invoiceId, purchaseInvoiceId: purchaseInvoiceId, lineId: line.Id);
            }
        }

        return created;
    }

    private int RaiseInvoiceTotalMismatchFindings(
        Dictionary<string, GstAuditRule> rules,
        string moduleArea,
        IEnumerable<BaseInvoice> invoices,
        IReadOnlyList<InvoiceItem> lines,
        bool isPurchase)
    {
        var lineTaxByInvoice = lines.GroupBy(l => l.InvoiceId).ToDictionary(g => g.Key, g => g.Sum(l => l.TaxAmount));
        var created = 0;
        foreach (var invoice in invoices)
        {
            if (!lineTaxByInvoice.TryGetValue(invoice.Id, out var lineTotal))
            {
                continue;
            }

            var headerTotal = (invoice.CGSTAmount ?? 0m) + (invoice.SGSTAmount ?? 0m) + (invoice.IGSTAmount ?? 0m);
            if (headerTotal <= 0m)
            {
                headerTotal = invoice.TaxAmount;
            }

            if (Math.Abs(headerTotal - lineTotal) > 2m)
            {
                created += Raise(rules, "INVOICE_TOTAL_TAX_MISMATCH", moduleArea, invoice.Id, invoice.CompanyId,
                    $"Invoice '{invoice.InvoiceNumber}' total tax ({headerTotal:0.00}) does not match the sum of its line taxes ({lineTotal:0.00}).",
                    expectedValue: lineTotal.ToString("0.##"),
                    actualValue: headerTotal.ToString("0.##"),
                    invoiceId: isPurchase ? null : invoice.Id,
                    purchaseInvoiceId: isPurchase ? invoice.Id : null);
            }
        }

        return created;
    }

    private async Task<Dictionary<Guid, string>> LoadCategoryNamesAsync(IEnumerable<Guid> categoryIds, CancellationToken cancellationToken)
    {
        var ids = categoryIds.Distinct().ToList();
        return await db.ProductCategories.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }

    /// <summary>Adds a finding unless one already stands. The finding belongs to the audited record's company.</summary>
    private int Raise(
        Dictionary<string, GstAuditRule> rules,
        string ruleCode,
        string moduleArea,
        Guid entityId,
        Guid entityCompanyId,
        string message,
        string? gstin = null,
        string? hsnCode = null,
        string? expectedValue = null,
        string? actualValue = null,
        Guid? invoiceId = null,
        Guid? purchaseInvoiceId = null,
        Guid? lineId = null)
    {
        if (!rules.TryGetValue(ruleCode, out var rule) || !_suppressed.Add((ruleCode, moduleArea, entityId)))
        {
            return 0;
        }

        db.GstAuditFindings.Add(new GstAuditFinding
        {
            CompanyId = entityCompanyId,
            RuleCode = ruleCode,
            Severity = rule.Severity,
            ModuleArea = moduleArea,
            EntityType = moduleArea,
            EntityId = entityId,
            Gstin = gstin,
            HsnCode = hsnCode,
            Message = message,
            ExpectedValue = expectedValue,
            ActualValue = actualValue,
            InvoiceId = invoiceId,
            PurchaseInvoiceId = purchaseInvoiceId,
            LineId = lineId,
            Status = "Open"
        });

        return 1;
    }
}
