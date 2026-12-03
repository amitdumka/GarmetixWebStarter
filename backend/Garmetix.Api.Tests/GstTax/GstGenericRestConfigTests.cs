using System.Text.Json;
using Garmetix.Api.GstTax;
using Xunit;

namespace Garmetix.Api.Tests.GstTax;

public sealed class GstGenericRestConfigTests
{
    // The example from the module specification, section 4.5.
    private const string SpecExample = """
        {
          "gstinLookup": {
            "method": "GET",
            "pathTemplate": "/gstin/{gstin}",
            "headers": { "x-api-key": "{API_KEY}" },
            "responseMap": {
              "legalName": "$.data.legal_name",
              "tradeName": "$.data.trade_name",
              "status": "$.data.status",
              "stateCode": "$.data.state_code"
            }
          }
        }
        """;

    [Fact]
    public void SpecExample_IsAccepted()
    {
        var config = GstGenericRestConfig.Parse(SpecExample)!;

        Assert.Equal("GET", config.Method);
        Assert.Equal("{API_KEY}", config.Headers["x-api-key"]);
    }

    [Fact]
    public void BlankConfig_MeansTheBuiltInBehaviour()
    {
        Assert.Null(GstGenericRestConfig.Parse("  "));
    }

    [Theory]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/{gstin}","headers":{"x-api-key":"live_9f8e7d6c"},"responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/{gstin}","headers":{"Authorization":"Bearer abc123"},"responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/{gstin}?apikey=abc123","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"method":"POST","pathTemplate":"/g","bodyTemplate":{"gstin":"{gstin}","password":"hunter22"},"responseMap":{"legalName":"$.a"}}}""")]
    public void PlainTextSecrets_AreRejected(string json)
    {
        var error = Assert.Throws<FormatException>(() => GstGenericRestConfig.Parse(json));

        Assert.Contains("placeholder", error.Message);
    }

    [Theory]
    [InlineData("""not json""")]
    [InlineData("""{}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"https://other.test/{gstin}","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"//other.test/{gstin}","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/../{gstin}","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"method":"DELETE","pathTemplate":"/g/{gstin}","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/{gstin}","responseMap":{"status":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/{gstin}/{MYSTERY}","responseMap":{"legalName":"$.a"}}}""")]
    [InlineData("""{"gstinLookup":{"pathTemplate":"/g/{gstin}","responseMap":{"legalName":"$.a"}},"hsnLookup":{}}""")]
    public void UnusableConfigs_AreRejected(string json)
    {
        Assert.Throws<FormatException>(() => GstGenericRestConfig.Parse(json));
    }

    [Fact]
    public void PostBodyWithPlaceholders_IsAccepted()
    {
        var config = GstGenericRestConfig.Parse(
            """{"gstinLookup":{"method":"POST","pathTemplate":"/search","headers":{"Authorization":"Bearer {AUTH_TOKEN}","Accept":"application/json"},"bodyTemplate":{"gstin":"{gstin}","api_key":"{API_KEY}"},"responseMap":{"tradeName":"$.result[0].name"}}}""")!;

        Assert.Contains("{gstin}", config.BodyTemplate);
    }

    [Fact]
    public void Fill_EscapesValuesAndLeavesJsonBracesAlone()
    {
        var filled = GstGenericRestConfig.Fill(
            "{\"id\":\"{gstin}\",\"k\":\"{API_KEY}\",\"o\":{}}",
            "20ABCDE1234F1Z5",
            new Dictionary<string, string?> { ["API_KEY"] = "a\"b" },
            value => JsonEncodedText.Encode(value).ToString());

        using var json = JsonDocument.Parse(filled);
        Assert.Equal("a\"b", json.RootElement.GetProperty("k").GetString());
    }

    [Fact]
    public void Fill_SaysWhichCredentialIsMissing()
    {
        var error = Assert.Throws<FormatException>(() => GstGenericRestConfig.Fill("{API_KEY}", "x", new Dictionary<string, string?>(), v => v));

        Assert.Contains("API_KEY", error.Message);
    }

    [Theory]
    [InlineData("$.data.legal_name", "Acme")]
    [InlineData("data.LEGAL_NAME", "Acme")]
    [InlineData("$.data.addresses[1].city", "Dumka")]
    [InlineData("$.data.code", "20")]
    [InlineData("$.data.missing", null)]
    [InlineData("$.data.addresses[5].city", null)]
    [InlineData("$.data.addresses", null)]
    public void Read_FollowsTheMappedPath(string path, string? expected)
    {
        using var json = JsonDocument.Parse("""{"data":{"legal_name":" Acme ","code":20,"addresses":[{"city":"Ranchi"},{"city":"Dumka"}]}}""");

        Assert.Equal(expected, GstGenericRestConfig.Read(json.RootElement, path));
    }
}
