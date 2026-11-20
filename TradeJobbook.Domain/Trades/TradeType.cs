using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Trades;

/// <summary>
/// A trade the business offers, such as Plumbing or Electrical.
/// </summary>
public sealed class TradeType
{
    public const int NameMaxLength = 100;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private TradeType()
    {
    }

    public static TradeType Create(string name)
    {
        return new TradeType
        {
            Id = Guid.NewGuid(),
            Name = Guard.Required(name, NameMaxLength, "Trade type name"),
            IsActive = true
        };
    }

    public void Rename(string name)
    {
        Name = Guard.Required(name, NameMaxLength, "Trade type name");
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
