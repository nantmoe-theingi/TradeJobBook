using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// Identity's sign-in manager, with one extra rule: a deactivated technician cannot sign in.
/// </summary>
public sealed class AppSignInManager : SignInManager<ApplicationUser>
{
    private readonly ITechnicianRepository _technicianRepository;

    public AppSignInManager(
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<ApplicationUser>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation,
        ITechnicianRepository technicianRepository)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
        _technicianRepository = technicianRepository;
    }

    /// <summary>Checked before the password, so a deactivated technician's sign-in returns NotAllowed.</summary>
    public override async Task<bool> CanSignInAsync(ApplicationUser user) =>
        await base.CanSignInAsync(user)
        && !await _technicianRepository.IsDeactivatedTechnicianAsync(user.Id, CancellationToken.None);
}
