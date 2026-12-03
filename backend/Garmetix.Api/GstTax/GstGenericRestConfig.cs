using System.Text.Json;
using System.Text.RegularExpressions;

namespace Garmetix.Api.GstTax;

/// <summary>
/// The admin-editable settings of a Generic REST provider (spec section 4.5), so a new GSTIN vendor needs no code
/// change. The JSON is stored as plain text, so it may only refer to secrets through placeholders such as
/// {API_KEY}; the real values stay in the encrypted credential store.
/// </summary>
public sealed partial record GstGenericRestConfig(
    string Method,
    string PathTemplate,
    IReadOnlyDictionary<string, string> Headers,
    string? BodyTemplate,
    IReadOnlyDictionary<string, string> ResponseMap)
{
    public const string GstinPlaceholder = "gstin";

    public static readonly IReadOnlyList<string> ResponseFields = ["legalName", "tradeName", "status", "taxpayerType", "address"];

    /// <summary>Returns the GSTIN lookup settings, or null when the JSON is blank.</summary>
    /// <exception cref="FormatException">The JSON is not usable; the message says why.</exception>
    public static GstGenericRestConfig? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"The provider configuration is not valid JSON (line {ex.LineNumber + 1}).", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("gstinLookup", out var lookup) || lookup.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("The provider configuration needs a \"gstinLookup\" object.");
            }

            var unknown = root.EnumerateObject().Select(p => p.Name).Where(n => n != "gstinLookup").ToList();
            if (unknown.Count > 0)
            {
                throw new FormatException($"Only \"gstinLookup\" can be configured. Remove: {string.Join(", ", unknown)}.");
            }

            var method = (ReadString(lookup, "method") ?? "GET").Trim().ToUpperInvariant();
            if (method is not ("GET" or "POST"))
            {
                throw new FormatException("\"method\" must be GET or POST.");
            }

            var path = ReadString(lookup, "pathTemplate")?.Trim();
            // A relative path only: the host always comes from the provider's Base URL.
            if (string.IsNullOrEmpty(path) || !path.StartsWith('/') || path.StartsWith("//") || path.Contains("://") || path.Contains('\\') || path.Contains(".."))
            {
                throw new FormatException("\"pathTemplate\" must be a path that starts with / and is added to the Base URL.");
            }

            var headers = ReadMap(lookup, "headers");
            var body = lookup.TryGetProperty("bodyTemplate", out var bodyElement) && bodyElement.ValueKind != JsonValueKind.Null
                ? bodyElement.ValueKind == JsonValueKind.String ? bodyElement.GetString() : bodyElement.GetRawText()
                : null;
            if (body is not null && method != "POST")
            {
                throw new FormatException("\"bodyTemplate\" is only sent with POST.");
            }

            if (!path.Contains("{" + GstinPlaceholder + "}") && !(body?.Contains("{" + GstinPlaceholder + "}") ?? false))
            {
                throw new FormatException("Put {gstin} in \"pathTemplate\" or \"bodyTemplate\".");
            }

            var responseMap = ReadMap(lookup, "responseMap");
            if (!responseMap.ContainsKey("legalName") && !responseMap.ContainsKey("tradeName"))
            {
                throw new FormatException("\"responseMap\" needs \"legalName\" or \"tradeName\".");
            }

            var config = new GstGenericRestConfig(method, path, headers, body, responseMap);
            config.CheckPlaceholders();
            config.CheckNoPlainSecrets();
            return config;
        }
    }

    private void CheckPlaceholders()
    {
        var templates = Headers.Values.Append(PathTemplate).Append(BodyTemplate ?? string.Empty);
        foreach (var name in templates.SelectMany(t => PlaceholderPattern().Matches(t)).Select(m => m.Groups[1].Value))
        {
            if (name != GstinPlaceholder && !GstTaxCatalog.CredentialKeys.Contains(name))
            {
                throw new FormatException($"{{{name}}} is not a known placeholder. Use {{gstin}} or a credential name such as {{API_KEY}}.");
            }
        }
    }

    private void CheckNoPlainSecrets()
    {
        foreach (var (name, value) in Headers)
        {
            if (value.Contains('\r') || value.Contains('\n'))
            {
                throw new FormatException($"Header \"{name}\" contains a line break.");
            }

            if (SensitiveNamePattern().IsMatch(name) && !PlaceholderOnlyPattern().IsMatch(value))
            {
                throw new FormatException($"Header \"{name}\" must use a credential placeholder such as {{API_KEY}}. Save the real value under Credentials, where it is encrypted.");
            }
        }

        foreach (var template in new[] { PathTemplate, BodyTemplate ?? string.Empty })
        {
            if (LiteralSecretPattern().IsMatch(template))
            {
                throw new FormatException("The path or body seems to contain a real key, token or password. Use a credential placeholder such as {API_KEY} and save the value under Credentials.");
            }
        }
    }

    /// <summary>Fills a template. <paramref name="escape"/> makes each value safe for where the template is used.</summary>
    /// <exception cref="FormatException">A credential the template needs has not been saved.</exception>
    public static string Fill(string template, string gstin, IReadOnlyDictionary<string, string?> credentials, Func<string, string> escape)
        => PlaceholderPattern().Replace(template, match =>
        {
            var name = match.Groups[1].Value;
            if (name == GstinPlaceholder)
            {
                return escape(gstin);
            }

            return credentials.TryGetValue(name, out var value) && !string.IsNullOrEmpty(value)
                ? escape(value)
                : throw new FormatException($"Credential {name} is not saved for this provider.");
        });

    /// <summary>Reads a "$.data.items[0].name" style path. Property names match without regard to case.</summary>
    public static string? Read(JsonElement root, string path)
    {
        var current = root;
        foreach (var segment in path.Trim().TrimStart('$').Replace("[", ".[").Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.StartsWith('[') && segment.EndsWith(']'))
            {
                if (current.ValueKind != JsonValueKind.Array || !int.TryParse(segment[1..^1], out var index) || index < 0 || index >= current.GetArrayLength())
                {
                    return null;
                }

                current = current[index];
                continue;
            }

            if (current.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var match = current.EnumerateObject().Where(p => string.Equals(p.Name, segment, StringComparison.OrdinalIgnoreCase)).Take(1).ToList();
            if (match.Count == 0)
            {
                return null;
            }

            current = match[0].Value;
        }

        var text = current.ValueKind switch
        {
            JsonValueKind.String => current.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => current.GetRawText(),
            _ => null
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? ReadString(JsonElement parent, string name)
        => parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Dictionary<string, string> ReadMap(JsonElement parent, string name)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!parent.TryGetProperty(name, out var map) || map.ValueKind == JsonValueKind.Null)
        {
            return result;
        }

        if (map.ValueKind != JsonValueKind.Object || map.EnumerateObject().Any(p => p.Value.ValueKind != JsonValueKind.String))
        {
            throw new FormatException($"\"{name}\" must be an object with text values.");
        }

        foreach (var property in map.EnumerateObject())
        {
            result[property.Name] = property.Value.GetString()!;
        }

        return result;
    }

    // {gstin} or {API_KEY}: letters and underscores only, so JSON braces in a body are not mistaken for one.
    [GeneratedRegex(@"\{([A-Za-z_][A-Za-z0-9_]*)\}")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex("authorization|api-?_?key|secret|token|password|cookie|private|sek|client-?_?id", RegexOptions.IgnoreCase)]
    private static partial Regex SensitiveNamePattern();

    [GeneratedRegex(@"^\s*(?:(?:Bearer|Basic|Token|ApiKey)\s+)?\{[A-Z_]+\}\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceholderOnlyPattern();

    // name=value or "name":"value" where the name is sensitive and the value does not start with a placeholder.
    [GeneratedRegex("""(?:key|secret|token|password|passwd|pwd|sek)["']?\s*[=:]\s*["']?(?![\{"'\s])[^&"',}\s]+""", RegexOptions.IgnoreCase)]
    private static partial Regex LiteralSecretPattern();
}
