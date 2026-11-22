namespace TradeJobbook.Application.Common;

/// <summary>The customer a request or work order is for.</summary>
public sealed record CustomerSummary(Guid Id, string Name, string? Phone, string? Email);

/// <summary>The property where the work is done.</summary>
public sealed record PropertySummary(Guid Id, string Address, string? AccessNotes);

/// <summary>A trade type or service category, by ID and name (which may since have been deactivated).</summary>
public sealed record NamedReference(Guid Id, string Name);
