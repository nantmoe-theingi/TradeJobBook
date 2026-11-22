namespace TradeJobbook.Application.Accounts;

/// <summary>
/// Sign-in account operations (stored by ASP.NET Core Identity in the Infrastructure layer). Each method saves
/// immediately, so callers that also write other data run it inside an <see cref="Common.IUnitOfWork"/> transaction.
/// </summary>
/// <remarks>
/// Invalid input (email, name, password policy) is reported as a DomainException, an email address that already has
/// an account as a ConflictException, and an unknown user as a NotFoundException.
/// </remarks>
public interface IUserAccounts
{
    /// <summary>
    /// Creates an account with the Technician role that must change <paramref name="temporaryPassword"/> before it can
    /// use anything else. Returns the new user's ID.
    /// </summary>
    Task<Guid> CreateTechnicianAsync(string email, string displayName, TemporaryPassword temporaryPassword, CancellationToken ct);

    /// <summary>Returns true if the name changed.</summary>
    Task<bool> ChangeDisplayNameAsync(Guid userId, string displayName, CancellationToken ct);

    /// <summary>
    /// Replaces a Technician account's password with a temporary one that must be changed, clears any lockout, and
    /// renews the security stamp so the account's existing sessions end.
    /// </summary>
    Task IssueTemporaryPasswordAsync(Guid userId, TemporaryPassword temporaryPassword, CancellationToken ct);

    /// <summary>Renews the security stamp, so the account's existing sessions end at their next check (within 5 minutes).</summary>
    Task EndSessionsAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Checks the current password, sets the new one (which must meet the password policy), clears the
    /// must-change flag, and renews the security stamp.
    /// </summary>
    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct);
}
