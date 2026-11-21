namespace TradeJobbook.Api.Authentication;

/// <summary>Named authorization policies used on controllers.</summary>
public static class AuthorizationPolicies
{
    /// <summary>Create and look up customers, properties, and service requests (Scenario 1): Business Owner or Administrator.</summary>
    public const string ManageServiceRequests = nameof(ManageServiceRequests);
}
