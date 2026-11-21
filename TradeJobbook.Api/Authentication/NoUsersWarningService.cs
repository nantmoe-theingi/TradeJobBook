using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TradeJobbook.Api.Commands;
using TradeJobbook.Infrastructure.Identity;

namespace TradeJobbook.Api.Authentication;

/// <summary>
/// At startup, warns once if nobody can sign in yet. Runs in the background so it never delays or
/// blocks startup, and never creates an account itself.
/// </summary>
public sealed class NoUsersWarningService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NoUsersWarningService> _logger;

    public NoUsersWarningService(IServiceScopeFactory scopeFactory, ILogger<NoUsersWarningService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            if (!await userManager.Users.AnyAsync(stoppingToken))
            {
                _logger.LogWarning(
                    "No users exist. Nobody can sign in until you run: {Command}", CreateOwnerCommand.ExampleUsage);
            }
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception,
                "Could not check whether any users exist. Is the database running and the AddIdentity migration applied?");
        }
    }
}
