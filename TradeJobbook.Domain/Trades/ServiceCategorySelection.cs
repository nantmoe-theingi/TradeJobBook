using TradeJobbook.Domain.Common;

namespace TradeJobbook.Domain.Trades;

/// <summary>
/// The rule for choosing a trade type and service category for a job, shared by service requests and work orders.
/// </summary>
internal static class ServiceCategorySelection
{
    public static void EnsureSelectable(TradeType tradeType, ServiceCategory serviceCategory)
    {
        ArgumentNullException.ThrowIfNull(tradeType);
        ArgumentNullException.ThrowIfNull(serviceCategory);

        if (serviceCategory.TradeTypeId != tradeType.Id)
        {
            throw new DomainException("The selected service category does not belong to the selected trade type.");
        }

        if (!tradeType.IsActive)
        {
            throw new DomainException("The selected trade type is not active.");
        }

        if (!serviceCategory.IsActive)
        {
            throw new DomainException("The selected service category is not active.");
        }
    }
}
