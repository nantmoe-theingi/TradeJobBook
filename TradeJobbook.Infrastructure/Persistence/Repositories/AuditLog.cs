using TradeJobbook.Application.Audit;
using TradeJobbook.Domain.Audit;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class AuditLog : IAuditLog
{
    private readonly AppDbContext _dbContext;

    public AuditLog(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        _dbContext.AuditEvents.Add(auditEvent);
    }
}
