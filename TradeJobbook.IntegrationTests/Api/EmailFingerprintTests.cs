using TradeJobbook.Api.Authentication;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Plain tests (no database) for the email fingerprint used in sign-in logs.</summary>
public sealed class EmailFingerprintTests
{
    [Fact]
    public void IsTheSame_IgnoringCaseAndSurroundingSpaces()
    {
        Assert.Equal(EmailFingerprint.For("Jane@Example.co.nz"), EmailFingerprint.For("  jane@example.co.nz "));
    }

    [Fact]
    public void IsTwelveLowercaseHexCharacters_AndDoesNotContainTheEmail()
    {
        var fingerprint = EmailFingerprint.For("jane@example.co.nz");

        Assert.Matches("^[0-9a-f]{12}$", fingerprint);
        Assert.DoesNotContain("jane", fingerprint);
    }

    [Fact]
    public void DiffersForDifferentEmails()
    {
        Assert.NotEqual(EmailFingerprint.For("jane@example.co.nz"), EmailFingerprint.For("john@example.co.nz"));
    }
}
