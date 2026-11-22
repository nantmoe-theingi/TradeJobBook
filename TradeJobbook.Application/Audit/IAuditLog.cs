using TradeJobbook.Domain.Audit;

namespace TradeJobbook.Application.Audit;

public interface IAuditLog
{
    /// <summary>Adds the event to the current unit of work; it is saved with the change it describes.</summary>
    void Add(AuditEvent auditEvent);
}
