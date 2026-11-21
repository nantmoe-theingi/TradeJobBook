namespace TradeJobbook.Application.Common;

/// <summary>
/// The MVP user roles from CLAUDE.md. Used for authorization checks and seeded into the database.
/// </summary>
public static class Roles
{
    public const string BusinessOwner = "BusinessOwner";
    public const string Administrator = "Administrator";
    public const string Technician = "Technician";
}
