using Garmetix.Api.GstTax;
using Xunit;

namespace Garmetix.Api.Tests.GstTax;

public sealed class GstLogRedactionTests
{
    [Theory]
    [InlineData("client_secret=Sup3rS3cretValue", "Sup3rS3cretValue")]
    [InlineData("{\"password\":\"hunter2-hunter2\"}", "hunter2-hunter2")]
    [InlineData("x-api-key: live_9f8e7d6c5b4a", "live_9f8e7d6c5b4a")]
    [InlineData("GET https://api.example.test/gstin?apikey=abcd1234efgh&gstin=20ABCDE1234F1Z5", "abcd1234efgh")]
    [InlineData("Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2ln", "eyJhbGciOiJIUzI1NiJ9")]
    [InlineData("Authorization=Basic dXNlcjpwYXNzd29yZA==", "dXNlcjpwYXNzd29yZA")]
    [InlineData("sek=AbC123xyz+/= app_key=ZZZ999www private-key: MIIEvQIBADANBg", "AbC123xyz")]
    [InlineData("sek=AbC123xyz app_key=ZZZ999www", "ZZZ999www")]
    [InlineData("private-key: MIIEvQIBADANBg", "MIIEvQIBADANBg")]
    [InlineData("auth_token=tok-555-666 failed", "tok-555-666")]
    public void NamedSecrets_AreRemoved(string text, string secret)
    {
        var redacted = GstLogRedaction.Redact(text);

        Assert.DoesNotContain(secret, redacted);
        Assert.Contains(GstLogRedaction.Mask, redacted);
    }

    [Fact]
    public void KnownSecretValues_AreRemovedWhereverTheyAppear()
    {
        var redacted = GstLogRedaction.Redact(
            "No route to https://vendor.test/v1/k3y%2Bv%40lue/gstin (k3y+v@lue rejected)",
            ["k3y+v@lue"]);

        Assert.DoesNotContain("k3y+v@lue", redacted);
        Assert.DoesNotContain("k3y%2Bv%40lue", redacted);
    }

    [Theory]
    [InlineData("Provider returned HTTP 503.")]
    [InlineData("The request was canceled due to the configured timeout.")]
    [InlineData("'20ABCDE1234F1Z5' does not match the GSTIN format.")]
    [InlineData("No such host is known. (api.example.test:443)")]
    public void OrdinaryMessages_AreLeftAlone(string text)
    {
        Assert.Equal(text, GstLogRedaction.Redact(text));
    }

    [Fact]
    public void RedactingTwice_ChangesNothingMore()
    {
        var once = GstLogRedaction.Redact("Authorization: Bearer abc.def.ghi password=pa55word");

        Assert.Equal(once, GstLogRedaction.Redact(once));
    }
}
