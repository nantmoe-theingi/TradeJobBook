namespace TradeJobbook.Api.Models.Auth;

/// <summary>Request body for POST /api/auth/login.</summary>
public sealed record LoginRequest(string? Email, string? Password)
{
    // Records print every property by default, and ASP.NET Core logs action arguments at Trace level;
    // never let the password reach a log that way.
    public override string ToString() => nameof(LoginRequest);
}

/// <summary>
/// The signed-in user, returned by login, change password and GET /api/auth/me. While PasswordChangeRequired is true,
/// the user must change their temporary password before they can use anything else.
/// </summary>
public sealed record CurrentUserResponse(
    Guid Id, string Email, string DisplayName, IReadOnlyList<string> Roles, bool PasswordChangeRequired);

/// <summary>Request body for POST /api/auth/change-password.</summary>
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword)
{
    // Records print every property by default; never let the passwords reach a log that way.
    public override string ToString() => nameof(ChangePasswordRequest);
}

/// <summary>
/// The antiforgery request token. The frontend keeps it in memory and sends it in the X-XSRF-TOKEN
/// header on every POST, PUT, and DELETE.
/// </summary>
public sealed record AntiforgeryTokenResponse(string Token);
