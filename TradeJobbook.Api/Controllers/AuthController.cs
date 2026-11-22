using System.Globalization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Models.Auth;
using TradeJobbook.Application.Accounts;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Api.Controllers;

/// <summary>Browser sign-in, sign-out, and session information.</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    /// <summary>One message for every failed sign-in, so it never reveals whether an account exists or is locked.</summary>
    public const string SignInFailedMessage = "Invalid email or password, or too many attempts. Please try again later.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IAntiforgery _antiforgery;
    private readonly PasswordTimingGuard _timingGuard;
    private readonly AccountService _accountService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IAntiforgery antiforgery,
        PasswordTimingGuard timingGuard,
        AccountService accountService,
        TimeProvider timeProvider,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _antiforgery = antiforgery;
        _timingGuard = timingGuard;
        _accountService = accountService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Returns an antiforgery token for the current session. Fetch a new one after signing in or out,
    /// because tokens are tied to the signed-in user.
    /// </summary>
    [HttpGet("antiforgery")]
    [AllowAnonymous]
    [ProducesResponseType<AntiforgeryTokenResponse>(StatusCodes.Status200OK)]
    public ActionResult<AntiforgeryTokenResponse> GetAntiforgeryToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        Response.Headers.CacheControl = "no-store";

        return Ok(new AntiforgeryTokenResponse(tokens.RequestToken!));
    }

    /// <summary>Signs in with email and password and sets the session cookie.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationSetup.LoginRateLimitPolicy)]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CurrentUserResponse>> Login(LoginRequest request)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;
        var remoteIp = HttpContext.Connection.RemoteIpAddress;

        var user = email.Length == 0 ? null : await _userManager.FindByEmailAsync(email);

        if (user is null)
        {
            _timingGuard.SpendTimeVerifying(password);
            _logger.LogWarning("Sign-in failed for unknown email {EmailFingerprint} from {RemoteIp}.",
                EmailFingerprint.For(email), remoteIp);
            return SignInFailed();
        }

        // Checks the password, counts failures, and applies the 5-attempt lockout. A deactivated technician is refused
        // (NotAllowed) before the password is checked.
        var result = await _signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            if (result.IsNotAllowed)
            {
                // Same slow hash check as a real attempt, so the response time doesn't reveal that the account is deactivated.
                _timingGuard.SpendTimeVerifying(password);
                _logger.LogWarning("Sign-in refused for deactivated user {UserId} from {RemoteIp}.", user.Id, remoteIp);
            }
            else if (result.IsLockedOut)
            {
                _logger.LogWarning("Sign-in refused for locked-out user {UserId} from {RemoteIp}.", user.Id, remoteIp);
            }
            else
            {
                _logger.LogWarning("Sign-in failed for user {UserId} from {RemoteIp}.", user.Id, remoteIp);
            }
            return SignInFailed();
        }

        await SignInWithSessionCookieAsync(user, _timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        _logger.LogInformation("User {UserId} signed in from {RemoteIp}.", user.Id, remoteIp);

        return Ok(await ToResponseAsync(user));
    }

    /// <summary>
    /// Changes the signed-in user's password. Required after signing in with a temporary password; until then, this,
    /// sign-out, current user and the antiforgery token are the only endpoints the user can call.
    /// </summary>
    /// <remarks>
    /// The session continues with the new password, but its 8-hour limit still counts from the original sign-in.
    /// The user's other sessions end within five minutes.
    /// </remarks>
    [HttpPost("change-password")]
    [Authorize]
    [AllowedBeforePasswordChange]
    [EnableRateLimiting(AuthenticationSetup.ChangePasswordRateLimitPolicy)]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CurrentUserResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);

        if (session.Properties?.Items.TryGetValue(AuthenticationSetup.SignedInAtItem, out var signedInAt) != true
            || signedInAt is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required.", detail: "Sign in to continue.");
        }

        await _accountService.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, cancellationToken);

        // The password change renewed the security stamp. Re-issue this session's cookie with the new stamp (and
        // without the password-change claim), keeping the original sign-in time so the 8-hour limit isn't extended.
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException("The signed-in user no longer exists.");
        await SignInWithSessionCookieAsync(user, signedInAt);
        _logger.LogInformation("User {UserId} changed their password.", userId);

        Response.Headers.CacheControl = "no-store";
        return Ok(await ToResponseAsync(user));
    }

    /// <summary>Ends the current session.</summary>
    [HttpPost("logout")]
    [Authorize]
    [AllowedBeforePasswordChange]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        // Signs out of the session cookie only (SignInManager.SignOutAsync also expects cookie schemes this app doesn't use).
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return NoContent();
    }

    /// <summary>The signed-in user, or 401 if there is no valid session.</summary>
    [HttpGet("me")]
    [Authorize]
    [AllowedBeforePasswordChange]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserResponse>> Me()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required.", detail: "Sign in to continue.");
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(await ToResponseAsync(user));
    }

    /// <summary>
    /// Sets a browser-session cookie (not "remember me"). The sign-in time is stored with it so the 8-hour absolute
    /// limit stays fixed however often the idle timeout slides.
    /// </summary>
    private Task SignInWithSessionCookieAsync(ApplicationUser user, string signedInAtUtc)
    {
        var properties = new AuthenticationProperties { IsPersistent = false };
        properties.Items[AuthenticationSetup.SignedInAtItem] = signedInAtUtc;

        return _signInManager.SignInAsync(user, properties);
    }

    private ObjectResult SignInFailed() =>
        Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign-in failed.", detail: SignInFailedMessage);

    private async Task<CurrentUserResponse> ToResponseAsync(ApplicationUser user) =>
        new(user.Id, user.Email ?? string.Empty, user.DisplayName, (await _userManager.GetRolesAsync(user)).ToList(),
            user.MustChangePassword);
}
