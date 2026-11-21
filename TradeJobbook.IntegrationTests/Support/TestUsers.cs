using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.IntegrationTests.Support;

/// <summary>Creates staff accounts directly in a test database (no create-owner command, no secrets).</summary>
public static class TestUsers
{
    public const string Password = "Correct-Horse-42";

    public static async Task<ApplicationUser> CreateAsync(
        TestDatabase database,
        string email = "admin@example.co.nz",
        string role = Roles.Administrator,
        string displayName = "Test Administrator",
        string password = Password)
    {
        await using var scope = database.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = displayName };
        AssertSucceeded(await userManager.CreateAsync(user, password));
        AssertSucceeded(await userManager.AddToRoleAsync(user, role));

        return user;
    }

    private static void AssertSucceeded(IdentityResult result) =>
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));
}
