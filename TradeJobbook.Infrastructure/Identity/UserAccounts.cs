using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeJobbook.Application.Accounts;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Common;

namespace TradeJobbook.Infrastructure.Identity;

/// <summary>
/// <see cref="IUserAccounts"/> on top of ASP.NET Core Identity. Passwords are only ever passed to Identity, which
/// stores a hash; they are never logged or included in error messages.
/// </summary>
internal sealed class UserAccounts : IUserAccounts
{
    private const string DuplicateEmailMessage = "An account with this email address already exists.";

    private readonly UserManager<ApplicationUser> _userManager;

    public UserAccounts(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<Guid> CreateTechnicianAsync(
        string email, string displayName, TemporaryPassword temporaryPassword, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(temporaryPassword);

        var normalisedEmail = email.Trim();

        if (normalisedEmail.Length == 0)
        {
            throw new DomainException("Email is required.");
        }

        var user = new ApplicationUser
        {
            UserName = normalisedEmail,
            Email = normalisedEmail,
            EmailConfirmed = true,
            DisplayName = NormaliseDisplayName(displayName),
            LockoutEnabled = true,
            MustChangePassword = true,
        };

        try
        {
            ThrowIfFailed(await _userManager.CreateAsync(user, temporaryPassword.Value));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two accounts created with the same email at the same moment: the database's unique index stops the second.
            throw new ConflictException(DuplicateEmailMessage);
        }

        ThrowIfFailed(await _userManager.AddToRoleAsync(user, Roles.Technician));

        return user.Id;
    }

    public async Task<bool> ChangeDisplayNameAsync(Guid userId, string displayName, CancellationToken ct)
    {
        var newName = NormaliseDisplayName(displayName);
        var user = await FindAsync(userId);

        if (user.DisplayName == newName)
        {
            return false;
        }

        user.DisplayName = newName;
        ThrowIfFailed(await _userManager.UpdateAsync(user));

        return true;
    }

    public async Task IssueTemporaryPasswordAsync(Guid userId, TemporaryPassword temporaryPassword, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(temporaryPassword);

        var user = await FindAsync(userId);

        if (!await _userManager.IsInRoleAsync(user, Roles.Technician))
        {
            throw new ConflictException("Temporary passwords can only be issued to Technician accounts.");
        }

        var errors = new List<IdentityError>();
        foreach (var validator in _userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(_userManager, user, temporaryPassword.Value);
            errors.AddRange(result.Errors);
        }

        if (errors.Count > 0)
        {
            ThrowIfFailed(IdentityResult.Failed(errors.ToArray()));
        }

        user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, temporaryPassword.Value);
        user.MustChangePassword = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;

        // Saves the changes above together with a new security stamp, which ends the account's existing sessions.
        ThrowIfFailed(await _userManager.UpdateSecurityStampAsync(user));
    }

    public async Task EndSessionsAsync(Guid userId, CancellationToken ct) =>
        ThrowIfFailed(await _userManager.UpdateSecurityStampAsync(await FindAsync(userId)));

    public async Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await FindAsync(userId);

        // Saved by ChangePasswordAsync together with the new password hash and security stamp, only if it succeeds.
        user.MustChangePassword = false;

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);

        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            throw new DomainException("The current password is incorrect.");
        }

        ThrowIfFailed(result);
    }

    private async Task<ApplicationUser> FindAsync(Guid userId) =>
        await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

    private static string NormaliseDisplayName(string displayName)
    {
        var trimmed = displayName.Trim();

        if (trimmed.Length == 0)
        {
            throw new DomainException("Name is required.");
        }

        if (trimmed.Length > ApplicationUser.DisplayNameMaxLength)
        {
            throw new DomainException($"Name must be {ApplicationUser.DisplayNameMaxLength} characters or fewer.");
        }

        return trimmed;
    }

    /// <summary>Converts an Identity failure into the Application's exceptions, with Identity's own descriptions.</summary>
    private static void ThrowIfFailed(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        var codes = result.Errors.Select(e => e.Code).ToList();

        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail)) || codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            throw new ConflictException(DuplicateEmailMessage);
        }

        if (codes.Contains(nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            throw new ConflictException("The account was changed by someone else at the same time. Reload and try again.");
        }

        throw new DomainException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
