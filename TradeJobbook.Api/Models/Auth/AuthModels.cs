namespace TradeJobbook.Api.Models.Auth;

/// <summary>Request body for POST /api/auth/login.</summary>
public sealed record LoginRequest(string? Email, string? Password);

/// <summary>The signed-in user, returned by login and GET /api/auth/me.</summary>
public sealed record CurrentUserResponse(Guid Id, string Email, string DisplayName, IReadOnlyList<string> Roles);

/// <summary>
/// The antiforgery request token. The frontend keeps it in memory and sends it in the X-XSRF-TOKEN
/// header on every POST, PUT, and DELETE.
/// </summary>
public sealed record AntiforgeryTokenResponse(string Token);
