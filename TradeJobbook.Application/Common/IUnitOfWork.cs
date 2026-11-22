namespace TradeJobbook.Application.Common;

/// <summary>
/// Saves tracked changes, and groups several saves into one database transaction so that a change and its audit
/// record are stored together or not at all.
/// </summary>
public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);
}

/// <summary>A database transaction. Disposing it without committing rolls everything back.</summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}
