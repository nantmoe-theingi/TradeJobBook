using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.Costing;

/// <summary>Reads and loads the records used for job costing (Scenario 4).</summary>
public interface ICostingRepository
{
    /// <summary>
    /// The technician's cost rates, newest effective date first, with the rate that applies on <paramref name="today"/>;
    /// null if there is no such technician.
    /// </summary>
    Task<TechnicianCostRatesResult?> GetCostRatesAsync(Guid technicianId, DateOnly today, CancellationToken ct);

    /// <summary>
    /// Locks the technician's row until the current transaction ends, then loads the technician with their cost rates.
    /// Must be called inside a transaction.
    /// </summary>
    Task<Technician?> GetTechnicianForCostRateChangeAsync(Guid technicianId, CancellationToken ct);

    /// <summary>The work order's charge, material lines and cost lines; null if there is no such work order.</summary>
    Task<WorkOrderCostingResult?> GetWorkOrderCostingAsync(Guid workOrderId, CancellationToken ct);

    /// <summary>
    /// Locks the work order's row until the current transaction ends, then loads it with its material lines and cost
    /// lines. Must be called inside a transaction.
    /// </summary>
    Task<WorkOrder?> GetWorkOrderForCostingAsync(Guid workOrderId, CancellationToken ct);
}
