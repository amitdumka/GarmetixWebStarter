using Microsoft.AspNetCore.RateLimiting;
using Garmetix.Core.Models.Accounting;
using Garmetix.Core.Models.Authentication;
using Garmetix.Core.Models.HRM;
using Garmetix.Core.Models.Inventory;
using Garmetix.Core.Models.Stores;
using Garmetix.Core.Models.Base;
using Garmetix.Api.Audit;
using Garmetix.Api.AppInfo;
using Garmetix.Api.Assistant;
using Garmetix.Api.Auth;
using Garmetix.Api.Attendance;
using Garmetix.Api.Attendance.Services;
using Garmetix.Api.Accounting;
using Garmetix.Api.Automation;
using Garmetix.Api.Backup;
using Garmetix.Api.BankReconciliation;
using Garmetix.Api.Commercial;
using Garmetix.Api.Closeout;
using Garmetix.Api.Customers;
using Garmetix.Api.Billing;
using Garmetix.Api.Database;
using Garmetix.Api.DayBook;
using Garmetix.Api.DotMatrix;
using Garmetix.Api.Dashboard;
using Garmetix.Api.FinalAccounts;
using Garmetix.Api.Hr;
using Garmetix.Api.GstReturns;
using Garmetix.Api.Communication;
using Garmetix.Api.GstTax;
using Garmetix.Api.Gstin;
using Microsoft.AspNetCore.DataProtection;
using Garmetix.Api.GoodsReturn;
using Garmetix.Api.ImportExport;
using Garmetix.Api.Licensing;
using Garmetix.Api.Messages;
using Garmetix.Api.Marketing;
using Garmetix.Api.Inventory;
using Garmetix.Api.InvoiceReplacement;
using Garmetix.Api.OffBook;
using Garmetix.Api.Onboarding;
using Garmetix.Api.Swalekha;
using Garmetix.Api.Configuration;
using Garmetix.Api.Numbering;
using Garmetix.Api.NonGstGoods;
using Garmetix.Api.Payroll;
using Garmetix.Api.Purchase;
using Garmetix.Api.PurchaseImport;
using Garmetix.Api.ProductLookup;
using Garmetix.Api.PriceTags;
using Garmetix.Api.Production;
using Garmetix.Api.Release;
using Garmetix.Api.Reports;
using Garmetix.Api.Setup;
using Garmetix.Api.Tailoring;
using Garmetix.Api.Testing;
using Garmetix.Api.Seeds;
using Garmetix.Api.StoreDay;
using Garmetix.Api.Validation;
using Garmetix.Api.SecondarySync;
using Garmetix.Api.SaleImport;
using Garmetix.Api.Workspace;
using Garmetix.Core.Enums;
using Garmetix.Infrastructure;
using Garmetix.Infrastructure.Data;
using Garmetix.Models.DayOperations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Data;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var configuredCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
var configuredCorsOriginsCsv = builder.Configuration["Cors:AllowedOriginsCsv"] ?? string.Empty;
var corsOrigins = configuredCorsOrigins
    .Concat(configuredCorsOriginsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

if (corsOrigins.Length == 0)
{
    corsOrigins = ["http://localhost:3000"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
        policy.WithOrigins(corsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is missing.");

builder.Services.AddGarmetixInfrastructure(connectionString);

// Swalekha (Personal & Personal Finance) is a fully isolated module with its own database -
// a deliberate, explicitly-approved exception to this project's "one shared database" rule,
// scoped to this module only. Same shared API process, separate Postgres database.
var swalekhaConnectionString = builder.Configuration.GetConnectionString("Swalekha")
    ?? throw new InvalidOperationException("Connection string 'Swalekha' is missing.");
builder.Services.AddDbContext<SwalekhaDbContext>(options => options.UseNpgsql(swalekhaConnectionString));
builder.Services.AddScoped<SwalekhaOwnerContext>();

// Configuration & Settings pages - another deliberate, separate database (garmetix_config_db),
// same isolation rationale as Swalekha's. Secure central store for the env-var configuration
// previously only editable by hand-editing files on disk, plus free-form client settings.
var configConnectionString = builder.Configuration.GetConnectionString("GarmetixConfig")
    ?? throw new InvalidOperationException("Connection string 'GarmetixConfig' is missing.");
builder.Services.AddDbContext<GarmetixConfigDbContext>(options => options.UseNpgsql(configConnectionString));

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<PasswordResetTokenService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<LicenseOptions>(builder.Configuration.GetSection("License"));
builder.Services.Configure<Garmetix.Api.Licensing.SaaSOptions>(builder.Configuration.GetSection("SaaS"));
builder.Services.AddSingleton<LicenseActivationService>();
builder.Services.Configure<PasswordResetOptions>(builder.Configuration.GetSection("PasswordReset"));
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<PasswordResetEmailService>();
builder.Services.AddScoped<MonthlyAttendanceService>();
builder.Services.AddScoped<PayrollService>();
builder.Services.AddScoped<PayrollFinalizationService>();
builder.Services.Configure<AttendanceFingerprintOptions>(builder.Configuration.GetSection("AttendanceFingerprint"));
builder.Services.AddScoped<IAttendanceRuleEngine, AttendanceRuleEngine>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<IAttendanceSyncService, AttendanceSyncService>();
builder.Services.AddScoped<IBiometricEnrollmentService, BiometricEnrollmentService>();
builder.Services.AddScoped<IAttendancePhotoProofService, AttendancePhotoProofService>();
builder.Services.AddScoped<AccountingPostingService>();
builder.Services.AddScoped<SystemDefaultsService>();
builder.Services.AddScoped<Garmetix.Api.Licensing.SaaSValidationService>();
builder.Services.AddScoped<DocumentNumberService>();
builder.Services.AddScoped<StockLedgerService>();
builder.Services.AddScoped<SalesInvoiceHardDeleteService>();
builder.Services.AddScoped<SalesInvoiceEditService>();
builder.Services.AddScoped<ApplicationMessageLogService>();
builder.Services.AddScoped<DigitalBillCrmService>();
builder.Services.AddScoped<DigitalBillWhatsAppService>();
builder.Services.AddScoped<PurchaseInvoiceImportService>();
builder.Services.AddScoped<VyaparSaleImportService>();
builder.Services.AddScoped<VyaparCreditNoteImportService>();
builder.Services.Configure<FinalAccountsOptions>(builder.Configuration.GetSection("FinalAccounts"));
builder.Services.AddScoped<FinalAccountsSettingsService>();
builder.Services.AddScoped<FinalAccountsCatalogService>();
builder.Services.AddScoped<FinalAccountsJournalService>();
builder.Services.AddScoped<FinalAccountsPostingRuleService>();
builder.Services.AddScoped<FinalAccountsPostingAdapterService>();
builder.Services.AddScoped<FinalAccountsSyncService>();
builder.Services.AddScoped<FinalAccountsReportService>();
builder.Services.AddScoped<FinalAccountsCaWorkspaceService>();
builder.Services.AddScoped<FinalAccountsPeriodCloseService>();
builder.Services.AddScoped<FinalAccountsProjectionService>();
builder.Services.AddScoped<FinalAccountsExchangeService>();
builder.Services.AddScoped<FinalAccountsAccountingMasterAuditService>();
builder.Services.AddScoped<FinalAccountsCoaNormalizationService>();
builder.Services.AddScoped<FinalAccountsPartyLedgerUnificationService>();
builder.Services.AddScoped<FinalAccountsTransactionBackfillReconciliationService>();
builder.Services.AddScoped<FinalAccountsDirectLedgerIntegrationService>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SalesInvoiceAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SalesReturnAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SalesInvoiceCancellationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SalesCreditNoteAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PurchaseInvoiceAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PurchaseInvoiceCancellationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PurchaseReturnAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VendorDebitNoteAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VendorAdvancePaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SaleCogsAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SaleReturnStockRestorationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PurchaseInventoryAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PurchaseReturnInventoryAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, StockAdjustmentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, StockTransferAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PayrollDraftFinalizationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SalaryPaySlipFinalizationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, SalaryPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PayrollStatutoryPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, GstPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, TdsPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, GstReturnSettlementAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, TailoringIncomeAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, TailoringVendorCostAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, TailoringCustomerReceiptAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, CustomerAdvanceApplicationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VendorAdvanceApplicationAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, OtherIncomeReceiptAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, InvoicePaymentReceiptAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, CustomerAdvanceReceiptAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, PurchasePaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VendorPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VoucherReceiptAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VoucherPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, VoucherExpenseAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, CashVoucherReceiptAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, CashVoucherPaymentAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, CashVoucherExpenseAdapter>();
builder.Services.AddScoped<IFinalAccountsPostingAdapter, BankCashTransferAdapter>();
builder.Services.AddScoped<FinalAccountsEnabledFilter>();
builder.Services.AddHttpClient("DigitalBillWhatsApp", client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddSingleton<PersistentApplicationLogQueue>();
builder.Services.AddSingleton<ILoggerProvider, PersistentApplicationLoggerProvider>();
builder.Services.AddHostedService<PersistentApplicationLogHostedService>();
builder.Services.Configure<PayrollAutomationOptions>(builder.Configuration.GetSection("PayrollAutomation"));
builder.Services.AddHostedService<PayrollAutomationHostedService>();
builder.Services.Configure<BackupOptions>(builder.Configuration.GetSection("Backup"));
builder.Services.Configure<DotMatrixPrintingOptions>(builder.Configuration.GetSection("DotMatrixPrinting"));
builder.Services.AddScoped<DotMatrixJournalService>();
if (builder.Configuration.GetValue<bool>("DotMatrixPrinting:RunWorker"))
{
    // Legacy/local-only mode. Production should keep this false and use the Ubuntu host-side DotMatrix Bridge.
    builder.Services.AddHostedService<DotMatrixPrintWorker>();
}
builder.Services.Configure<GstinLookupOptions>(builder.Configuration.GetSection("GstinLookup"));
builder.Services.AddHttpClient<GstinLookupService>();
var gstTaxKeyPath = builder.Configuration["Gst:DataProtectionKeyPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "data", "gst-tax-keys");
builder.Services.AddDataProtection()
    .SetApplicationName("GarmetixApi")
    .PersistKeysToFileSystem(new DirectoryInfo(gstTaxKeyPath));
builder.Services.AddSingleton<GstCredentialProtector>();
builder.Services.AddSingleton<EmailCredentialProtector>();
builder.Services.AddSingleton<ConfigCredentialProtector>();
builder.Services.AddHttpClient<BrevoApiEmailProviderClient>();
builder.Services.AddScoped<SmtpEmailProviderClient>();
builder.Services.AddScoped<LocalMasterOnlyEmailProviderClient>();
builder.Services.AddScoped<IEmailProviderClientFactory, EmailProviderClientFactory>();
builder.Services.AddScoped<EmailProviderResolutionService>();
builder.Services.AddScoped<EmailProviderTestService>();
builder.Services.AddScoped<EmailEnqueueService>();
builder.Services.AddScoped<EmailRateLimitService>();
builder.Services.AddScoped<CommunicationRecipientResolver>();
builder.Services.AddScoped<CommunicationAttachmentStorageService>();
builder.Services.AddScoped<BusinessNotificationService>();
builder.Services.Configure<BrevoWebhookOptions>(builder.Configuration.GetSection("Communication:BrevoWebhook"));
builder.Services.AddSingleton<BrevoWebhookAuthenticator>();
builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter("brevo-webhook", limiterOptions =>
{
    // Brevo can legitimately burst-deliver many events at once (a batch send's worth of
    // delivered/opened/clicked events arriving together) - generous but bounded, scoped only
    // to this one endpoint so it never affects normal user-facing API traffic.
    limiterOptions.PermitLimit = 120;
    limiterOptions.Window = TimeSpan.FromMinutes(1);
    limiterOptions.QueueLimit = 0;
}));
builder.Services.Configure<EmailQueueOptions>(builder.Configuration.GetSection("Communication:EmailQueue"));
builder.Services.AddHostedService<EmailQueueWorker>();
// No redirects: a redirect could carry the provider's API key header to another host.
builder.Services.AddHttpClient(GstGenericRestClient.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<GstGenericRestClient>();
builder.Services.AddScoped<GstinResolutionService>();
builder.Services.AddScoped<GstRateResolutionService>();
builder.Services.AddScoped<GstAuditEngineService>();
builder.Services.Configure<AssistantOptions>(builder.Configuration.GetSection("Assistant"));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddScoped<AssistantConversationStore>();
builder.Services.AddScoped<AssistantToolCatalog>();
builder.Services.AddScoped<AssistantChatService>();
builder.Services.AddHttpClient<AssistantAnthropicClient>();
builder.Services.AddHttpClient<AssistantGeminiClient>();
builder.Services.AddScoped<IAssistantModelClientFactory, AssistantModelClientFactory>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AssistantMcpTools>();
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<AssistantMcpTools>();
builder.Services.Configure<GoogleDriveBackupOptions>(builder.Configuration.GetSection("GoogleDriveBackup"));
builder.Services.AddHttpClient("GoogleDriveAuth");
builder.Services.AddHttpClient("GoogleDriveBackup");
builder.Services.AddSingleton<GoogleDriveBackupService>();
builder.Services.Configure<Garmetix.Api.Backup.GoogleOAuthOptions>(builder.Configuration.GetSection("GoogleOAuth"));
builder.Services.AddSingleton<Garmetix.Api.Backup.GoogleDriveCredentialProtector>();
builder.Services.AddScoped<Garmetix.Api.Backup.CompanyGoogleDriveBackupService>();
builder.Services.AddSingleton<DatabaseBackupService>();
builder.Services.AddHostedService<BackupAutomationHostedService>();
builder.Services.Configure<OracleSecondarySyncOptions>(builder.Configuration.GetSection("OracleSync"));
builder.Services.AddSingleton<OracleSecondarySyncService>();
builder.Services.AddHostedService<OracleSecondarySyncHostedService>();

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "Garmetix";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "GarmetixWeb";
var jwtSigningKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("Jwt:SigningKey is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(GarmetixPolicies.SuperAdmin, policy =>
        policy.RequireAssertion(context => AccessPermissionMatrix.IsSuperAdmin(context.User)));
    options.AddPolicy(GarmetixPolicies.SwalekhaOwner, policy =>
        policy.RequireAssertion(context => AccessPermissionMatrix.IsOwner(context.User)));
    AddMatrixPolicy(options, GarmetixPolicies.Admin);
    AddMatrixPolicy(options, GarmetixPolicies.CompanySetup);
    AddMatrixPolicy(options, GarmetixPolicies.Edit);
    AddMatrixPolicy(options, GarmetixPolicies.Delete);
    AddMatrixPolicy(options, GarmetixPolicies.Billing);
    AddMatrixPolicy(options, GarmetixPolicies.Inventory);
    AddMatrixPolicy(options, GarmetixPolicies.StockAudit);
    AddMatrixPolicy(options, GarmetixPolicies.InvoiceBookAdjustment);
    AddMatrixPolicy(options, GarmetixPolicies.Purchase);
    AddMatrixPolicy(options, GarmetixPolicies.Accounting);
    AddMatrixPolicy(options, GarmetixPolicies.FinalAccounts);
    AddMatrixPolicy(options, GarmetixPolicies.Hr);
    AddMatrixPolicy(options, GarmetixPolicies.Payroll);
    AddMatrixPolicy(options, GarmetixPolicies.Attendance);
    AddMatrixPolicy(options, GarmetixPolicies.Marketing);
    AddMatrixPolicy(options, GarmetixPolicies.Gst);
    AddMatrixPolicy(options, GarmetixPolicies.Communication);
    AddMatrixPolicy(options, GarmetixPolicies.CommunicationBroadcast);
    AddMatrixPolicy(options, GarmetixPolicies.CommunicationTemplates);
    AddMatrixPolicy(options, GarmetixPolicies.CommunicationProviders);
    AddMatrixPolicy(options, GarmetixPolicies.CommunicationQueue);
    AddMatrixPolicy(options, GarmetixPolicies.CommunicationSuppression);
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Garmetix API",
        Version = "v1",
        Description = "Unified ASP.NET Core API for Garmetix modules, including POS, CRM, HR, Books, Admin and Back Office."
    });
    options.CustomSchemaIds(type => (type.FullName ?? type.Name).Replace("+", "."));
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Paste the JWT access token returned by /api/auth/login. Swagger UI sends it as a Bearer token.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document, null)] = new List<string>()
    });
});

var app = builder.Build();

const string FreshSchemaBaselineMigrationId = "20260623123000_InitialCreate";
const string FreshSchemaBaselineProductVersion = "10.0.8";

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<GarmetixDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseStartup");
    if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
    {
        await ApplyDatabaseStartupMigrationsAsync(db, app.Configuration, logger, CancellationToken.None);
    }

    await DatabaseSchemaRepairService.RepairKnownSchemaDriftAsync(db, logger);
    await scope.ServiceProvider.GetRequiredService<SystemDefaultsService>().EnsureStartupDefaultsAsync(CancellationToken.None);
    await GstTaxSeedService.EnsureSeedDataAsync(db, CancellationToken.None);
    await EmailTemplateSeedService.EnsureSeedDataAsync(db, CancellationToken.None);
}

using (var swalekhaScope = app.Services.CreateScope())
{
    var swalekhaDb = swalekhaScope.ServiceProvider.GetRequiredService<SwalekhaDbContext>();
    var swalekhaLogger = swalekhaScope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SwalekhaDatabaseStartup");
    try
    {
        // Swalekha's database is deliberately separate from GarmetixDbContext's. A failure here
        // must never block startup of the shared business platform - log and continue, the
        // Swalekha module's own /api/swalekha/health endpoint will report it as unreachable.
        await swalekhaDb.Database.EnsureCreatedAsync();
        // EnsureCreatedAsync only creates tables the first time the database has none - it will
        // not add new tables/columns to an already-existing schema on later deploys, so every
        // startup also runs the same idempotent repair GarmetixDbContext relies on.
        await SwalekhaSchemaRepairService.RepairSwalekhaStorageAsync(swalekhaDb, swalekhaLogger);
        swalekhaLogger.LogInformation("Swalekha database schema is ready.");
    }
    catch (Exception ex)
    {
        swalekhaLogger.LogWarning(ex, "Swalekha database was not reachable at startup; the Swalekha module will report unhealthy until this is resolved.");
    }
}

using (var configScope = app.Services.CreateScope())
{
    var configDb = configScope.ServiceProvider.GetRequiredService<GarmetixConfigDbContext>();
    var configLogger = configScope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ConfigDatabaseStartup");
    try
    {
        await configDb.Database.EnsureCreatedAsync();
        await ConfigSchemaRepairService.RepairConfigStorageAsync(configDb, configLogger);
        await ConfigSchemaRepairService.EnsureCatalogEntriesAsync(configDb);
        configLogger.LogInformation("Configuration database schema is ready.");
    }
    catch (Exception ex)
    {
        configLogger.LogWarning(ex, "Configuration database was not reachable at startup; the Configuration page will report errors until this is resolved.");
    }
}

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd("Permissions-Policy", "camera=(self), microphone=(), geolocation=()");

    if (context.Request.IsHttps)
    {
        context.Response.Headers.TryAdd("Strict-Transport-Security", "max-age=31536000; includeSubDomains");
    }

    await next();
});

app.UseCors("frontend");

if (app.Configuration.GetValue("ApiDocs:Enabled", true))
{
    app.UseSwagger(options =>
    {
        options.RouteTemplate = "api/openapi/{documentName}/swagger.json";
    });
    app.UseSwaggerUI(options =>
    {
        options.DocumentTitle = "Garmetix API Docs";
        options.RoutePrefix = "api/docs";
        options.SwaggerEndpoint("/api/openapi/v1/swagger.json", "Garmetix API v1");
        options.DisplayRequestDuration();
        options.EnablePersistAuthorization();
    });
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<AuditActorMiddleware>();
app.UseMiddleware<SwalekhaOwnerMiddleware>();
app.UseMiddleware<ActiveUserMiddleware>();
app.UseMiddleware<ApplicationMessageLogMiddleware>();
app.UseAuthorization();
app.UseMiddleware<LicenseEnforcementMiddleware>();
app.UseMiddleware<Garmetix.Api.Licensing.SaaSSubscriptionEnforcementMiddleware>();
app.UseMiddleware<StoreDayGuardMiddleware>();
app.Use(async (context, next) =>
{
    var backupService = context.RequestServices.GetRequiredService<DatabaseBackupService>();
    if (backupService.IsRestoreInProgress
        && !context.Request.Path.StartsWithSegments("/api/health")
        && !context.Request.Path.StartsWithSegments("/api/backups/status")
        && !context.Request.Path.StartsWithSegments("/api/backups/cloud/status"))
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "Database restore is in progress. Please try again shortly."
        });
        return;
    }

    await next();
});

app.MapGet("/", () => Results.Ok(new
{
    name = "Garmetix API",
    modules = new[] { "Company", "Store", "Inventory", "Billing", "Purchase", "Parties", "Voucher", "Cash Voucher", "HR", "Payroll" }
}));
app.MapGet("/api/health", HealthAsync).AllowAnonymous();
app.MapPost("/api/database/repair", async (GarmetixDbContext db, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
{
    await DatabaseSchemaRepairService.RepairKnownSchemaDriftAsync(db, loggerFactory.CreateLogger("DatabaseSchemaRepair"), cancellationToken);
    return Results.Ok(new { message = "Database schema repair completed.", completedAtUtc = DateTimeOffset.UtcNow });
}).RequireAuthorization(GarmetixPolicies.Admin);

var auth = app.MapGroup("/api/auth").WithTags("Auth");
auth.MapGet("/bootstrap-status", BootstrapStatusAsync).AllowAnonymous();
auth.MapPost("/bootstrap-admin", BootstrapAdminAsync).AllowAnonymous();
auth.MapPost("/login", LoginAsync).AllowAnonymous();
auth.MapPost("/forgot-password", ForgotPasswordAsync).AllowAnonymous();
auth.MapPost("/reset-password", ResetPasswordAsync).AllowAnonymous();
auth.MapPost("/change-password", ChangePasswordAsync).RequireAuthorization();
auth.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();
auth.MapPut("/me", UpdateCurrentUserProfileAsync).RequireAuthorization();

app.MapSetupEndpoints();
app.MapMasterDataEndpoints();
app.MapWorkspaceEndpoints();
app.MapStoreDayEndpoints();
app.MapCashDetailsEndpoints();
app.MapDotMatrixPrintEndpoints();
app.MapBillingEndpoints();
app.MapCustomerMergeEndpoints();
app.MapPosHeldBillEndpoints();
app.MapBillingFinalQaEndpoints();
app.MapGoodsReturnAcceptanceEndpoints();
app.MapSaleReviewEndpoints();
app.MapVyaparSaleImportEndpoints();
app.MapVyaparCreditNoteImportEndpoints();
app.MapInvoiceBookAdjustmentEndpoints();
app.MapInvoiceReplacementEndpoints();
app.MapTailoringEndpoints();
app.MapPurchaseEndpoints();
app.MapPurchaseInvoiceImportEndpoints();
app.MapVendorSettlementEndpoints();
app.MapVendorPayableReconciliationEndpoints();
app.MapPurchaseReturnAdvancedSettlementEndpoints();
app.MapUserManagementEndpoints();
app.MapAccessMatrixEndpoints();
app.MapHrEndpoints();
app.MapAttendanceEndpoints();
app.MapEmployeeAttendanceCalendarEndpoints();
app.MapSalesExpenseCalendarEndpoints();
app.MapPayrollEndpoints();
app.MapSalaryPaymentEndpoints();
app.MapImportExportEndpoints();
app.MapAdminJsonDataEndpoints();
app.MapAuditEndpoints();
app.MapAccountingEndpoints();
app.MapEdcSettlementEndpoints();
app.MapFinalAccountsEndpoints();
app.MapDayBookEndpoints();
app.MapPettyCashEndpoints();
app.MapCashVoucherEndpoints();
app.MapBackupEndpoints();
app.MapCompanyGoogleDriveEndpoints();
app.MapFactoryResetEndpoints();
app.MapGstReturnEndpoints();
app.MapGstinEndpoints();
app.MapGstTaxEndpoints();
app.MapEmailProviderEndpoints();
app.MapEmailTemplateEndpoints();
app.MapCommunicationEndpoints();
app.MapBrevoWebhookEndpoints();
app.MapEmailSuppressionEndpoints();
app.MapEmailQueueEndpoints();
app.MapGstHsnEndpoints();
app.MapGstRateEndpoints();
app.MapGstAuditEndpoints();
app.MapGstSaleReviewEndpoints();
app.MapGstPurchaseReviewEndpoints();
app.MapGstItcRegisterEndpoints();
app.MapGstEinvoiceEwaybillEndpoints();
app.MapGstApiLogEndpoints();
app.MapSwalekhaEndpoints();
app.MapSwalekhaAccountsEndpoints();
app.MapSwalekhaContactsEndpoints();
app.MapSwalekhaExpenseEndpoints();
app.MapSwalekhaIncomeEndpoints();
app.MapSwalekhaRecurringBillEndpoints();
app.MapSwalekhaTripEndpoints();
app.MapSwalekhaProfileEndpoints();
app.MapSwalekhaFamilyEndpoints();
app.MapSwalekhaInvestmentEndpoints();
app.MapSwalekhaMutualFundEndpoints();
app.MapSwalekhaShareEndpoints();
app.MapSwalekhaOtherAssetEndpoints();
app.MapSwalekhaAssetEndpoints();
app.MapConfigurationEndpoints();
app.MapSettingsEndpoints();
app.MapSwalekhaLoanEndpoints();
app.MapSwalekhaInsuranceEndpoints();
app.MapSwalekhaJournalEndpoints();
app.MapSwalekhaNoteEndpoints();
app.MapSwalekhaCalendarEndpoints();
app.MapSwalekhaDashboardEndpoints();
app.MapSwalekhaDocumentEndpoints();
app.MapSwalekhaSecurityEndpoints();
app.MapCommercialEndpoints();
app.MapCustomerDuesReconciliationEndpoints();
app.MapCustomerHistoryEndpoints();
app.MapFinancialYearCloseoutEndpoints();
app.MapBankReconciliationClosureEndpoints();
app.MapProfitLossReportEndpoints();
app.MapStockValuationClosureEndpoints();
app.MapOwnerCloseoutCommandCenterEndpoints();
app.MapProductionGoLiveMasterAcceptanceEndpoints();
app.MapFinalOwnerSignoffEndpoints();
app.MapProductionHostBuildQaEndpoints();
app.MapProductLookupEndpoints();
app.MapInventoryProductMasterEndpoints();
app.MapInventoryStockOperationEndpoints();
app.MapInventoryStockReportEndpoints();
app.MapInventoryStockAuditEndpoints();
app.MapPriceTagEndpoints();
app.MapNonGstGoodsEndpoints();
app.MapOracleSecondarySyncEndpoints();
app.MapDataConsistencyEndpoints();
app.MapPostImportLiveValidationEndpoints();
app.MapDataConsistencyRepairEndpoints();
app.MapDatabaseMigrationEndpoints();
app.MapDashboardEndpoints();
app.MapAssistantEndpoints();
if (app.Configuration.GetValue<bool>("Assistant:McpEnabled"))
{
    // Same read-only tool catalog as /api/assistant/chat, reachable over MCP for
    // external clients (Claude Desktop, claude.ai, etc). Reuses the standard JWT
    // bearer pipeline - an MCP client authenticates with the same Garmetix token
    // as any other API caller, so exposure is scoped identically to the rest of
    // the API (no new/broader network surface). See AssistantOptions.McpEnabled.
    app.MapMcp("/api/mcp").RequireAuthorization();
}
app.MapProductionReadinessEndpoints();
app.MapPrintAcceptanceEndpoints();
app.MapBarcodeAcceptanceEndpoints();
app.MapGstProductionAcceptanceEndpoints();
app.MapGoogleDriveBackupAcceptanceEndpoints();
app.MapAuditTrailFinalAcceptanceEndpoints();
app.MapStage10CompleteEndpoints();
app.MapRuntimeDiagnosticsEndpoints();
app.MapPermissionAcceptanceEndpoints();
app.MapStage10AFinalAcceptanceEndpoints();
app.MapStage10KOperatorAcceptanceEndpoints();
app.MapStage10LProductionSupportEndpoints();
app.MapStage10MProductionRehearsalEndpoints();
app.MapEmailDeliveryDiagnosticsEndpoints();
app.MapLicenseEndpoints();
app.MapSaaSManagerEndpoints();
app.MapReleaseStabilizationEndpoints();
app.MapAfssSeederEndpoints();
app.MapPortableSeederEndpoints();
app.MapCompanyMergeEndpoints();
app.MapSeederVerificationEndpoints();
app.MapClientOnboardingEndpoints();
app.MapApplicationMessageLogEndpoints();
app.MapDigitalBillCrmEndpoints();
app.MapAppInfoEndpoints();
app.MapTestAutomationEndpoints();

MapCrud<Company>(app, "/api/companies", GarmetixPolicies.CompanySetup, readPolicyName: null);
MapCrud<StoreGroup>(app, "/api/store-groups", GarmetixPolicies.CompanySetup, readPolicyName: null);
MapCrud<Store>(app, "/api/stores", GarmetixPolicies.CompanySetup, readPolicyName: null);
MapCrud<Product>(app, "/api/products", GarmetixPolicies.Inventory);
MapCrud<Stock>(app, "/api/stocks", GarmetixPolicies.Inventory);
MapCrud<Garmetix.Core.Models.Inventory.ProductCategory>(app, "/api/product-categories", GarmetixPolicies.Inventory);
MapCrud<Garmetix.Core.Models.Inventory.ProductSubCategory>(app, "/api/product-sub-categories", GarmetixPolicies.Inventory);
MapCrud<ProductDetail>(app, "/api/product-details", GarmetixPolicies.Inventory);
MapCrud<Brand>(app, "/api/brands", GarmetixPolicies.Inventory);
MapCrud<Tax>(app, "/api/taxes", GarmetixPolicies.Inventory);
MapCrud<Customer>(app, "/api/customers", GarmetixPolicies.Billing);
// Vendor master has a custom endpoint in Setup/MasterDataEndpoints.
// Do not also map generic CRUD here, otherwise /api/vendors can be ambiguous and return 500.
MapCrud<Invoice>(app, "/api/sales-invoices", GarmetixPolicies.Billing);
MapCrud<PurchaseInvoice>(app, "/api/purchase-invoices", GarmetixPolicies.Purchase);
MapCrud<LedgerGroup>(app, "/api/ledger-groups", GarmetixPolicies.Accounting);
MapCrud<Ledger>(app, "/api/ledgers", GarmetixPolicies.Accounting);
MapCrud<Bank>(app, "/api/banks", GarmetixPolicies.Accounting);
MapCrud<BankAccountDetail>(app, "/api/bank-account-details", GarmetixPolicies.Accounting);
MapCrud<VendorBankAccount>(app, "/api/vendor-bank-accounts", GarmetixPolicies.Accounting);
MapCrud<BankTransaction>(app, "/api/bank-transactions", GarmetixPolicies.Accounting);
MapCrud<ChequeLog>(app, "/api/cheque-logs", GarmetixPolicies.Accounting);
MapCrud<BankCashTranscation>(app, "/api/bank-cash-transactions", GarmetixPolicies.Accounting);
MapCrud<BankStatementLine>(app, "/api/bank-statement-lines", GarmetixPolicies.Accounting);
MapCrud<JournalEntry>(app, "/api/journal-entries", GarmetixPolicies.Accounting);
MapCrud<JournalLine>(app, "/api/journal-lines", GarmetixPolicies.Accounting);
MapCrud<Transaction>(app, "/api/transactions", GarmetixPolicies.Accounting);
MapCrud<DayBegin>(app, "/api/day-begins", GarmetixPolicies.Accounting);
MapCrud<DayEnd>(app, "/api/day-ends", GarmetixPolicies.Accounting);
MapCrud<Employee>(app, "/api/employees", GarmetixPolicies.Hr);
MapCrud<Attendance>(app, "/api/attendance", GarmetixPolicies.Hr);
MapCrud<MonthlyAttendance>(app, "/api/monthly-attendance", GarmetixPolicies.Hr);
MapCrud<SalaryStructure>(app, "/api/salary-structures", GarmetixPolicies.Payroll);
MapCrud<SalaryPaySlip>(app, "/api/salary-pay-slips", GarmetixPolicies.Payroll);
MapCrud<AppUser>(app, "/api/users", GarmetixPolicies.Admin);

app.Run();

static RouteGroupBuilder MapCrud<T>(WebApplication app, string route, string policyName, string? readPolicyName = "") where T : class, Garmetix.Core.Interfaces.IEntity
{
    readPolicyName = readPolicyName == string.Empty ? policyName : readPolicyName;
    var group = app.MapGroup(route).WithTags(typeof(T).Name);

    var list = group.MapGet("/", async (GarmetixDbContext db, HttpContext context, CancellationToken cancellationToken) =>
        Results.Ok(await WorkspaceScope.ApplyTo(db.Set<T>().AsNoTracking(), context).ToListAsync(cancellationToken)));

    var get = group.MapGet("/{id:guid}", async (Guid id, GarmetixDbContext db, HttpContext context, CancellationToken cancellationToken) =>
        await WorkspaceScope.ApplyTo(db.Set<T>().AsNoTracking(), context).FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken) is { } entity
            ? Results.Ok(entity)
            : Results.NotFound());

    if (readPolicyName is null)
    {
        list.RequireAuthorization();
        get.RequireAuthorization();
    }
    else
    {
        list.RequireAuthorization(readPolicyName);
        get.RequireAuthorization(readPolicyName);
    }

    group.MapPost("/", async (T entity, GarmetixDbContext db, HttpContext context, GstinLookupService gstinLookup, SystemDefaultsService systemDefaults, PasswordResetTokenService resetTokens, IConfiguration configuration, Garmetix.Api.Communication.BusinessNotificationService notifications, Garmetix.Api.Licensing.SaaSValidationService saasValidation, CancellationToken cancellationToken) =>
    {
        if (!WorkspaceScope.CanWrite(entity, context, out var message))
        {
            return Results.BadRequest(new { message });
        }

        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }

        await EnrichPartyGstinAsync(entity, gstinLookup, cancellationToken);
        var employeeValidationMessage = await PrepareEmployeeMasterAsync(entity, db, cancellationToken);
        if (employeeValidationMessage is not null)
        {
            return Results.BadRequest(new { message = employeeValidationMessage });
        }

        var duplicateDailyMessage = await EnsureUniqueDailyRecordAsync(entity, db, cancellationToken);
        if (duplicateDailyMessage is not null)
        {
            return Results.BadRequest(new { message = duplicateDailyMessage });
        }

        var (ownerAccountError, createdOwnerUser) = await EnsureOwnerEmployeeAccountAsync(entity, db, cancellationToken);
        if (ownerAccountError is not null)
        {
            return Results.BadRequest(new { message = ownerAccountError });
        }

        if (entity is StoreGroup newStoreGroup)
        {
            var quotaError = await saasValidation.ValidateStoreGroupCreationAsync(db, newStoreGroup.CompanyId, cancellationToken);
            if (quotaError is not null)
            {
                return Results.BadRequest(new { message = quotaError });
            }
        }
        else if (entity is Store newStore)
        {
            var quotaError = await saasValidation.ValidateStoreCreationAsync(db, newStore.CompanyId, cancellationToken);
            if (quotaError is not null)
            {
                return Results.BadRequest(new { message = quotaError });
            }
        }

        db.Set<T>().Add(entity);
        await SyncEmployeeSalesmanAsync(entity, db, cancellationToken);
        await SyncAttendancePunchesFromDailyRecordAsync(entity, db, context, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        if (entity is Company company)
        {
            await systemDefaults.EnsureForCompanyAsync(company.Id, cancellationToken);
        }
        else if (entity is Store store)
        {
            await systemDefaults.EnsureManagerSalesmanForStoreAsync(store.Id, cancellationToken);
        }

        if (createdOwnerUser is not null)
        {
            await SendOwnerAccountInvitationAsync(createdOwnerUser, context, db, resetTokens, configuration, notifications, cancellationToken);
        }

        return Results.Created($"{route}/{entity.Id}", entity);
    }).RequireAuthorization(policyName);

    group.MapPut("/{id:guid}", async (Guid id, T entity, GarmetixDbContext db, HttpContext context, GstinLookupService gstinLookup, SystemDefaultsService systemDefaults, PasswordResetTokenService resetTokens, IConfiguration configuration, Garmetix.Api.Communication.BusinessNotificationService notifications, CancellationToken cancellationToken) =>
    {
        entity.Id = id;
        if (!await WorkspaceScope.ApplyTo(db.Set<T>().AsNoTracking(), context).AnyAsync(item => item.Id == id, cancellationToken))
        {
            return Results.NotFound();
        }

        if (!WorkspaceScope.CanWrite(entity, context, out var message))
        {
            return Results.BadRequest(new { message });
        }

        await EnrichPartyGstinAsync(entity, gstinLookup, cancellationToken);
        var employeeValidationMessage = await PrepareEmployeeMasterAsync(entity, db, cancellationToken);
        if (employeeValidationMessage is not null)
        {
            return Results.BadRequest(new { message = employeeValidationMessage });
        }

        var duplicateDailyMessage = await EnsureUniqueDailyRecordAsync(entity, db, cancellationToken);
        if (duplicateDailyMessage is not null)
        {
            return Results.BadRequest(new { message = duplicateDailyMessage });
        }

        var (ownerAccountError, createdOwnerUser) = await EnsureOwnerEmployeeAccountAsync(entity, db, cancellationToken);
        if (ownerAccountError is not null)
        {
            return Results.BadRequest(new { message = ownerAccountError });
        }

        db.Entry(entity).State = EntityState.Modified;
        await SyncEmployeeSalesmanAsync(entity, db, cancellationToken);
        await SyncAttendancePunchesFromDailyRecordAsync(entity, db, context, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (entity is Company company)
        {
            await systemDefaults.EnsureForCompanyAsync(company.Id, cancellationToken);
        }
        else if (entity is Store store)
        {
            await systemDefaults.EnsureManagerSalesmanForStoreAsync(store.Id, cancellationToken);
        }

        if (createdOwnerUser is not null)
        {
            await SendOwnerAccountInvitationAsync(createdOwnerUser, context, db, resetTokens, configuration, notifications, cancellationToken);
        }

        return Results.Ok(entity);
    }).RequireAuthorization(policyName).RequireAuthorization(GarmetixPolicies.Edit);

    group.MapDelete("/{id:guid}", async (Guid id, GarmetixDbContext db, HttpContext context, CancellationToken cancellationToken) =>
    {
        var entity = await WorkspaceScope.ApplyTo(db.Set<T>(), context).FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entity is null)
        {
            return Results.NotFound();
        }

        if (entity is LedgerGroup ledgerGroup && AccountingDefaultProtection.IsProtectedLedgerGroup(ledgerGroup))
        {
            return Results.BadRequest(new { message = "Default Indian accounting ledger groups are protected and cannot be deleted." });
        }

        if (entity is Ledger ledger && AccountingDefaultProtection.IsProtectedLedger(ledger))
        {
            return Results.BadRequest(new { message = "Default Indian accounting ledgers are protected and cannot be deleted." });
        }

        await ApplyCascadeSoftDeleteAsync(entity, db, cancellationToken);

        if (entity is BaseEntity softDeletable)
        {
            softDeletable.Deleted = true;
            db.Entry(entity).State = EntityState.Modified;
        }
        else
        {
            db.Remove(entity);
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    })
        .RequireAuthorization(policyName)
        .RequireAuthorization(GarmetixPolicies.Delete);

    return group;
}

static async Task SyncAttendancePunchesFromDailyRecordAsync<T>(T entity, GarmetixDbContext db, HttpContext context, CancellationToken cancellationToken) where T : class
{
    if (entity is not Attendance attendance)
    {
        return;
    }

    attendance.OnDate = attendance.OnDate.Date;
    var employee = await db.Employees.AsNoTracking()
        .FirstOrDefaultAsync(item => item.Id == attendance.EmployeeId && !item.Deleted, cancellationToken);
    if (employee is null)
    {
        return;
    }

    attendance.CompanyId = employee.CompanyId;
    attendance.StoreGroupId = employee.StoreGroupId;
    attendance.StoreId = employee.StoreId;
    attendance.UpdatedAt = DateTime.UtcNow;

    await SyncAttendancePunchFromDailyFieldAsync(attendance, employee, "CheckIn", attendance.CheckInTime, db, context, cancellationToken);
    await SyncAttendancePunchFromDailyFieldAsync(attendance, employee, "BreakOut", attendance.BreakOutTime, db, context, cancellationToken);
    await SyncAttendancePunchFromDailyFieldAsync(attendance, employee, "BreakIn", attendance.BreakInTime, db, context, cancellationToken);
    await SyncAttendancePunchFromDailyFieldAsync(attendance, employee, "CheckOut", attendance.CheckOutTime, db, context, cancellationToken);
}

static async Task SyncAttendancePunchFromDailyFieldAsync(
    Attendance attendance,
    Employee employee,
    string punchType,
    TimeSpan? localTime,
    GarmetixDbContext db,
    HttpContext context,
    CancellationToken cancellationToken)
{
    if (localTime.HasValue)
    {
        await UpsertAttendancePunchFromDailyRecordAsync(attendance, employee, punchType, localTime.Value, db, context, cancellationToken);
        return;
    }

    var dayStart = attendance.OnDate.Date;
    var dayEnd = dayStart.AddDays(1);
    var existing = await db.AttendancePunches
        .Where(item => item.EmployeeId == employee.Id
            && item.PunchType == punchType
            && item.LocalPunchTime >= dayStart
            && item.LocalPunchTime < dayEnd
            && !item.Deleted
            && (item.Source == "HR Attendance" || item.VerificationStatus == "DailyAttendanceSynced"))
        .ToListAsync(cancellationToken);
    foreach (var punch in existing)
    {
        punch.Deleted = true;
        punch.UpdatedAt = DateTime.UtcNow;
        punch.Remarks = MergeText(punch.Remarks, $"Attendance table {punchType} cleared for {attendance.OnDate:yyyy-MM-dd}.");
    }
}

static async Task UpsertAttendancePunchFromDailyRecordAsync(
    Attendance attendance,
    Employee employee,
    string punchType,
    TimeSpan localTime,
    GarmetixDbContext db,
    HttpContext context,
    CancellationToken cancellationToken)
{
    var localPunch = attendance.OnDate.Date.Add(localTime);
    var punchUtc = DateTime.SpecifyKind(localPunch, DateTimeKind.Local).ToUniversalTime();
    var dayStart = attendance.OnDate.Date;
    var dayEnd = dayStart.AddDays(1);

    var punch = await db.AttendancePunches
        .FirstOrDefaultAsync(item => item.EmployeeId == employee.Id
            && item.PunchType == punchType
            && item.LocalPunchTime >= dayStart
            && item.LocalPunchTime < dayEnd
            && !item.Deleted, cancellationToken);

    if (punch is null)
    {
        punch = new Garmetix.Core.Models.Attendance.AttendancePunch
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            PunchType = punchType,
            Source = "HR Attendance",
            VerificationStatus = "DailyAttendanceSynced",
            IsManual = true,
            IsSynced = true,
            CreatedBy = context.User.Identity?.Name ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? context.User.FindFirst("userName")?.Value
        };
        db.AttendancePunches.Add(punch);
    }

    punch.CompanyId = employee.CompanyId;
    punch.StoreGroupId = employee.StoreGroupId;
    punch.StoreId = employee.StoreId;
    punch.LocalPunchTime = localPunch;
    punch.PunchTimeUtc = punchUtc;
    punch.Reason = "Synced from daily attendance record.";
    punch.Remarks = MergeText(punch.Remarks, $"Attendance table {punchType} sync for {attendance.OnDate:yyyy-MM-dd}.");
    punch.UpdatedAt = DateTime.UtcNow;
}

static string? MergeText(string? existing, string next)
{
    if (string.IsNullOrWhiteSpace(existing)) return next;
    if (existing.Contains(next, StringComparison.OrdinalIgnoreCase)) return existing;
    return existing.Length + next.Length + 3 > 300 ? existing : $"{existing} | {next}";
}

static async Task<string?> PrepareEmployeeMasterAsync<T>(T entity, GarmetixDbContext db, CancellationToken cancellationToken) where T : class
{
    if (entity is not Employee employee)
    {
        return null;
    }

    employee.FirstName = (employee.FirstName ?? string.Empty).Trim();
    employee.LastName = (employee.LastName ?? string.Empty).Trim();
    employee.Mobile = DigitsOnly(employee.Mobile);
    employee.Aadhar = DigitsOnly(employee.Aadhar);
    employee.PAN = string.IsNullOrWhiteSpace(employee.PAN) ? null : employee.PAN.Trim().ToUpperInvariant();
    employee.IFSC = string.IsNullOrWhiteSpace(employee.IFSC) ? null : employee.IFSC.Trim().ToUpperInvariant();
    employee.EmployeeStatus = string.IsNullOrWhiteSpace(employee.EmployeeStatus)
        ? (employee.Working ? "Active" : "Inactive")
        : employee.EmployeeStatus.Trim();
    employee.SalaryType = string.IsNullOrWhiteSpace(employee.SalaryType) ? "Monthly" : employee.SalaryType.Trim();
    employee.Department = string.IsNullOrWhiteSpace(employee.Department) ? null : employee.Department.Trim();
    employee.Designation = string.IsNullOrWhiteSpace(employee.Designation) ? null : employee.Designation.Trim();
    employee.FatherOrHusbandName = string.IsNullOrWhiteSpace(employee.FatherOrHusbandName) ? null : employee.FatherOrHusbandName.Trim();
    employee.BankAccountNumber = string.IsNullOrWhiteSpace(employee.BankAccountNumber) ? null : DigitsOnly(employee.BankAccountNumber);
    employee.EmergencyContact = string.IsNullOrWhiteSpace(employee.EmergencyContact) ? null : employee.EmergencyContact.Trim();
    employee.UpdatedAt = DateTime.UtcNow;

    if (string.IsNullOrWhiteSpace(employee.FirstName) || string.IsNullOrWhiteSpace(employee.LastName))
    {
        return "Employee first name and last name are required.";
    }

    if (employee.Aadhar.Length != 12)
    {
        return "Aadhaar number must be exactly 12 digits.";
    }

    if (!string.IsNullOrWhiteSpace(employee.PAN) && employee.PAN.Length != 10)
    {
        return "PAN number must be exactly 10 characters.";
    }

    if (employee.Mobile.Length < 10 || employee.Mobile.Length > 15)
    {
        return "Mobile number must be 10 to 15 digits.";
    }

    if (employee.MonthlySalary < 0 || employee.DailyWage < 0)
    {
        return "Salary and wage values cannot be negative.";
    }

    if (employee.EmpId <= 0)
    {
        var maxExistingEmpId = await db.Employees.AsNoTracking()
            .Where(item => item.CompanyId == employee.CompanyId && item.StoreId == employee.StoreId && item.Id != employee.Id)
            .Select(item => (int?)item.EmpId)
            .MaxAsync(cancellationToken) ?? 0;

        employee.EmpId = maxExistingEmpId + 1;
    }

    if (string.IsNullOrWhiteSpace(employee.EmployeeCode))
    {
        employee.EmployeeCode = $"EMP-{employee.EmpId:0000}";
    }
    else
    {
        employee.EmployeeCode = employee.EmployeeCode.Trim().ToUpperInvariant();
    }

    if (employee.EmployeeStatus.Equals("Resigned", StringComparison.OrdinalIgnoreCase)
        || employee.EmployeeStatus.Equals("Terminated", StringComparison.OrdinalIgnoreCase)
        || employee.EmployeeStatus.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
    {
        employee.Working = false;
        employee.LeavingDate ??= DateTime.Today;
    }
    else
    {
        employee.Working = true;
        if (employee.EmployeeStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            employee.LeavingDate = null;
            employee.ExitReason = null;
        }
    }

    return null;
}

/// <summary>
/// When an Employee is saved as Category.Owner (create or update-to-Owner), auto-creates the
/// matching AppUser login (UserType.Owner, linked via EmployeeId) that Swalekha's owner-profile
/// auto-fill (SwalekhaProfileEndpoints.EnsureProfileAsync) already reads from. Deliberately never
/// sets a usable password here - the returned user (if any) still needs an invitation email sent
/// by the caller after SaveChangesAsync succeeds, reusing the same PasswordResetTokenService flow
/// UserManagementEndpoints.SendInvitationEmailAsync already uses, so the new Owner always sets
/// their own password rather than the system generating one.
/// </summary>
static async Task<(string? ErrorMessage, AppUser? CreatedUser)> EnsureOwnerEmployeeAccountAsync<T>(T entity, GarmetixDbContext db, CancellationToken cancellationToken) where T : class
{
    if (entity is not Employee employee || employee.Category != EmployeeCategory.Owner)
    {
        return (null, null);
    }

    var alreadyLinked = await db.Users.AnyAsync(user => user.EmployeeId == employee.Id, cancellationToken);
    if (alreadyLinked)
    {
        return (null, null);
    }

    if (string.IsNullOrWhiteSpace(employee.Email) || string.IsNullOrWhiteSpace(employee.Mobile))
    {
        return ("This employee is marked as Owner, which auto-creates a Garmetix/Swalekha login - an email address and mobile number are required first.", null);
    }

    var normalizedEmail = employee.Email.Trim();
    var emailConflict = await db.Users.AnyAsync(user => user.Email == normalizedEmail, cancellationToken);
    if (emailConflict)
    {
        return ($"Cannot auto-create an Owner login: a user account with email '{normalizedEmail}' already exists. Resolve the conflict (use a different employee email, or unlink/delete the existing account) before saving.", null);
    }

    var userNameConflict = await db.Users.AnyAsync(user => user.UserName == normalizedEmail, cancellationToken);
    if (userNameConflict)
    {
        return ($"Cannot auto-create an Owner login: a user account with username '{normalizedEmail}' already exists. Resolve the conflict before saving.", null);
    }

    var newUser = new AppUser
    {
        Id = Guid.NewGuid(),
        Name = employee.FullName.Trim(),
        UserName = normalizedEmail,
        Email = normalizedEmail,
        Password = PasswordHasher.Hash(Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")),
        Role = LoginRole.Admin,
        UserType = UserType.Owner,
        CompanyId = employee.CompanyId,
        StoreGroupId = employee.StoreGroupId,
        StoreId = employee.StoreId,
        Admin = true,
        IsActive = true,
        AppOperation = AppOperation.All,
        EmployeeId = employee.Id
    };

    db.Users.Add(newUser);
    return (null, newUser);
}

static async Task SendOwnerAccountInvitationAsync(AppUser user, HttpContext context, GarmetixDbContext db, PasswordResetTokenService resetTokens, IConfiguration configuration, Garmetix.Api.Communication.BusinessNotificationService notifications, CancellationToken cancellationToken)
{
    var token = resetTokens.CreateToken(user.Id);
    var expiresAtUtc = DateTime.SpecifyKind(resetTokens.ExpiresAtUtc, DateTimeKind.Unspecified);
    db.PasswordResetTokens.Add(new PasswordResetToken
    {
        UserId = user.Id,
        TokenHash = resetTokens.HashToken(token),
        CreatedAtUtc = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified),
        ExpiresAtUtc = expiresAtUtc,
        RequestIpAddress = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
        RequestUserAgent = context.Request.Headers.UserAgent.ToString(),
    });
    await db.SaveChangesAsync(cancellationToken);

    var frontendBaseUrl = (configuration["PasswordReset:FrontendBaseUrl"] ?? string.Empty).TrimEnd('/');
    var invitationUrl = string.IsNullOrWhiteSpace(frontendBaseUrl)
        ? $"/reset-password?token={Uri.EscapeDataString(token)}"
        : $"{frontendBaseUrl}/reset-password?token={Uri.EscapeDataString(token)}";

    var inviterName = context.User.Identity?.Name ?? "An administrator";
    var tokens = new Dictionary<string, string>
    {
        ["inviteeName"] = string.IsNullOrWhiteSpace(user.Name) ? user.UserName : user.Name,
        ["inviterName"] = inviterName,
        ["role"] = "Owner (auto-created from Employee record)",
        ["invitationUrl"] = invitationUrl,
    };

    var createdByUserId = Guid.TryParse(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : (Guid?)null;

    await notifications.SendUserInvitationEmailAsync(
        user.Id, user.Email, user.Name, tokens,
        user.CompanyId, user.StoreGroupId, user.StoreId, createdByUserId, cancellationToken);
}

static async Task SyncEmployeeSalesmanAsync<T>(T entity, GarmetixDbContext db, CancellationToken cancellationToken) where T : class
{
    if (entity is not Employee employee)
    {
        return;
    }

    var salesman = await db.Salesmen
        .IgnoreQueryFilters()
        .FirstOrDefaultAsync(item => item.EmployeeId == employee.Id, cancellationToken);

    if (employee.Category != EmployeeCategory.Salesman || !employee.Working || employee.Deleted)
    {
        if (salesman is not null)
        {
            salesman.Active = false;
            salesman.UpdatedAt = DateTime.UtcNow;
        }

        return;
    }

    if (salesman is null)
    {
        salesman = new Salesman
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id
        };
        db.Salesmen.Add(salesman);
    }

    var salesmanName = string.IsNullOrWhiteSpace(employee.StaffName)
        ? $"{employee.FirstName} {employee.LastName}".Trim()
        : employee.StaffName.Trim();

    salesman.CompanyId = employee.CompanyId;
    salesman.StoreGroupId = employee.StoreGroupId;
    salesman.StoreId = employee.StoreId;
    salesman.Name = string.IsNullOrWhiteSpace(salesmanName) ? "Salesman" : salesmanName;
    salesman.EmployeeId = employee.Id;
    salesman.Active = true;
    salesman.Deleted = false;
    salesman.UpdatedAt = DateTime.UtcNow;
}

static string DigitsOnly(string? value)
    => new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

static async Task<string?> EnsureUniqueDailyRecordAsync<T>(T entity, GarmetixDbContext db, CancellationToken cancellationToken) where T : class
{
    switch (entity)
    {
        case Attendance attendance:
        {
            attendance.OnDate = attendance.OnDate.Date;
            var duplicate = await db.Attendance.AsNoTracking()
                .AnyAsync(item => item.EmployeeId == attendance.EmployeeId
                    && item.OnDate == attendance.OnDate
                    && item.Id != attendance.Id
                    && !item.Deleted, cancellationToken);
            return duplicate ? "Attendance already exists for this employee and date." : null;
        }
        case PettyCashSheet sheet:
        {
            sheet.OnDate = sheet.OnDate.Date;
            var duplicate = await db.PettyCashSheets.AsNoTracking()
                .AnyAsync(item => item.StoreId == sheet.StoreId
                    && item.OnDate == sheet.OnDate
                    && item.Id != sheet.Id
                    && !item.Deleted, cancellationToken);
            return duplicate ? "Petty cash sheet already exists for this store and date." : null;
        }
        default:
            return null;
    }
}

static async Task ApplyCascadeSoftDeleteAsync<T>(T entity, GarmetixDbContext db, CancellationToken cancellationToken) where T : class
{
    if (entity is Company company)
    {
        await SoftDeleteByScopeColumnAsync(db, "CompanyId", company.Id, cancellationToken);
    }
    else if (entity is StoreGroup storeGroup)
    {
        await SoftDeleteByScopeColumnAsync(db, "StoreGroupId", storeGroup.Id, cancellationToken);
    }
    else if (entity is Store store)
    {
        await SoftDeleteByScopeColumnAsync(db, "StoreId", store.Id, cancellationToken);
    }
}

static async Task SoftDeleteByScopeColumnAsync(GarmetixDbContext db, string columnName, Guid scopeId, CancellationToken cancellationToken)
{
    foreach (var entityType in db.Model.GetEntityTypes())
    {
        if (entityType.FindProperty("Deleted") is null || entityType.FindProperty(columnName) is null)
        {
            continue;
        }

        var table = entityType.GetTableName();
        if (string.IsNullOrWhiteSpace(table))
        {
            continue;
        }

        var schema = entityType.GetSchema();
        var qualifiedTable = string.IsNullOrWhiteSpace(schema) || string.Equals(schema, "public", StringComparison.OrdinalIgnoreCase)
            ? QuoteIdentifier(table)
            : $"{QuoteIdentifier(schema)}.{QuoteIdentifier(table)}";

        var sql = $"UPDATE {qualifiedTable} SET {QuoteIdentifier("Deleted")} = TRUE WHERE {QuoteIdentifier(columnName)} = {{0}}";
        await db.Database.ExecuteSqlRawAsync(sql, new object[] { scopeId }, cancellationToken);
    }
}

static string QuoteIdentifier(string identifier)
    => $"\"{identifier.Replace("\"", "\"\"")}\"";

static async Task EnrichPartyGstinAsync<T>(T entity, GstinLookupService gstinLookup, CancellationToken cancellationToken) where T : class
{
    switch (entity)
    {
        case Customer customer when !string.IsNullOrWhiteSpace(customer.GSTIN):
        {
            var validation = await gstinLookup.ValidatePartyAsync("Customer", customer.GSTIN, customer.Name, customer.Address, cancellationToken);
            gstinLookup.ApplyVerification(customer, validation);
            break;
        }
        case Vendor vendor when !string.IsNullOrWhiteSpace(vendor.GSTIN):
        {
            var validation = await gstinLookup.ValidatePartyAsync("Vendor", vendor.GSTIN, vendor.Name, vendor.Address, cancellationToken);
            gstinLookup.ApplyVerification(vendor, validation);
            break;
        }
    }
}

static void AddMatrixPolicy(AuthorizationOptions options, string policyName)
    => options.AddPolicy(
        policyName,
        policy => policy.RequireAssertion(context => AccessPermissionMatrix.CanAccessPolicy(context.User, policyName)));

static async Task<IResult> BootstrapAdminAsync(BootstrapAdminRequest request, GarmetixDbContext db, JwtTokenService tokens, CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new { message = "Username and password are required." });
    }

    if (await db.Users.AnyAsync(user => user.Admin || user.Role == LoginRole.Admin, cancellationToken))
    {
        return Results.Conflict(new { message = "Bootstrap is available only before the first admin exists." });
    }

    var user = new AppUser
    {
        Name = request.Name.Trim(),
        UserName = request.UserName.Trim(),
        Email = request.Email.Trim(),
        Password = PasswordHasher.Hash(request.Password),
        Role = LoginRole.Admin,
        UserType = UserType.Admin,
        Admin = true,
        IsSuperAdmin = false,
        AppOperation = AppOperation.All
    };

    db.Users.Add(user);
    await db.SaveChangesAsync(cancellationToken);

    return Results.Created($"/api/users/{user.Id}", tokens.CreateToken(user));
}

static async Task<IResult> HealthAsync(GarmetixDbContext db, IWebHostEnvironment environment, CancellationToken cancellationToken)
{
    try
    {
        var databaseReady = await db.Database.CanConnectAsync(cancellationToken);
        return Results.Ok(new
        {
            status = databaseReady ? "Healthy" : "Database unavailable",
            application = "Garmetix API",
            environment = environment.EnvironmentName,
            databaseReady,
            checkedAtUtc = DateTimeOffset.UtcNow
        });
    }
    catch (Exception ex)
    {
        return Results.Ok(new
        {
            status = "Database unavailable",
            application = "Garmetix API",
            environment = environment.EnvironmentName,
            databaseReady = false,
            checkedAtUtc = DateTimeOffset.UtcNow,
            message = ex.Message
        });
    }
}

static async Task<IResult> BootstrapStatusAsync(GarmetixDbContext db, CancellationToken cancellationToken)
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            return Results.Ok(new BootstrapStatusResponse(false, false, false, "Database connection is not available."));
        }

        var hasUsers = await db.Users.AnyAsync(cancellationToken);
        var hasAdmin = await db.Users.AnyAsync(user => user.Admin || user.Role == LoginRole.Admin, cancellationToken);
        return Results.Ok(new BootstrapStatusResponse(
            true,
            hasUsers,
            hasAdmin,
            hasAdmin ? "Admin user exists. Use login." : "No admin user found. Create the first admin."));
    }
    catch (Exception ex)
    {
        return Results.Ok(new BootstrapStatusResponse(false, false, false, ex.Message));
    }
}


static async Task<IResult> ForgotPasswordAsync(
    ForgotPasswordRequest request,
    GarmetixDbContext db,
    PasswordResetTokenService resetTokens,
    PasswordResetEmailService resetEmail,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    HttpContext httpContext,
    ILogger<Program> logger,
    CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(request.UserNameOrEmail))
    {
        return Results.BadRequest(new { message = "Username or email is required." });
    }

    var lookup = request.UserNameOrEmail.Trim();
    var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(
        item => item.UserName == lookup || item.Email == lookup,
        cancellationToken);

    // Keep the normal response generic so the login screen does not reveal whether a user exists.
    const string genericMessage = "If the account exists, a password reset link has been sent to the registered email address.";
    if (user is null || !user.IsActive)
    {
        return Results.Ok(new ForgotPasswordResponse(genericMessage, null, null, null));
    }

    var now = UtcNowForStorage();
    var token = resetTokens.CreateToken(user.Id);
    var expiresAtUtc = DateTime.SpecifyKind(resetTokens.ExpiresAtUtc, DateTimeKind.Unspecified);
    var resetUrl = BuildPasswordResetUrl(configuration, httpContext, token);
    var tokenHash = resetTokens.HashToken(token);

    await RevokeActivePasswordResetTokensAsync(db, user.Id, now, cancellationToken);
    db.PasswordResetTokens.Add(new PasswordResetToken
    {
        UserId = user.Id,
        TokenHash = tokenHash,
        CreatedAtUtc = now,
        ExpiresAtUtc = expiresAtUtc,
        RequestIpAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
        RequestUserAgent = httpContext.Request.Headers.UserAgent.ToString()
    });
    await db.SaveChangesAsync(cancellationToken);

    if (resetEmail.IsEnabled)
    {
        try
        {
            await resetEmail.SendAsync(user, resetUrl, token, expiresAtUtc, cancellationToken);
            return Results.Ok(new ForgotPasswordResponse(genericMessage, null, null, expiresAtUtc));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send password reset email for user {UserId}.", user.Id);

            if (!environment.IsDevelopment())
            {
                return Results.Ok(new ForgotPasswordResponse(genericMessage, null, null, expiresAtUtc));
            }
        }
    }

    if (environment.IsDevelopment())
    {
        return Results.Ok(new ForgotPasswordResponse(
            "Development reset token generated. Configure Email:Enabled=true to send reset email through SMTP.",
            token,
            resetUrl,
            expiresAtUtc));
    }

    logger.LogWarning("Password reset email was requested for user {UserId}, but Email:Enabled is false.", user.Id);
    return Results.Ok(new ForgotPasswordResponse(
        "Password reset email is not configured on this server. Ask an admin/owner to configure SMTP or reset the password from Roles & Users.",
        null,
        null,
        expiresAtUtc));
}

static string BuildPasswordResetUrl(IConfiguration configuration, HttpContext httpContext, string token)
{
    var frontendBaseUrl = configuration["PasswordReset:FrontendBaseUrl"];
    if (string.IsNullOrWhiteSpace(frontendBaseUrl))
    {
        frontendBaseUrl = httpContext.Request.Headers.Origin.ToString();
    }

    if (string.IsNullOrWhiteSpace(frontendBaseUrl))
    {
        frontendBaseUrl = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";
    }

    return $"{frontendBaseUrl.TrimEnd('/')}/?token={Uri.EscapeDataString(token)}";
}

static async Task<IResult> ResetPasswordAsync(
    ResetPasswordRequest request,
    GarmetixDbContext db,
    PasswordResetTokenService resetTokens,
    CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
    {
        return Results.BadRequest(new { message = "New password must be at least 6 characters." });
    }

    if (!resetTokens.TryValidate(request.Token, out var userId, out var tokenMessage))
    {
        return Results.BadRequest(new { message = tokenMessage });
    }

    var now = UtcNowForStorage();
    var tokenHash = resetTokens.HashToken(request.Token);
    var storedToken = await db.PasswordResetTokens.FirstOrDefaultAsync(
        token => token.UserId == userId && token.TokenHash == tokenHash,
        cancellationToken);

    if (storedToken is null)
    {
        return Results.BadRequest(new { message = "Reset token is invalid, expired, or has already been revoked." });
    }

    if (storedToken.UsedAtUtc.HasValue)
    {
        return Results.BadRequest(new { message = "Reset token has already been used. Request a new reset link." });
    }

    if (storedToken.RevokedAtUtc.HasValue)
    {
        return Results.BadRequest(new { message = "Reset token has been revoked. Request a new reset link." });
    }

    if (storedToken.ExpiresAtUtc < now)
    {
        storedToken.RevokedAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        return Results.BadRequest(new { message = "Reset token has expired. Request a new reset link." });
    }

    var user = await db.Users.FirstOrDefaultAsync(item => item.Id == userId, cancellationToken);
    if (user is null)
    {
        storedToken.RevokedAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        return Results.BadRequest(new { message = "Reset token user was not found." });
    }

    if (!user.IsActive)
    {
        storedToken.RevokedAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        return Results.BadRequest(new { message = "This account is inactive. Contact an Owner or Admin." });
    }

    user.Password = PasswordHasher.Hash(request.NewPassword);
    storedToken.UsedAtUtc = now;
    await RevokeActivePasswordResetTokensAsync(db, user.Id, now, cancellationToken, exceptTokenId: storedToken.Id);
    await db.SaveChangesAsync(cancellationToken);

    return Results.Ok(new { message = "Password reset successfully. You can login with the new password." });
}


static async Task<IResult> GetCurrentUserAsync(
    HttpContext context,
    GarmetixDbContext db,
    CancellationToken cancellationToken)
{
    var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    if (!Guid.TryParse(userId, out var id))
    {
        return Results.Unauthorized();
    }

    var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    return user is null
        ? Results.NotFound(new { message = "Current user was not found." })
        : Results.Ok(JwtTokenService.ToDto(user));
}

static async Task<IResult> UpdateCurrentUserProfileAsync(
    UpdateProfileRequest request,
    HttpContext context,
    GarmetixDbContext db,
    CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(request.Name)
        || string.IsNullOrWhiteSpace(request.UserName)
        || string.IsNullOrWhiteSpace(request.Email))
    {
        return Results.BadRequest(new { message = "Name, username, and email are required." });
    }

    var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    if (!Guid.TryParse(userId, out var id))
    {
        return Results.Unauthorized();
    }

    var user = await db.Users.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    if (user is null)
    {
        return Results.NotFound(new { message = "Current user was not found." });
    }

    var normalizedUserName = request.UserName.Trim();
    var normalizedEmail = request.Email.Trim();
    var exists = await db.Users.AnyAsync(
        item => item.Id != id && (item.UserName == normalizedUserName || item.Email == normalizedEmail),
        cancellationToken);

    if (exists)
    {
        return Results.Conflict(new { message = "A user with the same username or email already exists." });
    }

    user.Name = request.Name.Trim();
    user.UserName = normalizedUserName;
    user.Email = normalizedEmail;
    await db.SaveChangesAsync(cancellationToken);

    return Results.Ok(JwtTokenService.ToDto(user));
}

static async Task<IResult> ChangePasswordAsync(
    ChangePasswordRequest request,
    HttpContext context,
    GarmetixDbContext db,
    CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
    {
        return Results.BadRequest(new { message = "New password must be at least 6 characters." });
    }

    var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    if (!Guid.TryParse(userId, out var id))
    {
        return Results.Unauthorized();
    }

    var user = await db.Users.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    if (user is null)
    {
        return Results.NotFound(new { message = "Current user was not found." });
    }

    if (!PasswordHasher.Verify(request.CurrentPassword, user.Password))
    {
        return Results.BadRequest(new { message = "Current password is incorrect." });
    }

    user.Password = PasswordHasher.Hash(request.NewPassword);
    await RevokeActivePasswordResetTokensAsync(db, user.Id, UtcNowForStorage(), cancellationToken);
    await db.SaveChangesAsync(cancellationToken);

    return Results.Ok(new { message = "Password changed successfully." });
}


static DateTime UtcNowForStorage() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

static async Task ApplyDatabaseStartupMigrationsAsync(
    GarmetixDbContext db,
    IConfiguration configuration,
    ILogger logger,
    CancellationToken cancellationToken)
{
    logger.LogInformation("Database provider: {Provider}.", db.Database.ProviderName ?? "unknown");

    if (IsDatabaseResetRequested(configuration))
    {
        logger.LogWarning("Database reset on startup was explicitly requested. Existing schema and data will be deleted before migrations run.");
        await db.Database.EnsureDeletedAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Database reset and migration completed.");
        return;
    }

    var schemaBootstrapMode = configuration["Database:SchemaBootstrapMode"] ?? "Migrate";
    if (string.Equals(schemaBootstrapMode, "FreshBaseline", StringComparison.OrdinalIgnoreCase)
        || string.Equals(schemaBootstrapMode, "EnsureCreated", StringComparison.OrdinalIgnoreCase)
        || string.Equals(schemaBootstrapMode, "EnsureCreatedWithBaseline", StringComparison.OrdinalIgnoreCase))
    {
        logger.LogInformation("Creating database schema from current DbContext model using fresh baseline mode.");
        await db.Database.EnsureCreatedAsync(cancellationToken);
        await EnsureMigrationHistoryTableAsync(db, cancellationToken);
        await InsertBaselineMigrationHistoryAsync(db, cancellationToken);
        logger.LogInformation("Fresh baseline schema is ready with migration marker {MigrationId}.", FreshSchemaBaselineMigrationId);
        return;
    }

    await MarkFreshBaselineForExistingSchemaAsync(db, logger, cancellationToken);

    var appliedMigrations = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
    var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
    logger.LogInformation(
        "Database migration status before migrate: {AppliedCount} applied, {PendingCount} pending. Pending: {PendingMigrations}",
        appliedMigrations.Length,
        pendingMigrations.Length,
        pendingMigrations.Length == 0 ? "none" : string.Join(", ", pendingMigrations));

    await db.Database.MigrateAsync(cancellationToken);

    var appliedAfter = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
    logger.LogInformation("Database migration completed. Applied migrations: {AppliedCount}.", appliedAfter.Length);
}

static bool IsDatabaseResetRequested(IConfiguration configuration)
    => IsTruthy(configuration["GARMETIX_RESET_DATABASE"])
        || IsTruthy(configuration["Database:ResetOnStartup"]);

static bool IsTruthy(string? value)
    => !string.IsNullOrWhiteSpace(value)
        && (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase));

static async Task MarkFreshBaselineForExistingSchemaAsync(GarmetixDbContext db, ILogger logger, CancellationToken cancellationToken)
{
    if (!db.Database.IsNpgsql())
    {
        return;
    }

    var existingTableCount = await CountExistingUserTablesAsync(db, cancellationToken);
    if (existingTableCount == 0)
    {
        return;
    }

    await EnsureMigrationHistoryTableAsync(db, cancellationToken);

    var appliedMigrations = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
    var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
    if (appliedMigrations.Length > 0 || !pendingMigrations.Contains(FreshSchemaBaselineMigrationId, StringComparer.Ordinal))
    {
        return;
    }

    var requiredBaselineTables = await CountExistingNamedTablesAsync(
        db,
        ["Users", "Companies", "Stores", "AttendanceApprovals", "Ledgers", "LedgerGroups", "Employees", "Products", "SalesInvoices", "Vouchers"],
        cancellationToken);

    if (existingTableCount < 40 || requiredBaselineTables < 10)
    {
        logger.LogWarning(
            "Existing database schema has {ExistingTableCount} user tables but does not look like a complete Garmetix baseline ({RequiredBaselineTables}/10 required tables found). Run with GARMETIX_RESET_DATABASE=true only if this data can be replaced.",
            existingTableCount,
            requiredBaselineTables);
        return;
    }

    await InsertBaselineMigrationHistoryAsync(db, cancellationToken);
    logger.LogWarning(
        "Existing Garmetix schema detected with empty EF migration history. Marked baseline migration {MigrationId} as applied so startup migrations do not recreate existing tables.",
        FreshSchemaBaselineMigrationId);
}

static async Task EnsureMigrationHistoryTableAsync(GarmetixDbContext db, CancellationToken cancellationToken)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
            "MigrationId" character varying(150) NOT NULL,
            "ProductVersion" character varying(32) NOT NULL,
            CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
        );
        """, cancellationToken);
}

static async Task InsertBaselineMigrationHistoryAsync(GarmetixDbContext db, CancellationToken cancellationToken)
{
    await db.Database.ExecuteSqlRawAsync($"""
        INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
        VALUES ('{FreshSchemaBaselineMigrationId}', '{FreshSchemaBaselineProductVersion}')
        ON CONFLICT ("MigrationId") DO NOTHING;
        """, cancellationToken);
}

static Task<int> CountExistingUserTablesAsync(GarmetixDbContext db, CancellationToken cancellationToken)
    => ExecuteScalarIntAsync(db, """
        SELECT COUNT(*)::int
        FROM information_schema.tables
        WHERE table_schema = 'public'
          AND table_type = 'BASE TABLE'
          AND table_name <> '__EFMigrationsHistory';
        """, cancellationToken);

static Task<int> CountExistingNamedTablesAsync(GarmetixDbContext db, IReadOnlyCollection<string> tableNames, CancellationToken cancellationToken)
{
    var quotedNames = string.Join(", ", tableNames.Select(name => $"'{name.Replace("'", "''")}'"));
    return ExecuteScalarIntAsync(db, $"""
        SELECT COUNT(*)::int
        FROM information_schema.tables
        WHERE table_schema = 'public'
          AND table_type = 'BASE TABLE'
          AND table_name IN ({quotedNames});
        """, cancellationToken);
}

static async Task<int> ExecuteScalarIntAsync(GarmetixDbContext db, string sql, CancellationToken cancellationToken)
{
    await using var command = db.Database.GetDbConnection().CreateCommand();
    command.CommandText = sql;

    if (command.Connection is not null && command.Connection.State != ConnectionState.Open)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
    }

    var result = await command.ExecuteScalarAsync(cancellationToken);
    return Convert.ToInt32(result);
}

static async Task RevokeActivePasswordResetTokensAsync(
    GarmetixDbContext db,
    Guid userId,
    DateTime revokedAtUtc,
    CancellationToken cancellationToken,
    Guid? exceptTokenId = null)
{
    var activeTokens = await db.PasswordResetTokens
        .Where(token => token.UserId == userId
            && token.UsedAtUtc == null
            && token.RevokedAtUtc == null
            && token.Id != exceptTokenId)
        .ToListAsync(cancellationToken);

    foreach (var activeToken in activeTokens)
    {
        activeToken.RevokedAtUtc = revokedAtUtc;
    }
}

static async Task<IResult> LoginAsync(LoginRequest request, GarmetixDbContext db, JwtTokenService tokens, CancellationToken cancellationToken)
{
    var normalizedUserName = request.UserName.Trim();
    var user = await db.Users.FirstOrDefaultAsync(
        item => item.UserName == normalizedUserName || item.Email == normalizedUserName,
        cancellationToken);

    if (user is null || !PasswordHasher.Verify(request.Password, user.Password))
    {
        return Results.Unauthorized();
    }

    if (!user.IsActive)
    {
        return Results.Json(
            new { message = "This account is inactive. Contact an Owner or Admin." },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (PasswordHasher.NeedsUpgrade(user.Password))
    {
        user.Password = PasswordHasher.Hash(request.Password);
        await db.SaveChangesAsync(cancellationToken);
    }

    return Results.Ok(tokens.CreateToken(user));
}
