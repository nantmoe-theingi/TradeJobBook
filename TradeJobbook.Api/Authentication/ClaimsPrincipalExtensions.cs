using System.Security.Claims;

namespace TradeJobbook.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's account ID (Identity's name identifier claim).</summary>
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId
            : throw new InvalidOperationException("The signed-in user has no valid user ID claim.");
}
