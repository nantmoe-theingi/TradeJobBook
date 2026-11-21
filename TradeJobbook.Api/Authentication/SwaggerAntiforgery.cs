namespace TradeJobbook.Api.Authentication;

/// <summary>
/// Lets Swagger UI's "Try it out" call the cookie-protected API in Development.
/// </summary>
public static class SwaggerAntiforgery
{
    /// <summary>
    /// A Swagger UI request interceptor (JavaScript). Before each POST, PUT, PATCH, or DELETE it fetches a
    /// fresh antiforgery token and adds it as the X-XSRF-TOKEN header. A fresh token is fetched each time
    /// because tokens are tied to the signed-in user, which changes when you sign in or out.
    /// </summary>
    public const string RequestInterceptor =
        """
        (request) => {
          const method = (request.method || 'GET').toUpperCase();
          if (['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes(method)) {
            return request;
          }
          return fetch('/api/auth/antiforgery', { credentials: 'same-origin' })
            .then((response) => response.json())
            .then((body) => {
              request.headers['X-XSRF-TOKEN'] = body.token;
              return request;
            });
        }
        """;
}
