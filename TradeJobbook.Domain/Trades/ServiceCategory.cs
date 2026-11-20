using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Trades;

/// <summary>
/// A configurable category of work within a trade type, such as "Blocked drain" under Plumbing.
/// Inactive categories cannot be selected for new service requests.
/// </summary>
public sealed class ServiceCategory
{
    public const int NameMaxLength = 100;

    public Guid Id { get; private set; }
    public Guid TradeTypeId { get; private set; }
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private ServiceCategory()
    {
    }

    public static ServiceCategory Create(Guid tradeTypeId, string name)
    {
        return new ServiceCategory
        {
            Id = Guid.NewGuid(),
            TradeTypeId = Guard.NotEmpty(tradeTypeId, "Trade type"),
            Name = Guard.Required(name, NameMaxLength, "Service category name"),
            IsActive = true
        };
    }

    public void Rename(string name)
    {
        Name = Guard.Required(name, NameMaxLength, "Service category name");
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
