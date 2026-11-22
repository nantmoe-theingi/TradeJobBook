using TradeJobbook.Application.Common;

namespace TradeJobbook.Api.Models.Common;

public sealed record CustomerSummaryResponse(Guid Id, string Name, string? Phone, string? Email)
{
    public static CustomerSummaryResponse From(CustomerSummary customer) =>
        new(customer.Id, customer.Name, customer.Phone, customer.Email);
}

public sealed record PropertySummaryResponse(Guid Id, string Address, string? AccessNotes)
{
    public static PropertySummaryResponse From(PropertySummary property) =>
        new(property.Id, property.Address, property.AccessNotes);
}

public sealed record NamedReferenceResponse(Guid Id, string Name)
{
    public static NamedReferenceResponse From(NamedReference reference) => new(reference.Id, reference.Name);
}
