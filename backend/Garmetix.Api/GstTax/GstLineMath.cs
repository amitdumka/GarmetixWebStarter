namespace Garmetix.Api.GstTax;

/// <summary>
/// The one place GST checks derive values from a stored invoice line.
/// <para>
/// Only <c>BasePrice</c> (the whole line's value before tax, after discounts) and <c>TaxAmount</c> (whole line) mean
/// the same thing in every code path that writes invoice lines. <c>MRP</c> is per unit on most paths but a line total
/// on tailoring bills, <c>DiscountAmount</c> is per unit on sales but a line total on purchase inward, and purchases
/// are taxed on cost, not MRP. So GST checks must never rebuild a line's value from MRP/discount - including the
/// computed <c>InvoiceItem.TaxableAmount</c> property, which does exactly that and ignores quantity.
/// </para>
/// </summary>
public static class GstLineMath
{
    /// <summary>Rupee tolerance that absorbs per-line rounding differences.</summary>
    public const decimal TaxTolerance = 1m;

    public static decimal ExpectedTax(decimal lineTaxableValue, decimal taxPercentage)
        => Math.Round(lineTaxableValue * taxPercentage / 100m, 2);

    public static bool IsTaxMismatch(decimal lineTaxableValue, decimal taxPercentage, decimal storedTax)
        => Math.Abs(ExpectedTax(lineTaxableValue, taxPercentage) - storedTax) > TaxTolerance;

    /// <summary>
    /// Value of one piece before tax - what a price-threshold slab is judged on. Null when the line has no quantity,
    /// because there is then no per-piece price to judge.
    /// </summary>
    public static decimal? UnitTaxableValue(decimal lineTaxableValue, decimal quantity)
        => quantity == 0m ? null : Math.Round(Math.Abs(lineTaxableValue / quantity), 2);

    /// <summary>Strips tax out of a tax-inclusive price.</summary>
    public static decimal TaxExclusive(decimal taxInclusivePrice, decimal taxPercentage)
        => taxPercentage <= -100m ? taxInclusivePrice : Math.Round(taxInclusivePrice / (1m + (taxPercentage / 100m)), 2);

    /// <summary>
    /// Applies a per-run line cap without ever splitting an invoice: a partly loaded invoice would look like its
    /// header tax disagrees with its lines. Invoices are taken in the given order until the next one would not fit.
    /// A single invoice larger than the cap is still taken whole so it can never be permanently skipped.
    /// </summary>
    public static IReadOnlyList<Guid> TakeWholeInvoices(IEnumerable<(Guid InvoiceId, int LineCount)> orderedInvoices, int maxLines)
    {
        var taken = new List<Guid>();
        var total = 0;
        foreach (var (invoiceId, lineCount) in orderedInvoices)
        {
            if (taken.Count > 0 && total + lineCount > maxLines)
            {
                break;
            }

            taken.Add(invoiceId);
            total += lineCount;
        }

        return taken;
    }

    /// <summary>
    /// Turns the optional from/to dates of a request into a half-open range, so every time of day on the end date is
    /// included. Swapped dates are put the right way round.
    /// </summary>
    public static (DateTime From, DateTime ToExclusive) DateRange(DateTime? fromDate, DateTime? toDate, DateTime today, int defaultDays = 30)
    {
        var from = (fromDate ?? today.AddDays(-defaultDays)).Date;
        var to = (toDate ?? today).Date;
        if (to < from)
        {
            (from, to) = (to, from);
        }

        return (from, to.AddDays(1));
    }
}
