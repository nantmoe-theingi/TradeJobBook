using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence.Configurations;

namespace TradeJobbook.Infrastructure.Persistence;

internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _dbContext;

    public UnitOfWork(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) =>
        new Transaction(await _dbContext.Database.BeginTransactionAsync(ct));

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A row version check failed: someone else saved the same record after it was loaded.
            throw new ConflictException(ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: AppointmentConfiguration.NoTechnicianOverlapConstraint
        })
        {
            // The database's final guarantee against double booking; the application checks normally catch this first.
            throw new ConflictException("The technician already has an appointment at that time.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppointmentConfiguration.OneScheduledPerWorkOrderIndex
        })
        {
            throw new ConflictException("This work order already has a scheduled appointment.");
        }
    }

    public const string ConcurrencyConflictMessage = "Someone else changed this record at the same time. Reload it and try again.";

    private sealed class Transaction : IUnitOfWorkTransaction
    {
        private readonly IDbContextTransaction _transaction;

        public Transaction(IDbContextTransaction transaction) => _transaction = transaction;

        public Task CommitAsync(CancellationToken ct) => _transaction.CommitAsync(ct);

        // Disposing an uncommitted transaction rolls it back.
        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
