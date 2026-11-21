using TradeJobbook.Application.Common;

namespace TradeJobbook.Infrastructure.Persistence.Seed;

/// <summary>
/// The three roles, with fixed IDs and concurrency stamps so the same records exist in every environment
/// and migrations stay stable. Never change these values once a migration containing them has been applied.
/// </summary>
public static class RoleSeed
{
    public sealed record Role(Guid Id, string Name, string ConcurrencyStamp);

    public static readonly Role BusinessOwner =
        new(new("39ca81bc-c734-4af6-97c3-876e4c07bccb"), Roles.BusinessOwner, "61258c75-6a65-476f-af63-6ba6c0ea88d6");

    public static readonly Role Administrator =
        new(new("0aaf4662-c49f-4b57-923c-4335d9cabb36"), Roles.Administrator, "fd3d4ae9-1e06-4b0e-badc-01008e761c42");

    public static readonly Role Technician =
        new(new("b0457099-e664-45ef-8973-4fac3cdca348"), Roles.Technician, "a4b3267b-9c4a-4110-9123-f422e4915b29");

    public static readonly IReadOnlyList<Role> All = [BusinessOwner, Administrator, Technician];
}
