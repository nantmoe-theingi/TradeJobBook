using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// Rejects state-changing requests (POST, PUT, PATCH, DELETE) unless they carry a valid antiforgery token
/// in the X-XSRF-TOKEN header, protecting cookie-authenticated requests against cross-site request forgery (CSRF).
/// Registered once for all controllers in Program.cs; safe methods such as GET are not checked.
/// </summary>
/// <remarks>
/// ASP.NET Core's [ValidateAntiForgeryToken] needs MVC's view services, which this API (controllers only)
/// doesn't register. This filter performs the same check with IAntiforgery and answers with Problem Details.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ValidateAntiforgeryHeaderAttribute : Attribute, IAsyncAuthorizationFilter
{
    public const string FailureTitle = "Request verification failed.";
    public const string FailureMessage = "The request could not be verified. Refresh the page and try again.";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;

        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
        {
            return;
        }

        var antiforgery = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException exception)
        {
            context.HttpContext.RequestServices.GetRequiredService<ILogger<ValidateAntiforgeryHeaderAttribute>>()
                .LogWarning("Antiforgery validation failed for {Method} {Path}: {Reason}",
                    method, context.HttpContext.Request.Path, exception.Message);

            await AuthenticationSetup.WriteProblemAsync(
                context.HttpContext, StatusCodes.Status400BadRequest, FailureTitle, FailureMessage);

            // The response has been written; stop the action from running.
            context.Result = new EmptyResultWithoutBody();
        }
    }

    private sealed class EmptyResultWithoutBody : Microsoft.AspNetCore.Mvc.IActionResult
    {
        public Task ExecuteResultAsync(Microsoft.AspNetCore.Mvc.ActionContext context) => Task.CompletedTask;
    }
}
