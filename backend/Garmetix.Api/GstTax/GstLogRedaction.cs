using System.Text.RegularExpressions;

namespace Garmetix.Api.GstTax;

/// <summary>
/// Removes secrets from any text before it is stored in, or shown from, the GST API call log: client secrets,
/// API keys, passwords, auth tokens, SEK, app keys and private keys, plus sensitive headers.
/// </summary>
public static partial class GstLogRedaction
{
    public const string Mask = "***";

    /// <summary>Replaces the given stored secret values wherever they appear, then anything that looks like a secret.</summary>
    public static string? Redact(string? text, IEnumerable<string?>? knownSecrets = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var result = text;
        foreach (var secret in knownSecrets ?? [])
        {
            // Very short values are skipped: replacing them would blank unrelated parts of the message.
            if (secret is { Length: >= 4 })
            {
                result = result.Replace(secret, Mask, StringComparison.Ordinal);
                var escaped = Uri.EscapeDataString(secret);
                result = result.Replace(escaped, Mask, StringComparison.Ordinal);
            }
        }

        result = BearerPattern().Replace(result, match => $"{match.Groups[1].Value} {Mask}");
        result = NamedSecretPattern().Replace(result, match => $"{match.Groups["name"].Value}{match.Groups["separator"].Value}{Mask}");
        return result;
    }

    [GeneratedRegex(@"\b(Bearer|Basic)\s+(?!\*\*\*)[A-Za-z0-9._~+/=-]+", RegexOptions.IgnoreCase)]
    private static partial Regex BearerPattern();

    // name=value, name: value and "name":"value" forms, as seen in query strings, headers and JSON.
    [GeneratedRegex(
        """(?<name>(?:client[-_]?secret|client[-_]?id|password|passwd|pwd|x-api-key|api[-_]?key|apikey|auth[-_]?token|access[-_]?token|refresh[-_]?token|token|sek|app[-_]?key|private[-_]?key|secret|authorization)\b)(?<separator>["']?\s*[:=]\s*["']?)(?!\*\*\*|Bearer\b|Basic\b)[^\s"'&,;}\]]+""",
        RegexOptions.IgnoreCase)]
    private static partial Regex NamedSecretPattern();
}
