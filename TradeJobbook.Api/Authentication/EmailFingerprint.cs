using System.Security.Cryptography;
using System.Text;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// A short, one-way fingerprint of an email address for logs. Repeated attempts on the same address can
/// be spotted without writing the address itself (personal information) into the logs.
/// </summary>
public static class EmailFingerprint
{
    public static string For(string? email)
    {
        var normalised = (email ?? string.Empty).Trim().ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalised));

        return Convert.ToHexString(hash, 0, 6).ToLowerInvariant();
    }
}
