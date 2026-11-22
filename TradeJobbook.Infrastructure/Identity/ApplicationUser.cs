using Microsoft.AspNetCore.Identity;

namespace TradeJobbook.Infrastructure.Identity;

/// <summary>
/// A staff member who can sign in (Business Owner, Administrator, or Technician).
/// Stored by ASP.NET Core Identity; the user name is the email address.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public const int DisplayNameMaxLength = 100;

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// True after a temporary password is issued. Until the user chooses their own password, the API only allows
    /// signing out, reading the current user, getting an antiforgery token, and changing the password.
    /// </summary>
    public bool MustChangePassword { get; set; }
}
