using System.Globalization;
using System.Text;
using Garmetix.Api.Auth;
using Garmetix.Api.Database;
using Garmetix.Api.GstReturns;
using Garmetix.Core.Models.GstTax;
using Garmetix.Core.Models.Inventory;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Garmetix.Api.GstTax;

/// <summary>
/// Local HSN/SAC master - the first-class, API-independent source used for daily billing (spec section 1.5/6.4).
/// Bulk import accepts CSV or an .xlsx workbook (first worksheet); see <see cref="GstHsnImportParser"/>.
/// </summary>
public static class GstHsnEndpoints
{
    private static readonly string[] CsvHeader =
    [
        "HsnCode", "CodeType", "ChapterCode", "Description", "TechnicalDescription", "CommonTradeDescription",
        "DefaultUqc", "DefaultGstRate", "CgstRate", "SgstRate", "IgstRate", "CessRate", "Source", "IsActive"
    ];

    private const long MaxUploadBytes = 10 * 1024 * 1024;
    private static readonly string[] RateColumns = ["DefaultGstRate", "CgstRate", "SgstRate", "IgstRate", "CessRate"];

    public static RouteGroupBuilder MapGstHsnEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/gst/hsn")
            .WithTags("GST & Taxes - HSN Master")
            .RequireAuthorization(GarmetixPolicies.Gst);

        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync).RequireAuthorization(GarmetixPolicies.Edit);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(GarmetixPolicies.Edit);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(GarmetixPolicies.Delete);
        group.MapPost("/search", SearchAsync);
        group.MapPost("/bulk-status", BulkStatusAsync).RequireAuthorization(GarmetixPolicies.Edit);
        group.MapGet("/template", DownloadTemplate);
        group.MapPost("/import", ImportAsync).RequireAuthorization(GarmetixPolicies.Edit).DisableAntiforgery();
        group.MapPost("/import-csv", ImportAsync).RequireAuthorization(GarmetixPolicies.Edit).DisableAntiforgery(); // earlier name

        return group;
    }

    private static async Task EnsureStorageAsync(GarmetixDbContext db, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        await DatabaseSchemaRepairService.RepairGstTaxStorageAsync(db, loggerFactory.CreateLogger("GstTaxStorageRepair"), cancellationToken);
    }

    private static async Task<IResult> ListAsync(
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken,
        string? hsnCode = null,
        string? description = null,
        string? codeType = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = 50)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var query = db.GstHsnMasters.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(hsnCode))
        {
            query = query.Where(h => h.HsnCode.Contains(hsnCode));
        }
        if (!string.IsNullOrWhiteSpace(description))
        {
            var term = description.ToLower();
            query = query.Where(h =>
                (h.Description != null && h.Description.ToLower().Contains(term)) ||
                (h.CommonTradeDescription != null && h.CommonTradeDescription.ToLower().Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(codeType))
        {
            query = query.Where(h => h.CodeType == codeType);
        }
        if (isActive.HasValue)
        {
            query = query.Where(h => h.IsActive == isActive.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(h => h.HsnCode)
            .Skip(Math.Max(0, (page - 1) * Math.Clamp(pageSize, 1, 500)))
            .Take(Math.Clamp(pageSize, 1, 500))
            .ToListAsync(cancellationToken);

        var codes = rows.Select(h => h.HsnCode).ToArray();
        var mappingCounts = await db.Products.AsNoTracking()
            .Where(p => !p.Deleted && p.HSNCode != null && codes.Contains(p.HSNCode))
            .GroupBy(p => p.HSNCode)
            .Select(g => new { HsnCode = g.Key!, Count = g.Count() })
            .ToDictionaryAsync(x => x.HsnCode, x => x.Count, cancellationToken);

        var result = rows.Select(h => ToRowDto(h, mappingCounts.GetValueOrDefault(h.HsnCode, 0)));
        return Results.Ok(new { total, page, pageSize, items = result });
    }

    private static async Task<IResult> SearchAsync(
        GstHsnSearchRequest request,
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var term = (request.Query ?? string.Empty).Trim();
        var query = db.GstHsnMasters.AsNoTracking().Where(h => h.IsActive);

        if (request.GoodsOnly)
        {
            query = query.Where(h => h.CodeType == "Goods");
        }
        else if (request.ServicesOnly)
        {
            query = query.Where(h => h.CodeType == "Service");
        }

        if (!string.IsNullOrEmpty(term))
        {
            var lower = term.ToLower();
            query = query.Where(h =>
                h.HsnCode.Contains(term) ||
                (h.Description != null && h.Description.ToLower().Contains(lower)) ||
                (h.CommonTradeDescription != null && h.CommonTradeDescription.ToLower().Contains(lower)));
        }

        var rows = await query.OrderBy(h => h.HsnCode).Take(20).ToListAsync(cancellationToken);
        return Results.Ok(rows.Select(h => ToRowDto(h, 0)));
    }

    private static async Task<IResult> CreateAsync(
        GstHsnSaveRequest request,
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var validation = Validate(request);
        if (validation is not null)
        {
            return Results.BadRequest(new { message = validation });
        }

        if (await db.GstHsnMasters.AsNoTracking().AnyAsync(h => h.HsnCode == request.HsnCode.Trim(), cancellationToken))
        {
            return Results.Conflict(new { message = $"HSN/SAC code '{request.HsnCode}' already exists." });
        }

        var entity = FromRequest(new GstHsnMaster(), request);
        db.GstHsnMasters.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToRowDto(entity, 0));
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        GstHsnSaveRequest request,
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var validation = Validate(request);
        if (validation is not null)
        {
            return Results.BadRequest(new { message = validation });
        }

        var entity = await db.GstHsnMasters.FirstOrDefaultAsync(h => h.Id == id, cancellationToken);
        if (entity is null)
        {
            return Results.NotFound(new { message = "HSN/SAC entry not found." });
        }

        if (await db.GstHsnMasters.AsNoTracking().AnyAsync(h => h.Id != id && h.HsnCode == request.HsnCode.Trim(), cancellationToken))
        {
            return Results.Conflict(new { message = $"HSN/SAC code '{request.HsnCode}' already exists." });
        }

        FromRequest(entity, request);
        entity.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var count = await db.Products.AsNoTracking().CountAsync(p => !p.Deleted && p.HSNCode == entity.HsnCode, cancellationToken);
        return Results.Ok(ToRowDto(entity, count));
    }

    private static async Task<IResult> DeleteAsync(Guid id, GarmetixDbContext db, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var entity = await db.GstHsnMasters.FirstOrDefaultAsync(h => h.Id == id, cancellationToken);
        if (entity is null)
        {
            return Results.NotFound(new { message = "HSN/SAC entry not found." });
        }

        db.GstHsnMasters.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { message = "HSN/SAC entry deleted." });
    }

    private static async Task<IResult> BulkStatusAsync(
        GstHsnBulkStatusRequest request,
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        var rows = await db.GstHsnMasters.Where(h => request.Ids.Contains(h.Id)).ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            row.IsActive = request.IsActive;
            row.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { message = $"{rows.Count} HSN/SAC entries updated.", updated = rows.Count });
    }

    private static IResult DownloadTemplate(string? format = null)
    {
        string[] sample = ["6203", "Goods", "62", "Men's suits, jackets etc", "", "", "PCS", "5", "2.5", "2.5", "5", "0", "GST Import Template", "true"];
        if (string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase))
        {
            var workbook = SimpleXlsxBuilder.Build([new XlsxSheet("HSN SAC", CsvHeader, [sample])]);
            return Results.File(workbook, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "garmetix-hsn-import-template.xlsx");
        }

        var csv = string.Join(",", CsvHeader) + "\n" +
                  string.Join(",", sample.Select(v => v.Contains(',') ? $"\"{v}\"" : v)) + "\n";
        return Results.File(Encoding.UTF8.GetBytes(csv), "text/csv", "garmetix-hsn-import-template.csv");
    }

    private static async Task<IResult> ImportAsync(
        HttpRequest httpRequest,
        GarmetixDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        await EnsureStorageAsync(db, loggerFactory, cancellationToken);

        if (!httpRequest.HasFormContentType)
        {
            return Results.BadRequest(new { message = "Upload the file as multipart/form-data with field name 'file'." });
        }

        var form = await httpRequest.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
        {
            return Results.BadRequest(new { message = "No file uploaded." });
        }

        if (file.Length > MaxUploadBytes)
        {
            return Results.BadRequest(new { message = "The file is larger than 10 MB. Split it into smaller files." });
        }

        GstImportSheet sheet;
        try
        {
            await using var stream = file.OpenReadStream();
            sheet = GstHsnImportParser.Parse(stream);
        }
        catch (InvalidDataException ex)
        {
            return Results.BadRequest(new { message = ex.Message });
        }

        if (!sheet.Headers.Contains("HsnCode", StringComparer.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { message = "The first row must hold the column names, including HsnCode. Download the template to see them." });
        }

        var errors = new List<string>();
        int rowsRead = 0, created = 0, updated = 0, skipped = 0;
        // Rows are saved together at the end, so a database lookup cannot see a code added earlier in this file.
        var codesInFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (lineNumber, row) in sheet.Rows)
        {
            rowsRead++;
            var hsnCode = row.GetValueOrDefault("HsnCode", "").Trim();
            if (string.IsNullOrEmpty(hsnCode))
            {
                skipped++;
                errors.Add($"Line {lineNumber}: missing HsnCode.");
                continue;
            }

            // A rate that cannot be read must not be saved as "no rate".
            var rates = new Dictionary<string, decimal?>();
            string? badRate = null;
            foreach (var column in RateColumns)
            {
                if (!TryParseRate(row.GetValueOrDefault(column), out var rate))
                {
                    badRate = $"Line {lineNumber}: {column} '{row.GetValueOrDefault(column)}' is not a rate between 0 and 500; this row was skipped.";
                    break;
                }

                rates[column] = rate;
            }

            if (badRate is not null)
            {
                skipped++;
                errors.Add(badRate);
                continue;
            }

            if (!codesInFile.TryAdd(hsnCode, lineNumber))
            {
                skipped++;
                errors.Add($"Line {lineNumber}: HsnCode '{hsnCode}' already appears on line {codesInFile[hsnCode]}; this row was skipped.");
                continue;
            }

            var entity = await db.GstHsnMasters.FirstOrDefaultAsync(h => h.HsnCode == hsnCode, cancellationToken);
            var isNew = entity is null;
            entity ??= new GstHsnMaster { HsnCode = hsnCode };

            entity.CodeType = NonEmptyOr(row.GetValueOrDefault("CodeType"), "Goods");
            entity.ChapterCode = NullIfEmpty(row.GetValueOrDefault("ChapterCode"));
            entity.Description = NullIfEmpty(row.GetValueOrDefault("Description"));
            entity.TechnicalDescription = NullIfEmpty(row.GetValueOrDefault("TechnicalDescription"));
            entity.CommonTradeDescription = NullIfEmpty(row.GetValueOrDefault("CommonTradeDescription"));
            entity.DefaultUqc = NullIfEmpty(row.GetValueOrDefault("DefaultUqc"));
            entity.DefaultGstRate = rates["DefaultGstRate"];
            entity.CgstRate = rates["CgstRate"];
            entity.SgstRate = rates["SgstRate"];
            entity.IgstRate = rates["IgstRate"];
            entity.CessRate = rates["CessRate"];
            entity.Source = NullIfEmpty(row.GetValueOrDefault("Source")) ?? "File Import";
            entity.IsActive = !string.Equals(row.GetValueOrDefault("IsActive"), "false", StringComparison.OrdinalIgnoreCase);

            if (isNew)
            {
                db.GstHsnMasters.Add(entity);
                created++;
            }
            else
            {
                entity.UpdatedAt = DateTime.UtcNow;
                updated++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new GstHsnImportResultDto(rowsRead, created, updated, skipped, errors));
    }

    private static bool TryParseRate(string? value, out decimal? rate)
    {
        rate = null;
        var text = value?.Trim().TrimEnd('%').Trim();
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) || parsed is < 0m or > 500m)
        {
            return false;
        }

        rate = parsed;
        return true;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string NonEmptyOr(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string? Validate(GstHsnSaveRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.HsnCode))
        {
            return "HSN/SAC code is required.";
        }

        if (request.CodeType != "Goods" && request.CodeType != "Service")
        {
            return "Code type must be 'Goods' or 'Service'.";
        }

        return null;
    }

    private static GstHsnMaster FromRequest(GstHsnMaster entity, GstHsnSaveRequest request)
    {
        entity.HsnCode = request.HsnCode.Trim();
        entity.CodeType = request.CodeType;
        entity.ChapterCode = request.ChapterCode;
        entity.Description = request.Description;
        entity.TechnicalDescription = request.TechnicalDescription;
        entity.CommonTradeDescription = request.CommonTradeDescription;
        entity.DefaultUqc = request.DefaultUqc;
        entity.DefaultGstRate = request.DefaultGstRate;
        entity.CgstRate = request.CgstRate;
        entity.SgstRate = request.SgstRate;
        entity.IgstRate = request.IgstRate;
        entity.CessRate = request.CessRate;
        entity.EffectiveFrom = request.EffectiveFrom;
        entity.EffectiveTo = request.EffectiveTo;
        entity.Source = request.Source;
        entity.IsActive = request.IsActive;
        return entity;
    }

    private static GstHsnRowDto ToRowDto(GstHsnMaster h, int mappingCount) => new(
        h.Id, h.HsnCode, h.CodeType, h.ChapterCode, h.Description, h.TechnicalDescription, h.CommonTradeDescription,
        h.DefaultUqc, h.DefaultGstRate, h.CgstRate, h.SgstRate, h.IgstRate, h.CessRate, h.EffectiveFrom, h.EffectiveTo,
        h.Source, h.IsActive, mappingCount);
}
