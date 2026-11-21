using Microsoft.AspNetCore.Identity;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// When someone signs in with an email that has no account, still does the same (deliberately slow)
/// password-hash check, so response times don't reveal which email addresses have accounts.
/// </summary>
public sealed class PasswordTimingGuard
{
    // Same hashing algorithm and settings as Identity's default password hasher.
    private readonly PasswordHasher<ApplicationUser> _hasher = new();
    private readonly ApplicationUser _placeholderUser = new();
    private readonly Lazy<string> _placeholderHash;

    public PasswordTimingGuard()
    {
        _placeholderHash = new Lazy<string>(() => _hasher.HashPassword(_placeholderUser, Guid.NewGuid().ToString("N")));
    }

    public void SpendTimeVerifying(string password) =>
        _hasher.VerifyHashedPassword(_placeholderUser, _placeholderHash.Value, password);
}
