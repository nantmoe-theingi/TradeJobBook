namespace TradeJobbook.Application.Common;

/// <summary>
/// Thrown when a use case refers to a record that does not exist.
/// </summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string entityName, Guid id)
        : base($"{entityName} '{id}' was not found.")
    {
        EntityName = entityName;
        Id = id;
    }

    public string EntityName { get; }
    public Guid Id { get; }
}
