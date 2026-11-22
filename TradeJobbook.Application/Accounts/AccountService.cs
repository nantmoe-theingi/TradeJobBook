using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Common;

namespace TradeJobbook.Application.Accounts;

/// <summary>Account actions a signed-in user performs on their own account.</summary>
public sealed class AccountService
{
    private readonly IUserAccounts _userAccounts;
    private readonly IAuditLog _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public AccountService(IUserAccounts userAccounts, IAuditLog auditLog, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _userAccounts = userAccounts;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    /// <summary>Changes the user's own password and records it in the audit log, in one transaction.</summary>
    public async Task ChangePasswordAsync(Guid userId, string? currentPassword, string? newPassword, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword))
        {
            throw new DomainException("Enter your current password and a new password.");
        }

        if (currentPassword == newPassword)
        {
            throw new DomainException("The new password must be different from the current password.");
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

        await _userAccounts.ChangePasswordAsync(userId, currentPassword, newPassword, ct);

        _auditLog.Add(AuditEvent.Create(
            AuditTargetType.User, userId, AuditAction.PasswordChanged, userId, details: null,
            _timeProvider.GetUtcNow().UtcDateTime));

        await _unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
