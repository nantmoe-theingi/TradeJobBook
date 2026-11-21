using TradeJobbook.Api.Authentication;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>
/// Adds the current antiforgery token to state-changing requests, like the real frontend does.
/// Leaves requests alone when no token has been set, or when a test sets the header itself.
/// </summary>
public sealed class AntiforgeryHeaderHandler : DelegatingHandler
{
    public string? Token { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var isSafeMethod = request.Method == HttpMethod.Get || request.Method == HttpMethod.Head || request.Method == HttpMethod.Options;

        if (Token is not null && !isSafeMethod && !request.Headers.Contains(AuthenticationSetup.AntiforgeryHeaderName))
        {
            request.Headers.Add(AuthenticationSetup.AntiforgeryHeaderName, Token);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
