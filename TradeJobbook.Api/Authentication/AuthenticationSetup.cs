using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// Browser sign-in with ASP.NET Core Identity and a secure, HttpOnly session cookie, plus antiforgery
/// (CSRF) protection and rate limiting for the sign-in endpoint.
/// </summary>
public static class AuthenticationSetup
{
    public const string LoginRateLimitPolicy = "login";
    public const string ChangePasswordRateLimitPolicy = "change-password";
    public const string AntiforgeryHeaderName = "X-XSRF-TOKEN";

    /// <summary>Stored in the session cookie's properties; the 8-hour absolute limit is counted from here.</summary>
    public const string SignedInAtItem = "tjb.signedInAtUtc";

    /// <summary>Production cookie names use the __Host- prefix, which browsers only accept on secure, host-only cookies.</summary>
    public const string ProductionSessionCookieName = "__Host-TradeJobbook";
    public const string DevelopmentSessionCookieName = "TradeJobbook.Session";

    private static readonly TimeSpan SecurityStampCheckInterval = TimeSpan.FromMinutes(5);

    // 10 sign-in attempts per 10 minutes from each client IP address.
    private const int LoginAttemptLimit = 10;
    private static readonly TimeSpan LoginAttemptWindow = TimeSpan.FromMinutes(10);

    public static IServiceCollection AddTradeJobbookAuthentication(this IServiceCollection services, IHostEnvironment environment)
    {
        // Development runs over plain http://localhost, where some browsers refuse Secure cookies.
        var isDevelopment = environment.IsDevelopment();
        var securePolicy = isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        // Infrastructure registers the user and role stores; signing in is a web concern, so it is added here.
        // The app's sign-in manager refuses deactivated technicians.
        new IdentityBuilder(typeof(ApplicationUser), typeof(IdentityRole<Guid>), services).AddSignInManager<AppSignInManager>();

        // Adds the password-change claim to sessions that signed in with a temporary password.
        services.Replace(ServiceDescriptor.Scoped<IUserClaimsPrincipalFactory<ApplicationUser>, AppUserClaimsPrincipalFactory>());

        // A changed security stamp (e.g. new password, disabled account) ends existing sessions within 5 minutes.
        services.AddOptions<SecurityStampValidatorOptions>()
            .Configure<TimeProvider>((options, timeProvider) =>
            {
                options.ValidationInterval = SecurityStampCheckInterval;
                options.TimeProvider = timeProvider;
            });

        // The session cookie, the security stamp check, and the 8-hour limit all read the time from the
        // app's registered clock (the system clock in production), so they always agree.
        services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<TimeProvider>((options, timeProvider) => options.TimeProvider = timeProvider);

        services
            .AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                options.Cookie.Name = isDevelopment ? DevelopmentSessionCookieName : ProductionSessionCookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = securePolicy;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.Path = "/";

                // Idle timeout: each request while signed in slides the expiry forward.
                options.ExpireTimeSpan = SessionLifetime.IdleTimeout;
                options.SlidingExpiration = true;

                options.Events = new CookieAuthenticationEvents
                {
                    OnValidatePrincipal = ValidateSessionAsync,
                    // An API never redirects to a login page; it answers 401 or 403 as Problem Details.
                    OnRedirectToLogin = context => WriteProblemAsync(
                        context.HttpContext, StatusCodes.Status401Unauthorized, "Authentication required.",
                        "Sign in to continue."),
                    OnRedirectToAccessDenied = context => WriteProblemAsync(
                        context.HttpContext, StatusCodes.Status403Forbidden, "Access denied.",
                        "Your role does not have access to this resource."),
                };
            })
            // Identity's two-factor "remember me" cookie. This app has no two-factor sign-in, so it is never
            // issued, but Identity's security stamp check signs out of it when it ends a session.
            .AddCookie(IdentityConstants.TwoFactorRememberMeScheme, options =>
            {
                options.Cookie.Name = isDevelopment ? "TradeJobbook.TwoFactorRememberMe" : "__Host-TradeJobbook.TwoFactorRememberMe";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = securePolicy;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.Path = "/";
            });

        services.AddAuthorization(options =>
        {
            // Every endpoint requires a signed-in user unless it is explicitly marked [AllowAnonymous],
            // so a new endpoint is protected even if someone forgets to add [Authorize].
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

            options.AddPolicy(AuthorizationPolicies.ManageServiceRequests,
                policy => policy.RequireRole(Roles.BusinessOwner, Roles.Administrator));

            options.AddPolicy(AuthorizationPolicies.ManageTechnicians,
                policy => policy.RequireRole(Roles.BusinessOwner, Roles.Administrator));

            options.AddPolicy(AuthorizationPolicies.ManageWorkOrders,
                policy => policy.RequireRole(Roles.BusinessOwner, Roles.Administrator));

            options.AddPolicy(AuthorizationPolicies.TechnicianOnly, policy => policy.RequireRole(Roles.Technician));

            options.AddPolicy(AuthorizationPolicies.OwnerOnly, policy => policy.RequireRole(Roles.BusinessOwner));
        });

        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeaderName;
            options.Cookie.Name = isDevelopment ? "TradeJobbook.Antiforgery" : "__Host-TradeJobbook.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = securePolicy;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
        });

        services.AddRateLimiter(options =>
        {
            // Sign-in and change password each allow 10 attempts per 10 minutes from one client IP address,
            // counted separately, so guessing passwords is slow on both.
            options.AddPolicy(LoginRateLimitPolicy, PasswordAttemptLimiter);
            options.AddPolicy(ChangePasswordRateLimitPolicy, PasswordAttemptLimiter);

            options.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
                    ? wait
                    : LoginAttemptWindow / 10;
                context.HttpContext.Response.Headers.RetryAfter =
                    ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(AuthenticationSetup))
                    .LogWarning("Rate limit reached for {Path} from {RemoteIp}.",
                        context.HttpContext.Request.Path, context.HttpContext.Connection.RemoteIpAddress);

                var isPasswordChange = context.HttpContext.GetEndpoint()?.Metadata
                    .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == ChangePasswordRateLimitPolicy;

                var (title, detail) = isPasswordChange
                    ? ("Too many password change attempts.", "Too many password change attempts. Please wait and try again.")
                    : ("Too many sign-in attempts.", "Too many sign-in attempts. Please wait and try again.");

                await WriteProblemAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, title, detail);
            };
        });

        services.AddSingleton<PasswordTimingGuard>();
        services.AddHostedService<NoUsersWarningService>();

        return services;
    }

    private static RateLimitPartition<string> PasswordAttemptLimiter(HttpContext httpContext) =>
        RateLimitPartition.GetSlidingWindowLimiter(
            // Behind a reverse proxy, forwarded headers must be configured so this is the client's address.
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = LoginAttemptLimit,
                Window = LoginAttemptWindow,
                SegmentsPerWindow = 10,
                QueueLimit = 0,
            });

    /// <summary>
    /// Runs on every request that carries a session cookie, after the idle timeout has been checked.
    /// Enforces the fixed 8-hour limit (sliding renewals keep the original sign-in time, so they never
    /// extend it), then re-checks the user's security stamp at most every 5 minutes.
    /// </summary>
    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        var timeProvider = context.Options.TimeProvider
            ?? context.HttpContext.RequestServices.GetRequiredService<TimeProvider>();

        var hasSignInTime = context.Properties.Items.TryGetValue(SignedInAtItem, out var stored)
            && DateTimeOffset.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var signedInAt)
            && !SessionLifetime.HasReachedAbsoluteLimit(signedInAt, timeProvider.GetUtcNow());

        if (!hasSignInTime)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }

        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }

    internal static Task WriteProblemAsync(HttpContext httpContext, int statusCode, string title, string detail)
    {
        httpContext.Response.StatusCode = statusCode;

        return httpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails { Status = statusCode, Title = title, Detail = detail },
            })
            .AsTask();
    }
}
