using Garmetix.Api.GstTax;
using Xunit;

namespace Garmetix.Api.Tests.GstTax;

public sealed class GstLineMathTests
{
    [Fact]
    public void MultiQuantitySaleLine_IsNotAMismatch()
    {
        // As the sale code stores it: 3 pieces at MRP 1000 (tax included), 5% GST.
        var basePrice = Math.Round(1000m * 3 / 1.05m, 2);
        var storedTax = Math.Round(1000m * 3 - basePrice, 2);

        Assert.False(GstLineMath.IsTaxMismatch(basePrice, 5m, storedTax));
    }

    [Fact]
    public void CostBasedPurchaseLine_IsNotAMismatch()
    {
        // As New Inward stores it: 10 pieces taxed on a cost of 600 each, whatever the MRP is.
        const decimal basePrice = 6000m;
        const decimal storedTax = 300m;

        Assert.False(GstLineMath.IsTaxMismatch(basePrice, 5m, storedTax));
    }

    [Fact]
    public void WrongStoredTax_IsAMismatch()
    {
        Assert.True(GstLineMath.IsTaxMismatch(6000m, 18m, 300m));
    }

    [Theory]
    [InlineData(50.99, false)]
    [InlineData(51.00, false)]
    [InlineData(51.01, true)]
    public void MismatchStartsAboveOneRupee(decimal storedTax, bool expected)
    {
        Assert.Equal(expected, GstLineMath.IsTaxMismatch(1000m, 5m, storedTax));
    }

    [Fact]
    public void ReturnLineWithNegativeValues_IsNotAMismatch()
    {
        Assert.False(GstLineMath.IsTaxMismatch(-2000m, 5m, -100m));
    }

    [Theory]
    [InlineData(2857.14, 3, 952.38)]
    [InlineData(-2000, -2, 1000)]
    [InlineData(2000, -2, 1000)]
    public void UnitTaxableValue_IsPerPiece(decimal lineValue, decimal quantity, decimal expected)
    {
        Assert.Equal(expected, GstLineMath.UnitTaxableValue(lineValue, quantity));
    }

    [Fact]
    public void UnitTaxableValue_IsUnknownWithoutQuantity()
    {
        Assert.Null(GstLineMath.UnitTaxableValue(500m, 0m));
    }

    [Fact]
    public void TaxExclusive_TakesTaxOutOfAnInclusivePrice()
    {
        // 1049 including 5% is 999.05 before tax: the slab must be picked on 999.05, not on 1049.
        Assert.Equal(999.05m, GstLineMath.TaxExclusive(1049m, 5m));
    }

    [Fact]
    public void TakeWholeInvoices_NeverSplitsAnInvoice()
    {
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

        var taken = GstLineMath.TakeWholeInvoices([(ids[0], 6), (ids[1], 5), (ids[2], 1)], 10);

        Assert.Equal([ids[0]], taken);
    }

    [Fact]
    public void TakeWholeInvoices_TakesAnOversizedFirstInvoiceWhole()
    {
        var id = Guid.NewGuid();

        Assert.Equal([id], GstLineMath.TakeWholeInvoices([(id, 25), (Guid.NewGuid(), 1)], 10));
    }

    [Fact]
    public void DateRange_IncludesTheWholeEndDay()
    {
        var (from, toExclusive) = GstLineMath.DateRange(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), new DateTime(2026, 12, 5));

        var lateOnTheLastDay = new DateTime(2026, 11, 30, 23, 59, 0);
        Assert.True(lateOnTheLastDay >= from && lateOnTheLastDay < toExclusive);
        Assert.Equal(new DateTime(2026, 12, 1), toExclusive);
    }

    [Fact]
    public void DateRange_PutsReversedDatesRight()
    {
        var (from, toExclusive) = GstLineMath.DateRange(new DateTime(2026, 11, 30), new DateTime(2026, 11, 1), DateTime.Today);

        Assert.Equal(new DateTime(2026, 11, 1), from);
        Assert.Equal(new DateTime(2026, 12, 1), toExclusive);
    }
}
