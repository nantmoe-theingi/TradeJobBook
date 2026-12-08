namespace TradeJobbook.Api.Authentication;

/// <summary>Named authorization policies used on controllers.</summary>
public static class AuthorizationPolicies
{
    /// <summary>Create and look up customers, properties, and service requests (Scenario 1): Business Owner or Administrator.</summary>
    public const string ManageServiceRequests = nameof(ManageServiceRequests);

    /// <summary>Add technicians and manage their accounts and profiles (Scenario 2): Business Owner or Administrator.</summary>
    public const string ManageTechnicians = nameof(ManageTechnicians);

    /// <summary>Review and convert service requests, and view and edit work orders (Scenario 2): Business Owner or Administrator.</summary>
    public const string ManageWorkOrders = nameof(ManageWorkOrders);

    /// <summary>A technician's own My jobs screen (Scenario 2): Technician role only.</summary>
    public const string TechnicianOnly = nameof(TechnicianOnly);

    /// <summary>Technician cost rates and job profitability (Scenario 4): Business Owner only.</summary>
    public const string OwnerOnly = nameof(OwnerOnly);
}
