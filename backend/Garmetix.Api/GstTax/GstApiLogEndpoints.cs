using Garmetix.Api.Auth;
using Garmetix.Api.Database;
using Garmetix.Core.Models.GstTax;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Garmetix.Api.GstTax;

/// <summary>
/// The GST API call log (spec sections 5.12 and 10.12). Admin/Owner only: provider calls are platform
/// configuration, and the rows carry no company or store of their own to limit them by. Every text field is
/// redacted again on the way out.
/// </summary>
public static class GstApiLogEndpoints
{
    private const int MinimumRetentionDays = 7;

    public static RouteGroupBuilder MapGstApiLogEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/gst/api-logs")
            .WithTags("GST & Taxes - API Logs")
            .RequireAuthorization(GarmetixPolicies.Admin);

        group.MapGet("", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapDelete("/cleanup", CleanupAsync);
        return group;
    }

    private static async Task<IResult> ListAsync(
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken,
        Guid? providerId = null,
        string? featureCode = null,
        bool? success = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? gstin = null,
        string? hsnCode = null,
        string? errorCode = null,
        string? invoice = null,
        int page = 1,
        int pageSize = 50)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 200);

        var query = db.GstApiCallLogs.AsNoTracking();
        if (providerId.HasValue && providerId.Value != Guid.Empty)
        {
            query = query.Where(l => l.ProviderId == providerId);
        }

        if (!string.IsNullOrWhiteSpace(featureCode))
        {
            query = query.Where(l => l.FeatureCode == featureCode);
        }

        if (success.HasValue)
        {
            query = query.Where(l => l.IsSuccess == success.Value);
        }

        // Either end of the range may be left open. CreatedAt is stored in server local time.
        if (fromDate.HasValue)
        {
            var from = fromDate.Value.Date;
            query = query.Where(l => l.CreatedAt >= from);
        }

        if (toDate.HasValue)
        {
            var toExclusive = toDate.Value.Date.AddDays(1);
            query = query.Where(l => l.CreatedAt < toExclusive);
        }

        if (!string.IsNullOrWhiteSpace(gstin))
        {
            var term = gstin.Trim().ToUpperInvariant();
            query = query.Where(l => l.Gstin != null && l.Gstin.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(hsnCode))
        {
            var term = hsnCode.Trim();
            query = query.Where(l => l.HsnCode != null && l.HsnCode.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(errorCode))
        {
            var term = errorCode.Trim();
            query = query.Where(l => l.ErrorCode != null && l.ErrorCode.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(invoice))
        {
            var term = invoice.Trim();
            var saleIds = db.SalesInvoices.Where(i => i.InvoiceNumber.Contains(term)).Select(i => i.Id);
            var purchaseIds = db.PurchaseInvoices.Where(i => i.InvoiceNumber.Contains(term) || i.InwardNumber.Contains(term)).Select(i => i.Id);
            query = query.Where(l =>
                (l.InvoiceId != null && saleIds.Contains(l.InvoiceId.Value)) ||
                (l.PurchaseInvoiceId != null && purchaseIds.Contains(l.PurchaseInvoiceId.Value)));
        }

        var total = await query.CountAsync(cancellationToken);
        var failed = await query.CountAsync(l => !l.IsSuccess, cancellationToken);
        var rows = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = await ToDtosAsync(db, rows, includeDetail: false, cancellationToken);
        return Results.Ok(new GstApiLogPageDto(total, failed, page, pageSize, items));
    }

    private static async Task<IResult> GetAsync(Guid id, GarmetixDbContext db, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var row = await db.GstApiCallLogs.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (row is null)
        {
            return Results.NotFound(new { message = "Log entry not found." });
        }

        var dtos = await ToDtosAsync(db, [row], includeDetail: true, cancellationToken);
        return Results.Ok(dtos[0]);
    }

    private static async Task<IResult> CleanupAsync(
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken,
        int olderThanDays = 90)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);
        if (olderThanDays < MinimumRetentionDays)
        {
            return Results.BadRequest(new { message = $"Logs from the last {MinimumRetentionDays} days cannot be deleted." });
        }

        var cutoff = DateTime.Today.AddDays(-olderThanDays);
        var deleted = await db.GstApiCallLogs.Where(l => l.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        return Results.Ok(new { message = $"{deleted} log entries older than {olderThanDays} days were deleted.", deleted });
    }

    private static async Task<IReadOnlyList<GstApiLogDto>> ToDtosAsync(GarmetixDbContext db, IReadOnlyList<GstApiCallLog> rows, bool includeDetail, CancellationToken cancellationToken)
    {
        var providerIds = rows.Where(r => r.ProviderId.HasValue).Select(r => r.ProviderId!.Value).Distinct().ToList();
        var providerNames = await db.GstApiProviders.AsNoTracking()
            .Where(p => providerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.ProviderName, cancellationToken);

        var saleIds = rows.Where(r => r.InvoiceId.HasValue).Select(r => r.InvoiceId!.Value).Distinct().ToList();
        var purchaseIds = rows.Where(r => r.PurchaseInvoiceId.HasValue).Select(r => r.PurchaseInvoiceId!.Value).Distinct().ToList();
        var saleNumbers = await db.SalesInvoices.AsNoTracking()
            .Where(i => saleIds.Contains(i.Id))
            .Select(i => new { i.Id, i.InvoiceNumber })
            .ToDictionaryAsync(i => (Guid)i.Id, i => i.InvoiceNumber, cancellationToken);
        var purchaseNumbers = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => purchaseIds.Contains(i.Id))
            .Select(i => new { i.Id, i.InvoiceNumber })
            .ToDictionaryAsync(i => (Guid)i.Id, i => i.InvoiceNumber, cancellationToken);

        return rows.Select(r => new GstApiLogDto(
            r.Id,
            r.CreatedAt,
            r.ProviderId,
            r.ProviderId.HasValue ? providerNames.GetValueOrDefault(r.ProviderId.Value) ?? "(deleted provider)" : "-",
            r.FeatureCode,
            r.IsSuccess,
            r.DurationMs,
            r.Gstin,
            r.HsnCode,
            r.InvoiceId.HasValue ? saleNumbers.GetValueOrDefault(r.InvoiceId.Value)
                : r.PurchaseInvoiceId.HasValue ? purchaseNumbers.GetValueOrDefault(r.PurchaseInvoiceId.Value) : null,
            r.ErrorCode,
            GstLogRedaction.Redact(r.ErrorMessage),
            r.RequestMethod,
            r.ResponseStatusCode,
            includeDetail ? GstLogRedaction.Redact(r.RequestUrl) : null,
            includeDetail ? GstLogRedaction.Redact(r.RequestPayloadJson) : null,
            includeDetail ? GstLogRedaction.Redact(r.ResponsePayloadJson) : null)).ToList();
    }

    private static async Task EnsureStorageAsync(GarmetixDbContext db, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
        => await DatabaseSchemaRepairService.RepairGstTaxStorageAsync(db, loggerFactory.CreateLogger("GstTaxStorageRepair"), cancellationToken);
}

public sealed record GstApiLogPageDto(int Total, int FailedCount, int Page, int PageSize, IReadOnlyList<GstApiLogDto> Items);

public sealed record GstApiLogDto(
    Guid Id,
    DateTime CreatedAt,
    Guid? ProviderId,
    string ProviderName,
    string FeatureCode,
    bool IsSuccess,
    int? DurationMs,
    string? Gstin,
    string? HsnCode,
    string? InvoiceNumber,
    string? ErrorCode,
    string? ErrorMessage,
    string? RequestMethod,
    int? ResponseStatusCode,
    string? RequestUrl,
    string? RequestPayloadJson,
    string? ResponsePayloadJson);
