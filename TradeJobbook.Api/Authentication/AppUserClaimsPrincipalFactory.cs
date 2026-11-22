using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// Builds the signed-in user's claims (ID, email, roles, security stamp) and adds the password-change claim while
/// the account has a temporary password. It also runs at each five-minute security stamp check.
/// </summary>
public sealed class AppUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>
{
    public AppUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(PasswordChangeGate.ClaimType, bool.TrueString));
        }

        return identity;
    }
}
