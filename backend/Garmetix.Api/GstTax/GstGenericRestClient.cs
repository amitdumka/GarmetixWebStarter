using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Garmetix.Core.Models.GstTax;
using Garmetix.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Garmetix.Api.GstTax;

/// <summary>What was sent and received, for the API log. Every field is already free of secrets.</summary>
public sealed record GstProviderCallTrace(string Method, string? Url, int? StatusCode, string? ErrorCode);

public sealed record GstProviderLookup(GstinLookupResultDto Result, GstProviderCallTrace Trace);

/// <summary>Performs the live GSTIN lookup of a Generic REST provider, with or without a custom configuration.</summary>
public sealed class GstGenericRestClient(GarmetixDbContext db, GstCredentialProtector protector, IHttpClientFactory httpClientFactory)
{
    public const string HttpClientName = "GstGenericRestProvider";
    private const int MaxResponseBytes = 1024 * 1024;

    public async Task<GstProviderLookup> LookupGstinAsync(GstApiProvider provider, string gstin, CancellationToken cancellationToken)
    {
        var stored = await db.GstApiProviderCredentials.AsNoTracking()
            .Where(c => c.ProviderId == provider.Id)
            .ToDictionaryAsync(c => c.CredentialKey, c => c.EncryptedValue, cancellationToken);
        var credentials = stored.ToDictionary(pair => pair.Key, pair => protector.Unprotect(pair.Value));

        var method = "GET";
        string? url = null;
        int? statusCode = null;

        GstProviderLookup Failed(string error, string errorCode) => new(
            new GstinLookupResultDto(false, gstin, null, null, null, null, null, null, null, null, provider.ProviderName,
                GstLogRedaction.Redact(error, credentials.Values)),
            new GstProviderCallTrace(method, GstLogRedaction.Redact(url, credentials.Values), statusCode, errorCode));

        if (string.IsNullOrWhiteSpace(provider.BaseUrl))
        {
            return Failed("Provider has no Base URL configured.", "CONFIG");
        }

        try
        {
            var config = GstGenericRestConfig.Parse(provider.ConfigJson);
            method = config?.Method ?? "GET";
            var path = config is null
                ? $"/gstin/{Uri.EscapeDataString(gstin)}"
                : GstGenericRestConfig.Fill(config.PathTemplate, gstin, credentials, Uri.EscapeDataString);
            url = provider.BaseUrl.TrimEnd('/') + path;

            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (config is null)
            {
                AddDefaultHeaders(request, credentials);
            }
            else
            {
                if (config.BodyTemplate is not null)
                {
                    var body = GstGenericRestConfig.Fill(config.BodyTemplate, gstin, credentials, value => JsonEncodedText.Encode(value).ToString());
                    request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                }

                foreach (var (name, template) in config.Headers)
                {
                    var value = GstGenericRestConfig.Fill(template, gstin, credentials, v => v);
                    if (!request.Headers.TryAddWithoutValidation(name, value))
                    {
                        request.Content?.Headers.Remove(name);
                        request.Content?.Headers.TryAddWithoutValidation(name, value);
                    }
                }
            }

            var client = httpClientFactory.CreateClient(HttpClientName);
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(provider.TimeoutSeconds, 5, 120));
            client.MaxResponseContentBufferSize = MaxResponseBytes;

            using var response = await client.SendAsync(request, cancellationToken);
            statusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                return Failed($"Provider returned HTTP {statusCode}.", $"HTTP_{statusCode}");
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = json.RootElement;

            string? Field(string name, params string[] defaults)
            {
                if (config is not null)
                {
                    return config.ResponseMap.TryGetValue(name, out var mapped) ? GstGenericRestConfig.Read(root, mapped) : null;
                }

                return defaults.Select(candidate => GstGenericRestConfig.Read(root, candidate)).FirstOrDefault(value => value is not null);
            }

            var legalName = Field("legalName", "legalName", "legal_name", "lgnm", "data.lgnm", "data.legalName");
            var tradeName = Field("tradeName", "tradeName", "trade_name", "tradeNam", "data.tradeNam", "data.tradeName");
            if (legalName is null && tradeName is null)
            {
                return Failed("Provider response did not include a legal or trade name. Check the response mapping.", "NO_NAME");
            }

            // With a custom mapping, a status that was not found stays unknown rather than being assumed Active.
            var status = Field("status", "status", "sts", "data.sts") ?? (config is null ? "Active" : null);
            var stateCode = gstin.Length >= 2 ? gstin[..2] : null;
            var stateName = await db.GstStateCodes.AsNoTracking().Where(s => s.StateCode == stateCode).Select(s => s.StateName).FirstOrDefaultAsync(cancellationToken);

            return new GstProviderLookup(
                new GstinLookupResultDto(
                    true,
                    gstin,
                    legalName,
                    tradeName,
                    Field("taxpayerType", "taxpayerType", "ctb", "data.ctb"),
                    status,
                    stateCode,
                    stateName,
                    Field("address", "principalAddress", "address", "data.principalAddress", "pradr.adr", "data.pradr.adr"),
                    DateTime.UtcNow,
                    provider.ProviderName,
                    null),
                new GstProviderCallTrace(method, GstLogRedaction.Redact(url, credentials.Values), statusCode, null));
        }
        catch (FormatException ex)
        {
            return Failed(ex.Message, "CONFIG");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failed("The provider did not answer in time.", "TIMEOUT");
        }
        catch (HttpRequestException ex)
        {
            return Failed(ex.Message, "NETWORK");
        }
        catch (JsonException)
        {
            return Failed("The provider's answer was not JSON.", "BAD_RESPONSE");
        }
        catch (InvalidOperationException ex)
        {
            // An unusable Base URL or header name.
            return Failed(ex.Message, "CONFIG");
        }
    }

    private static void AddDefaultHeaders(HttpRequestMessage request, IReadOnlyDictionary<string, string?> credentials)
    {
        if (credentials.TryGetValue("API_KEY", out var apiKey) && !string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
        }
        else if (credentials.TryGetValue("AUTH_TOKEN", out var authToken) && !string.IsNullOrWhiteSpace(authToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authToken);
        }
    }
}
