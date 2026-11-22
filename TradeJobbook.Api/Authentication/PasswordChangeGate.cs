using Microsoft.AspNetCore.Authorization;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// Marks the endpoints a signed-in user may still call while their temporary password must be changed:
/// sign-out, current user and change password. (The antiforgery token endpoint is anonymous, so it is always allowed.)
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowedBeforePasswordChangeAttribute : Attribute
{
}

/// <summary>
/// Blocks a user who signed in with a temporary password from every other endpoint (403) until they change it.
/// </summary>
/// <remarks>
/// The session carries the <see cref="ClaimType"/> claim while the account's MustChangePassword flag is set (see
/// <see cref="AppUserClaimsPrincipalFactory"/>). Changing the password signs the user in again without it.
/// </remarks>
public static class PasswordChangeGate
{
    public const string ClaimType = "tjb.password_change_required";
    public const string Title = "Password change required.";
    public const string Detail = "Change your temporary password to continue.";

    /// <summary>Runs after authentication and authorization, so signed-out users still get 401 and the wrong role 403.</summary>
    public static IApplicationBuilder UsePasswordChangeGate(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true && context.User.HasClaim(ClaimType, bool.TrueString))
            {
                var metadata = context.GetEndpoint()?.Metadata;
                var allowed = metadata?.GetMetadata<AllowedBeforePasswordChangeAttribute>() is not null
                    || metadata?.GetMetadata<IAllowAnonymous>() is not null;

                if (!allowed)
                {
                    await AuthenticationSetup.WriteProblemAsync(context, StatusCodes.Status403Forbidden, Title, Detail);
                    return;
                }
            }

            await next(context);
        });
}
