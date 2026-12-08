using Garmetix.Api.Auth;
using Garmetix.Api.Workspace;
using Garmetix.Core.Models.Inventory;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Garmetix.Api.Inventory;

public static class StockReportEndpoints
{
    private static readonly string[] AgeBucketOrder =
    [
        "0-30 Days",
        "31-60 Days",
        "61-90 Days",
        "91-180 Days",
        "180+ Days",
        "No Receipt History",
        "Out of Stock"
    ];

    private static readonly string[] RiskBucketOrder = ["Critical", "Low", "Watch", "Healthy"];

    public static RouteGroupBuilder MapInventoryStockReportEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/inventory/stock-reports")
            .WithTags("Inventory Stock Reports")
            .RequireAuthorization(GarmetixPolicies.Inventory);

        group.MapGet("/summary", SummaryAsync);
        group.MapGet("/movement-history", MovementHistoryAsync);
        group.MapGet("/product-history", ProductHistoryAsync);
        group.MapPost("/low-stock-alert/send-email", SendLowStockAlertEmailAsync);
        return group;
    }

    /// <summary>
    /// CM-08 Communication & Mail integration point - additive, opt-in digest built from the
    /// same SummaryAsync/StockReportRowDto.Risk calculation the Stock Reports screen already
    /// shows (Critical/Low buckets), not a separate low-stock computation. This codebase has no
    /// stored per-product reorder level - Risk/LowStockThreshold (SummaryAsync's own parameter,
    /// default 3) stand in for it, same as the report page itself. No single "owner" of a store
    /// exists to auto-resolve a recipient, so the caller supplies one explicitly.
    /// </summary>
    private static async Task<IResult> SendLowStockAlertEmailAsync(
        LowStockAlertEmailRequest request,
        HttpContext context,
        GarmetixDbContext db,
        StockLedgerService stockLedger,
        Garmetix.Api.Communication.BusinessNotificationService notifications,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientEmail))
        {
            return Results.BadRequest(new { message = "A recipient email address is required." });
        }

        var summary = await SummaryAsync(context, db, stockLedger, request.LowStockThreshold, cancellationToken);
        var atRiskRows = summary.Rows.Where(r => r.Risk is "Critical" or "Low").Take(20).ToList();
        if (atRiskRows.Count == 0)
        {
            return Results.Ok(new { enqueued = false, skipReason = "No products are currently at Critical/Low risk." });
        }

        var digestId = Guid.NewGuid();
        var results = new List<Communication.BusinessEmailResult>();
        var createdByUserId = Guid.TryParse(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : (Guid?)null;
        var companyId = Guid.TryParse(context.User.FindFirst("companyId")?.Value, out var cid) ? cid : (Guid?)null;

        // One row is sent as the representative digest item (Subject/Body reference it directly)
        // and the remaining rows are appended as plain text so the recipient sees the whole list -
        // avoids over-engineering a multi-item template grammar for a first pass.
        var top = atRiskRows[0];
        var restSummary = string.Join("; ", atRiskRows.Skip(1).Select(r => $"{r.ProductName} at {r.StoreName} ({r.Risk})"));
        var tokens = new Dictionary<string, string>
        {
            ["recipientName"] = request.RecipientName ?? "Team",
            ["productName"] = atRiskRows.Count > 1 ? $"{top.ProductName} and {atRiskRows.Count - 1} more" : top.ProductName,
            ["storeName"] = top.StoreName,
            ["currentStock"] = top.ProjectedQuantity.ToString("N0"),
            ["reorderLevel"] = summary.LowStockThreshold.ToString("N0"),
        };
        if (!string.IsNullOrEmpty(restSummary))
        {
            tokens["reorderLevel"] += $" | Also low: {restSummary}";
        }

        var result = await notifications.SendLowStockDigestEmailAsync(
            digestId, request.RecipientEmail, request.RecipientName, tokens,
            companyId, null, null, createdByUserId, cancellationToken);

        return Results.Ok(new { result.Enqueued, result.SkipReason, itemCount = atRiskRows.Count });
    }

    private static async Task<StockReportSummaryDto> SummaryAsync(
        HttpContext context,
        GarmetixDbContext db,
        StockLedgerService stockLedger,
        decimal? lowStockThreshold,
        CancellationToken cancellationToken)
    {
        var threshold = Math.Clamp(lowStockThreshold ?? 3m, 1m, 100000m);
        var asOf = DateTime.Today;
        var stocks = await WorkspaceScope.ApplyTo(db.Stocks.AsNoTracking(), context)
            .Where(stock => !stock.IsOFB)
            .Include(stock => stock.Product)
            .OrderBy(stock => stock.Product != null ? stock.Product.Name : stock.Barcode)
            .ThenBy(stock => stock.Barcode)
            .ToListAsync(cancellationToken);

        if (stocks.Count == 0)
        {
            return new(
                asOf,
                threshold,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                [],
                [],
                []);
        }

        var stockIds = stocks.Select(stock => stock.Id).ToArray();
        var snapshots = await stockLedger.GetSnapshotsAsync(stocks, cancellationToken);
        var movementStats = await db.StockMovements.AsNoTracking()
            .Where(movement => movement.StockId.HasValue && stockIds.Contains(movement.StockId.Value))
            .GroupBy(movement => movement.StockId!.Value)
            .Select(group => new
            {
                StockId = group.Key,
                LastMovementAt = group.Max(movement => (DateTime?)movement.OnDate),
                LastInwardAt = group
                    .Where(movement => movement.QuantityIn > 0)
                    .Max(movement => (DateTime?)movement.OnDate),
                MovementCount = group.Count()
            })
            .ToDictionaryAsync(row => row.StockId, cancellationToken);
        var storeNames = await WorkspaceScope.ApplyTo(db.Stores.AsNoTracking(), context)
            .ToDictionaryAsync(store => store.Id, store => store.Name, cancellationToken);

        var rows = stocks.Select(stock =>
        {
            var snapshot = snapshots[stock.Id];
            movementStats.TryGetValue(stock.Id, out var movement);
            var projectedQuantity = stock.PurchaseQty - stock.SoldQty;
            var ageDays = movement?.LastInwardAt is null
                ? (int?)null
                : Math.Max(0, (asOf - movement.LastInwardAt.Value.Date).Days);
            return new StockReportRowDto(
                stock.Id,
                stock.ProductId,
                stock.Product?.Name ?? stock.Barcode,
                stock.Barcode,
                storeNames.GetValueOrDefault(stock.StoreId, "Store"),
                snapshot.Quantity,
                projectedQuantity,
                snapshot.AverageCost,
                stock.CostPrice,
                snapshot.InventoryValue,
                movement?.LastInwardAt,
                movement?.LastMovementAt,
                ageDays,
                StockReportCalculator.AgeBucket(snapshot.Quantity, movement?.LastInwardAt, asOf),
                StockReportCalculator.Risk(snapshot.Quantity, threshold),
                StockReportCalculator.Reconciliation(
                    snapshot.Quantity,
                    projectedQuantity,
                    snapshot.AverageCost,
                    stock.CostPrice),
                movement?.MovementCount ?? 0);
        })
        .OrderBy(row => Array.IndexOf(RiskBucketOrder, row.Risk))
        .ThenByDescending(row => row.AgeDays ?? -1)
        .ThenBy(row => row.ProductName)
        .ToList();

        var pendingAccountingDocuments = await WorkspaceScope.ApplyTo(
                db.StockOperationDocuments.AsNoTracking(),
                context)
            .CountAsync(document => document.AccountingStatus == "Pending", cancellationToken);

        return new StockReportSummaryDto(
            asOf,
            threshold,
            rows.Count,
            rows.Sum(row => row.LedgerQuantity),
            rows.Sum(row => row.InventoryValue),
            rows.Count(row => row.Risk is "Critical" or "Low"),
            rows.Count(row => row.AgeDays > 90 && row.LedgerQuantity > 0),
            rows.Count(row => row.ReconciliationStatus == "Mismatch"),
            pendingAccountingDocuments,
            Buckets(rows, AgeBucketOrder, row => row.AgeBucket),
            Buckets(rows, RiskBucketOrder, row => row.Risk),
            rows);
    }


    private static async Task<IResult> MovementHistoryAsync(
        HttpContext context,
        GarmetixDbContext db,
        StockLedgerService stockLedger,
        Guid? stockId,
        Guid? productId,
        string? barcode,
        Guid? storeId,
        int take = 500,
        CancellationToken cancellationToken = default)
    {
        var normalizedBarcode = barcode?.Trim();
        var limit = Math.Clamp(take, 1, 2000);

        var stocksQuery = WorkspaceScope.ApplyTo(db.Stocks.AsNoTracking(), context)
            .Where(stock => !stock.IsOFB)
            .Include(stock => stock.Product)
            .AsQueryable();

        if (stockId.HasValue)
        {
            stocksQuery = stocksQuery.Where(stock => stock.Id == stockId.Value);
        }

        if (productId.HasValue)
        {
            stocksQuery = stocksQuery.Where(stock => stock.ProductId == productId.Value);
        }

        if (storeId.HasValue)
        {
            stocksQuery = stocksQuery.Where(stock => stock.StoreId == storeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(normalizedBarcode))
        {
            stocksQuery = stocksQuery.Where(stock => stock.Barcode == normalizedBarcode);
        }

        var stocks = await stocksQuery
            .OrderBy(stock => stock.Product != null ? stock.Product.Name : stock.Barcode)
            .ThenBy(stock => stock.Barcode)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (stocks.Count == 0)
        {
            return Results.NotFound(new { message = "No matching stock row was found for the selected product, barcode or store." });
        }

        var stockIds = stocks.Select(stock => stock.Id).ToArray();
        var productIds = stocks.Select(stock => stock.ProductId).Distinct().ToArray();
        var barcodes = stocks.Select(stock => stock.Barcode).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().ToArray();

        var movementSource = WorkspaceScope.ApplyTo(db.StockMovements.AsNoTracking(), context);
        if (storeId.HasValue)
        {
            movementSource = movementSource.Where(movement => movement.StoreId == storeId.Value);
        }

        var movements = await movementSource
            .Where(movement =>
                (movement.StockId.HasValue && stockIds.Contains(movement.StockId.Value))
                || productIds.Contains(movement.ProductId)
                || barcodes.Contains(movement.Barcode))
            .OrderBy(movement => movement.OnDate)
            .ThenBy(movement => movement.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        var storeIds = stocks.Select(stock => stock.StoreId).Concat(movements.Select(movement => movement.StoreId)).Distinct().ToArray();
        var storeNames = await WorkspaceScope.ApplyTo(db.Stores.AsNoTracking(), context)
            .Where(store => storeIds.Contains(store.Id))
            .ToDictionaryAsync(store => store.Id, store => store.Name, cancellationToken);

        var productNames = stocks
            .GroupBy(stock => stock.ProductId)
            .ToDictionary(group => group.Key, group => group.Select(stock => stock.Product?.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? group.First().Barcode);

        var saleSourceIds = movements
            .Where(movement => movement.SourceId.HasValue && (movement.SourceType == "SalesInvoice" || movement.SourceType == "SalesInvoiceImport" || movement.SourceType == "SalesExchange" || movement.SourceType == "SalesReturn" || movement.SourceType == "SalesInvoiceCancellation"))
            .Select(movement => movement.SourceId!.Value)
            .Distinct()
            .ToArray();
        var saleLineLookup = await BuildInvoiceLineLookupAsync(db, saleSourceIds, cancellationToken);

        var purchaseSourceIds = movements
            .Where(movement => movement.SourceId.HasValue && (movement.SourceType == "PurchaseInvoice" || movement.SourceType == "PurchaseInvoiceImport"))
            .Select(movement => movement.SourceId!.Value)
            .Distinct()
            .ToArray();
        var purchaseLineLookup = await BuildPurchaseLineLookupAsync(db, purchaseSourceIds, cancellationToken);

        var snapshots = await stockLedger.GetSnapshotsAsync(stocks, cancellationToken);
        var totalCurrentQuantity = snapshots.Values.Sum(snapshot => snapshot.Quantity);
        var totalCurrentValue = snapshots.Values.Sum(snapshot => snapshot.InventoryValue);
        var weightedAverageCost = totalCurrentQuantity > 0 ? Math.Round(totalCurrentValue / totalCurrentQuantity, 4) : 0;
        var summaryProductName = stocks.Count == 1
            ? stocks[0].Product?.Name ?? stocks[0].Barcode
            : productNames.Values.FirstOrDefault() ?? "Multiple products";
        var summaryBarcode = stocks.Count == 1 ? stocks[0].Barcode : string.Join(", ", barcodes.Take(3));
        var summaryStoreName = stocks.Select(stock => stock.StoreId).Distinct().Count() == 1
            ? storeNames.GetValueOrDefault(stocks[0].StoreId, "Store")
            : "Multiple stores";

        var rows = movements.Select(movement =>
        {
            productNames.TryGetValue(movement.ProductId, out var productName);
            productName ??= stocks.FirstOrDefault(stock => stock.ProductId == movement.ProductId || stock.Id == movement.StockId)?.Product?.Name ?? movement.Barcode;
            return ToHistoryRow(movement, productName, saleLineLookup, purchaseLineLookup);
        }).ToList();

        var summary = new StockMovementHistorySummaryDto(
            DateTime.Today,
            stocks.Count == 1 ? stocks[0].Id : null,
            stocks.Select(stock => stock.ProductId).Distinct().Count() == 1 ? stocks[0].ProductId : null,
            summaryProductName,
            summaryBarcode,
            summaryStoreName,
            totalCurrentQuantity,
            weightedAverageCost,
            totalCurrentValue,
            rows.Where(IsPurchaseInRow).Sum(row => row.QuantityIn),
            rows.Where(IsPurchaseReturnRow).Sum(row => row.QuantityOut),
            rows.Where(IsSaleOutRow).Sum(row => row.QuantityOut),
            rows.Where(IsSalesReturnRow).Sum(row => row.QuantityIn),
            rows.Sum(row => row.SalesAmount ?? 0),
            rows.Where(row => row.ProfitOrLoss != 0).Sum(row => row.CostAmount),
            rows.Sum(row => row.ProfitOrLoss),
            rows.Where(row => row.ProfitOrLoss > 0).Sum(row => row.ProfitOrLoss),
            rows.Where(row => row.ProfitOrLoss < 0).Sum(row => Math.Abs(row.ProfitOrLoss)),
            // Newest first; movements of the same day keep their ledger order (reversed), so balances read correctly.
            rows.Select((row, index) => (row, index)).OrderByDescending(item => item.row.OnDate).ThenByDescending(item => item.index).Select(item => item.row).ToList());

        return Results.Ok(summary);
    }

    /// <summary>One movement as a history row: quantities, the invoice line value, cost and profit.</summary>
    private static StockMovementHistoryRowDto ToHistoryRow(
        StockMovement movement,
        string productName,
        Dictionary<string, MovementLineAmount> saleLineLookup,
        Dictionary<string, MovementLineAmount> purchaseLineLookup)
    {
        var key = MovementLineKey(movement.SourceId, movement.ProductId, movement.Barcode);
        saleLineLookup.TryGetValue(key, out var saleLine);
        purchaseLineLookup.TryGetValue(key, out var purchaseLine);

        var quantityOut = Math.Max(movement.QuantityOut, 0);
        var quantityIn = Math.Max(movement.QuantityIn, 0);
        var signedQuantity = quantityIn - quantityOut;
        var isSale = IsSaleMovement(movement);
        var isSaleReturn = movement.SourceType is "SalesReturn" or "SalesInvoiceCancellation"
            || movement.MovementType.Contains("ReturnIn", StringComparison.OrdinalIgnoreCase)
            || movement.MovementType == "SalesCancellationIn";
        var effectiveSaleAmount = isSale || isSaleReturn
            ? Math.Round((saleLine?.UnitAmount ?? movement.MRP) * (isSale ? quantityOut : quantityIn), 2)
            : (decimal?)null;
        var costQuantity = isSale ? quantityOut : isSaleReturn ? quantityIn : Math.Abs(signedQuantity);
        var costAmount = Math.Round(costQuantity * movement.CostPrice, 2);
        var profit = 0m;
        if (isSale && effectiveSaleAmount.HasValue)
        {
            profit = Math.Round(effectiveSaleAmount.Value - costAmount, 2);
        }
        else if (isSaleReturn && effectiveSaleAmount.HasValue)
        {
            profit = -Math.Round(effectiveSaleAmount.Value - costAmount, 2);
        }

        var purchaseUnitAmount = purchaseLine?.UnitAmount;
        var unitCost = purchaseUnitAmount.HasValue && movement.QuantityIn > 0 ? purchaseUnitAmount.Value : movement.CostPrice;

        // The invoice line this movement came from (sale or purchase), scaled to the quantity this movement moved.
        var invoiceLine = purchaseLine ?? saleLine;
        var movedQuantity = quantityIn > 0 ? quantityIn : quantityOut;
        var share = invoiceLine is { Quantity: > 0 } ? movedQuantity / invoiceLine.Quantity : 0m;

        return new StockMovementHistoryRowDto(
            movement.Id,
            movement.OnDate,
            productName,
            movement.Barcode,
            movement.MovementType,
            MovementLabel(movement),
            MovementDirection(movement),
            movement.SourceType,
            movement.SourceId,
            movement.SourceNumber,
            quantityIn,
            quantityOut,
            signedQuantity,
            unitCost,
            effectiveSaleAmount.HasValue && costQuantity > 0 ? Math.Round(effectiveSaleAmount.Value / costQuantity, 2) : null,
            costAmount,
            effectiveSaleAmount,
            profit,
            movement.QuantityBefore,
            movement.QuantityAfter,
            movement.AverageCostBefore,
            movement.AverageCostAfter,
            movement.InventoryValueBefore,
            movement.InventoryValueAfter,
            movement.Remarks,
            movement.MRP,
            movement.CostPrice,
            invoiceLine?.UnitAmount,
            Math.Round((invoiceLine?.Discount ?? 0) * share, 2),
            Math.Round((invoiceLine?.Tax ?? 0) * share, 2),
            Math.Round(movement.InventoryValueAfter - movement.InventoryValueBefore, 2),
            DocumentKindOf(movement));
    }

    /// <summary>Which document a movement belongs to, for the viewer; null when there is nothing to open.</summary>
    private static string? DocumentKindOf(StockMovement movement)
    {
        if (!movement.SourceId.HasValue)
        {
            return null;
        }

        return movement.SourceType switch
        {
            "PurchaseInvoice" or "PurchaseInvoiceImport" => "PurchaseInvoice",
            "PurchaseReturn" or "PurchaseReturnReversal" => "PurchaseReturn",
            "SalesInvoice" or "SalesInvoiceImport" or "SalesExchange" or "SalesReturn" or "SalesInvoiceCancellation" => "SalesInvoice",
            _ => null
        };
    }

    /// <summary>
    /// One row per product: what came in by purchase, what went out by sale (both net of their returns,
    /// valued at the invoice line amounts), the current stock and the profit against stock cost.
    /// </summary>
    private static async Task<IResult> ProductHistoryAsync(
        HttpContext context,
        GarmetixDbContext db,
        StockLedgerService stockLedger,
        Guid? storeId,
        Guid? categoryId,
        string? brand,
        DateTime? from,
        DateTime? to,
        string? search,
        string? sort,
        bool descending = false,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 10, 200);
        var fromDate = from?.Date;
        var toExclusive = to?.Date.AddDays(1);

        var stocksQuery = WorkspaceScope.ApplyTo(db.Stocks.AsNoTracking(), context)
            .Where(stock => !stock.IsOFB)
            .Include(stock => stock.Product)
            .AsQueryable();
        if (storeId.HasValue)
        {
            stocksQuery = stocksQuery.Where(stock => stock.StoreId == storeId.Value);
        }

        if (categoryId.HasValue)
        {
            stocksQuery = stocksQuery.Where(stock => stock.Product != null && stock.Product.ProductCategoryId == categoryId.Value);
        }

        var brandName = brand?.Trim();
        if (!string.IsNullOrWhiteSpace(brandName))
        {
            var brandProductIds = await WorkspaceScope.ApplyTo(db.ProductDetails.AsNoTracking(), context)
                .Where(detail => detail.Brand != null && detail.Brand.ToLower() == brandName.ToLower())
                .Select(detail => detail.ProductId)
                .ToListAsync(cancellationToken);
            stocksQuery = stocksQuery.Where(stock => brandProductIds.Contains(stock.ProductId));
        }

        var term = search?.Trim();
        if (!string.IsNullOrWhiteSpace(term))
        {
            var like = $"%{term}%";
            stocksQuery = stocksQuery.Where(stock =>
                EF.Functions.ILike(stock.Barcode, like)
                || (stock.Product != null && EF.Functions.ILike(stock.Product.Name, like)));
        }

        var stocks = await stocksQuery.ToListAsync(cancellationToken);
        var productIds = stocks.Select(stock => stock.ProductId).Distinct().ToArray();

        var movementQuery = WorkspaceScope.ApplyTo(db.StockMovements.AsNoTracking(), context)
            .Where(movement => productIds.Contains(movement.ProductId));
        if (storeId.HasValue)
        {
            movementQuery = movementQuery.Where(movement => movement.StoreId == storeId.Value);
        }

        // Stock that was already there when the period starts is "opening", whatever put it there.
        var openingByProduct = fromDate.HasValue
            ? await movementQuery
                .Where(movement => movement.OnDate < fromDate.Value)
                .GroupBy(movement => movement.ProductId)
                .Select(group => new { ProductId = group.Key, Quantity = group.Sum(movement => movement.QuantityIn - movement.QuantityOut) })
                .ToDictionaryAsync(row => row.ProductId, row => row.Quantity, cancellationToken)
            : new Dictionary<Guid, decimal>();

        var periodQuery = movementQuery;
        if (fromDate.HasValue)
        {
            periodQuery = periodQuery.Where(movement => movement.OnDate >= fromDate.Value);
        }

        if (toExclusive.HasValue)
        {
            periodQuery = periodQuery.Where(movement => movement.OnDate < toExclusive.Value);
        }

        var movements = await periodQuery.ToListAsync(cancellationToken);

        var saleIds = movements
            .Where(movement => movement.SourceId.HasValue && movement.SourceType is "SalesInvoice" or "SalesInvoiceImport" or "SalesExchange" or "SalesReturn" or "SalesInvoiceCancellation")
            .Select(movement => movement.SourceId!.Value).Distinct().ToArray();
        var purchaseIds = movements
            .Where(movement => movement.SourceId.HasValue && movement.SourceType is "PurchaseInvoice" or "PurchaseInvoiceImport")
            .Select(movement => movement.SourceId!.Value).Distinct().ToArray();
        var saleLines = await BuildInvoiceLineLookupAsync(db, saleIds, cancellationToken);
        var purchaseLines = await BuildPurchaseLineLookupAsync(db, purchaseIds, cancellationToken);

        var movementsByProduct = movements.ToLookup(movement => movement.ProductId);
        var snapshots = await stockLedger.GetSnapshotsAsync(stocks, cancellationToken);
        var stocksByProduct = stocks.GroupBy(stock => stock.ProductId).ToDictionary(group => group.Key, group => group.ToList());

        var rows = new List<ProductHistoryRowDto>();
        foreach (var (productId, productStocks) in stocksByProduct)
        {
            var first = productStocks[0];
            var name = first.Product?.Name ?? first.Barcode;
            var history = movementsByProduct[productId]
                .Select(movement => ToHistoryRow(movement, name, saleLines, purchaseLines))
                .ToList();

            var purchasedIn = history.Where(IsPurchaseInRow).ToList();
            var purchaseReturns = history.Where(IsPurchaseReturnRow).ToList();
            var soldOut = history.Where(IsSaleOutRow).ToList();
            var saleReturns = history.Where(IsSalesReturnRow).ToList();

            var purchasedQuantity = purchasedIn.Sum(row => row.QuantityIn) - purchaseReturns.Sum(row => row.QuantityOut - row.QuantityIn);
            var soldQuantity = soldOut.Sum(row => row.QuantityOut) - saleReturns.Sum(row => row.QuantityIn);
            var purchaseValue = purchasedIn.Sum(row => Math.Round(row.UnitCost * row.QuantityIn, 2)) - purchaseReturns.Sum(row => row.QuantityOut > 0 ? row.CostAmount : -row.CostAmount);
            var soldValue = soldOut.Sum(row => row.SalesAmount ?? 0) - saleReturns.Sum(row => row.SalesAmount ?? 0);
            var costOfGoodsSold = soldOut.Sum(row => row.CostAmount) - saleReturns.Sum(row => row.CostAmount);
            var profit = history.Sum(row => row.ProfitOrLoss);

            var current = productStocks.Sum(stock => snapshots.TryGetValue(stock.Id, out var snapshot) ? snapshot.Quantity : 0m);
            var value = productStocks.Sum(stock => snapshots.TryGetValue(stock.Id, out var snapshot) ? snapshot.InventoryValue : 0m);
            var opening = openingByProduct.GetValueOrDefault(productId);
            var counted = purchasedQuantity - soldQuantity;
            // Whatever is neither purchase nor sale (opening entries, stock operations, adjustments).
            var other = history.Sum(row => row.QuantityIn - row.QuantityOut) - counted;

            if (history.Count == 0 && opening == 0 && current == 0)
            {
                continue;
            }

            rows.Add(new ProductHistoryRowDto(
                productId,
                name,
                productStocks.Count == 1 ? first.Barcode : string.Join(", ", productStocks.Select(stock => stock.Barcode).Distinct().Take(3)),
                opening,
                purchasedQuantity,
                soldQuantity,
                other,
                current,
                Math.Round(purchaseValue, 2),
                Math.Round(soldValue, 2),
                Math.Round(costOfGoodsSold, 2),
                Math.Round(profit, 2),
                Math.Round(value, 2),
                history.Count == 0 ? null : history.Max(row => row.OnDate),
                history.Count));
        }

        IEnumerable<ProductHistoryRowDto> ordered = (sort?.ToLowerInvariant()) switch
        {
            "purchased" => descending ? rows.OrderByDescending(row => row.PurchasedQuantity) : rows.OrderBy(row => row.PurchasedQuantity),
            "sold" => descending ? rows.OrderByDescending(row => row.SoldQuantity) : rows.OrderBy(row => row.SoldQuantity),
            "current" => descending ? rows.OrderByDescending(row => row.CurrentQuantity) : rows.OrderBy(row => row.CurrentQuantity),
            "purchasevalue" => descending ? rows.OrderByDescending(row => row.PurchaseValue) : rows.OrderBy(row => row.PurchaseValue),
            "soldvalue" => descending ? rows.OrderByDescending(row => row.SoldValue) : rows.OrderBy(row => row.SoldValue),
            "profit" => descending ? rows.OrderByDescending(row => row.ProfitOrLoss) : rows.OrderBy(row => row.ProfitOrLoss),
            "stockvalue" => descending ? rows.OrderByDescending(row => row.StockValue) : rows.OrderBy(row => row.StockValue),
            _ => descending ? rows.OrderByDescending(row => row.ProductName) : rows.OrderBy(row => row.ProductName)
        };

        return Results.Ok(new ProductHistoryListDto(
            fromDate,
            to?.Date,
            rows.Count,
            page,
            pageSize,
            rows.Sum(row => row.PurchasedQuantity),
            rows.Sum(row => row.SoldQuantity),
            rows.Sum(row => row.CurrentQuantity),
            rows.Sum(row => row.PurchaseValue),
            rows.Sum(row => row.SoldValue),
            rows.Sum(row => row.ProfitOrLoss),
            rows.Sum(row => row.StockValue),
            ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList()));
    }

    private sealed record MovementLineAmount(decimal Quantity, decimal Amount, decimal Discount = 0, decimal Tax = 0)
    {
        public decimal UnitAmount => Quantity > 0 ? Math.Round(Amount / Quantity, 4) : 0;
    }

    private static async Task<Dictionary<string, MovementLineAmount>> BuildInvoiceLineLookupAsync(
        GarmetixDbContext db,
        Guid[] invoiceIds,
        CancellationToken cancellationToken)
    {
        if (invoiceIds.Length == 0)
        {
            return new Dictionary<string, MovementLineAmount>();
        }

        var rows = await db.InvoiceItems.AsNoTracking()
            .Where(item => invoiceIds.Contains(item.InvoiceId))
            .GroupBy(item => new { item.InvoiceId, item.ProductId, item.Barcode })
            .Select(group => new
            {
                group.Key.InvoiceId,
                group.Key.ProductId,
                group.Key.Barcode,
                Quantity = group.Sum(item => item.BilledQuantity),
                Amount = group.Sum(item => item.Amount),
                Discount = group.Sum(item => item.DiscountAmount * item.BilledQuantity),
                Tax = group.Sum(item => item.TaxAmount)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            row => MovementLineKey(row.InvoiceId, row.ProductId, row.Barcode),
            row => new MovementLineAmount(row.Quantity, row.Amount, row.Discount, row.Tax));
    }

    private static async Task<Dictionary<string, MovementLineAmount>> BuildPurchaseLineLookupAsync(
        GarmetixDbContext db,
        Guid[] invoiceIds,
        CancellationToken cancellationToken)
    {
        if (invoiceIds.Length == 0)
        {
            return new Dictionary<string, MovementLineAmount>();
        }

        var rows = await db.PurchaseInvoiceItems.AsNoTracking()
            .Where(item => invoiceIds.Contains(item.InvoiceId))
            .GroupBy(item => new { item.InvoiceId, item.ProductId, item.Barcode })
            .Select(group => new
            {
                group.Key.InvoiceId,
                group.Key.ProductId,
                group.Key.Barcode,
                Quantity = group.Sum(item => item.BilledQuantity),
                Amount = group.Sum(item => item.Amount),
                Discount = group.Sum(item => item.DiscountAmount),
                Tax = group.Sum(item => item.TaxAmount)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            row => MovementLineKey(row.InvoiceId, row.ProductId, row.Barcode),
            row => new MovementLineAmount(row.Quantity, row.Amount, row.Discount, row.Tax));
    }

    private static string MovementLineKey(Guid? sourceId, Guid productId, string? barcode) => $"{sourceId:N}|{productId:N}|{(barcode ?? string.Empty).Trim()}";

    private static bool IsSaleMovement(StockMovement movement) =>
        movement.SourceType is "SalesInvoice" or "SalesInvoiceImport" or "SalesExchange" or "NonGstSale"
        || movement.MovementType.Contains("SaleOut", StringComparison.OrdinalIgnoreCase)
        || movement.MovementType.Contains("ExchangeSaleOut", StringComparison.OrdinalIgnoreCase);

    private static string MovementDirection(StockMovement movement)
    {
        if (movement.QuantityIn > 0 && movement.QuantityOut <= 0)
        {
            return "In";
        }

        if (movement.QuantityOut > 0 && movement.QuantityIn <= 0)
        {
            return "Out";
        }

        return "Adjustment";
    }

    private static string MovementLabel(StockMovement movement)
    {
        if (movement.SourceType == "PurchaseInvoice" || movement.MovementType.Contains("PurchaseIn", StringComparison.OrdinalIgnoreCase)) return "Purchase inward";
        if (movement.SourceType == "PurchaseReturn" || movement.MovementType.Contains("PurchaseReturn", StringComparison.OrdinalIgnoreCase)) return "Purchase return";
        if (movement.SourceType == "SalesInvoice" || movement.MovementType.Contains("SaleOut", StringComparison.OrdinalIgnoreCase)) return "Sale";
        if (movement.SourceType == "SalesReturn" || movement.MovementType.Contains("SalesReturn", StringComparison.OrdinalIgnoreCase)) return "Sale return";
        if (movement.SourceType == "SalesInvoiceCancellation" || movement.MovementType == "SalesCancellationIn") return "Sale cancelled";
        if (movement.MovementType.Contains("Opening", StringComparison.OrdinalIgnoreCase)) return "Opening stock";
        if (movement.SourceType == "StockOperationDocument") return "Stock operation";
        return string.IsNullOrWhiteSpace(movement.MovementType) ? "Movement" : movement.MovementType;
    }


    private static bool IsPurchaseInRow(StockMovementHistoryRowDto row) =>
        (row.SourceType is "PurchaseInvoice" or "PurchaseInvoiceImport" || row.MovementType.Contains("Purchase", StringComparison.OrdinalIgnoreCase))
        && row.QuantityIn > 0
        && !IsPurchaseReturnRow(row);

    private static bool IsPurchaseReturnRow(StockMovementHistoryRowDto row) =>
        row.SourceType == "PurchaseReturn" || row.MovementType.Contains("PurchaseReturn", StringComparison.OrdinalIgnoreCase);

    private static bool IsSaleOutRow(StockMovementHistoryRowDto row) =>
        (row.SourceType is "SalesInvoice" or "SalesInvoiceImport" or "SalesExchange" || row.MovementType.Contains("SaleOut", StringComparison.OrdinalIgnoreCase))
        && row.QuantityOut > 0;

    private static bool IsSalesReturnRow(StockMovementHistoryRowDto row) =>
        row.SourceType is "SalesReturn" or "SalesInvoiceCancellation" || row.MovementType.Contains("SalesReturn", StringComparison.OrdinalIgnoreCase) || row.MovementType == "SalesCancellationIn";

    private static IReadOnlyList<StockReportBucketDto> Buckets(
        IReadOnlyList<StockReportRowDto> rows,
        IEnumerable<string> order,
        Func<StockReportRowDto, string> selector)
    {
        return order.Select(label =>
        {
            var bucketRows = rows.Where(row => selector(row) == label).ToList();
            return new StockReportBucketDto(
                label,
                bucketRows.Count,
                bucketRows.Sum(row => row.LedgerQuantity),
                bucketRows.Sum(row => row.InventoryValue));
        }).ToList();
    }
}
