using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Identity;
using TradeJobbook.Infrastructure.Persistence;

namespace TradeJobbook.Api.Commands;

/// <summary>
/// One-off command that creates the first Business Owner account:
/// <c>dotnet run --project TradeJobbook.Api -- create-owner --email owner@example.co.nz --name "Owner Name"</c>
/// </summary>
/// <remarks>
/// The password is typed at a hidden prompt, so it is never stored in settings, environment variables,
/// or shell history, and never logged. The command only runs when no users exist at all, so it can't be
/// used later to add a second owner or replace someone's password. It exits without starting the web server.
/// </remarks>
public sealed class CreateOwnerCommand
{
    public const string Name = "create-owner";
    public const string ExampleUsage =
        "dotnet run --project TradeJobbook.Api -- create-owner --email <email> --name \"<display name>\"";

    public const int Succeeded = 0;
    public const int Failed = 1;
    public const int UsageError = 2;

    private const int MaxPasswordAttempts = 3;

    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPasswordPrompt _passwordPrompt;
    private readonly TextWriter _output;
    private readonly TextWriter _error;

    public CreateOwnerCommand(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IPasswordPrompt passwordPrompt,
        TextWriter output,
        TextWriter error)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _passwordPrompt = passwordPrompt;
        _output = output;
        _error = error;
    }

    public static bool IsRequested(string[] args) => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command with the API's services and the real terminal.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, string[] commandArgs)
    {
        await using var scope = services.CreateAsyncScope();

        var command = new CreateOwnerCommand(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            new ConsolePasswordPrompt(),
            Console.Out,
            Console.Error);

        return await command.ExecuteAsync(commandArgs);
    }

    /// <param name="args">The arguments after "create-owner".</param>
    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (!TryParseArguments(args, out var email, out var displayName, out var usageProblem))
        {
            _error.WriteLine(usageProblem);
            _error.WriteLine($"Usage: {ExampleUsage}");
            return UsageError;
        }

        if (!new EmailAddressAttribute().IsValid(email))
        {
            _error.WriteLine($"'{email}' is not a valid email address. Nothing was changed.");
            return Failed;
        }

        if (displayName.Length > ApplicationUser.DisplayNameMaxLength)
        {
            _error.WriteLine($"The name must be {ApplicationUser.DisplayNameMaxLength} characters or fewer. Nothing was changed.");
            return Failed;
        }

        if (!await DatabaseIsReadyAsync(cancellationToken))
        {
            return Failed;
        }

        if (await _userManager.Users.AnyAsync(cancellationToken))
        {
            _error.WriteLine("Users already exist; create-owner only runs on an empty user store. Nothing was changed.");
            return Failed;
        }

        var password = ReadConfirmedPassword();

        if (password is null)
        {
            _error.WriteLine($"Passwords did not match after {MaxPasswordAttempts} attempts. Nothing was changed.");
            return Failed;
        }

        var owner = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
            LockoutEnabled = true,
        };

        // Create the user and give them the role together, or not at all.
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var created = await _userManager.CreateAsync(owner, password);
        if (!created.Succeeded)
        {
            WriteErrors("The owner account could not be created:", created);
            return Failed;
        }

        var roleAdded = await _userManager.AddToRoleAsync(owner, Roles.BusinessOwner);
        if (!roleAdded.Succeeded)
        {
            WriteErrors("The owner account could not be given the Business Owner role:", roleAdded);
            return Failed;
        }

        await transaction.CommitAsync(cancellationToken);

        _output.WriteLine($"Business Owner {email} created. You can now sign in.");
        return Succeeded;
    }

    private static bool TryParseArguments(string[] args, out string email, out string displayName, out string problem)
    {
        email = string.Empty;
        displayName = string.Empty;
        problem = string.Empty;

        for (var i = 0; i < args.Length; i++)
        {
            var hasValue = i + 1 < args.Length;

            switch (args[i])
            {
                case "--email" when hasValue:
                    email = args[++i].Trim();
                    break;
                case "--name" when hasValue:
                    displayName = args[++i].Trim();
                    break;
                default:
                    problem = $"Unexpected or incomplete argument '{args[i]}'.";
                    return false;
            }
        }

        if (email.Length == 0)
        {
            problem = "--email is required.";
            return false;
        }

        if (displayName.Length == 0)
        {
            problem = "--name is required.";
            return false;
        }

        return true;
    }

    private async Task<bool> DatabaseIsReadyAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync(cancellationToken))
            {
                _error.WriteLine("Cannot connect to the database. Check that PostgreSQL is running and the connection string is set. Nothing was changed.");
                return false;
            }

            var pending = (await _dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();

            if (pending.Count > 0)
            {
                _error.WriteLine(
                    $"The database is missing {pending.Count} migration(s): {string.Join(", ", pending)}. " +
                    "Run: dotnet ef database update --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api. " +
                    "Nothing was changed.");
                return false;
            }

            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _error.WriteLine($"Cannot connect to the database ({exception.GetType().Name}). Check that PostgreSQL is running and the connection string is set. Nothing was changed.");
            return false;
        }
    }

    /// <summary>Asks for the password twice, up to 3 times. Returns null if they never match.</summary>
    private string? ReadConfirmedPassword()
    {
        for (var attempt = 1; attempt <= MaxPasswordAttempts; attempt++)
        {
            var password = _passwordPrompt.ReadPassword("Password: ");
            var confirmation = _passwordPrompt.ReadPassword("Confirm password: ");

            if (password.Length > 0 && password == confirmation)
            {
                return password;
            }

            _error.WriteLine(password.Length == 0 ? "The password cannot be empty." : "The passwords do not match.");
        }

        return null;
    }

    private void WriteErrors(string heading, IdentityResult result)
    {
        _error.WriteLine(heading);
        foreach (var error in result.Errors)
        {
            _error.WriteLine($"  - {error.Description}");
        }
        _error.WriteLine("Nothing was changed.");
    }
}
