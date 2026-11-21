using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Api.Commands;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure;
using TradeJobbook.Infrastructure.Identity;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class CreateOwnerCommandTests : IAsyncLifetime
{
    private const string StrongPassword = "Owner-Password-2026";

    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public CreateOwnerCommandTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync() => _database = await TestDatabase.CreateAsync(_postgres);

    public async Task DisposeAsync() => await _database.DisposeAsync();

    /// <summary>Supplies typed passwords in order, like a person at the hidden prompt.</summary>
    private sealed class ScriptedPasswordPrompt(params string[] answers) : IPasswordPrompt
    {
        private readonly Queue<string> _answers = new(answers);
        public string ReadPassword(string prompt) => _answers.Count > 0 ? _answers.Dequeue() : string.Empty;
    }

    private async Task<int> RunAsync(IServiceProvider services, IPasswordPrompt prompt, params string[] args)
    {
        await using var scope = services.CreateAsyncScope();
        var command = new CreateOwnerCommand(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            prompt, _output, _error);
        return await command.ExecuteAsync(args);
    }

    private Task<int> RunAsync(IPasswordPrompt prompt, params string[] args) => RunAsync(_database.Services, prompt, args);

    private async Task<int> UserCountAsync()
    {
        await using var scope = _database.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().Users.CountAsync();
    }

    [Fact]
    public async Task CreatesTheFirstBusinessOwner()
    {
        var exitCode = await RunAsync(new ScriptedPasswordPrompt(StrongPassword, StrongPassword),
            "--email", "owner@example.co.nz", "--name", "Mere Owner");

        Assert.Equal(CreateOwnerCommand.Succeeded, exitCode);
        Assert.Contains("Business Owner owner@example.co.nz created.", _output.ToString());

        await using var scope = _database.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var owner = await userManager.FindByEmailAsync("owner@example.co.nz");
        Assert.NotNull(owner);
        Assert.Equal("Mere Owner", owner.DisplayName);
        Assert.True(owner.EmailConfirmed);
        Assert.True(await userManager.CheckPasswordAsync(owner, StrongPassword));
        Assert.Equal(new[] { Roles.BusinessOwner }, await userManager.GetRolesAsync(owner));
    }

    [Fact]
    public async Task RefusesWhenAnyUserAlreadyExists()
    {
        await TestUsers.CreateAsync(_database, "admin@example.co.nz", Roles.Administrator);

        var exitCode = await RunAsync(new ScriptedPasswordPrompt(StrongPassword, StrongPassword),
            "--email", "second-owner@example.co.nz", "--name", "Second Owner");

        Assert.Equal(CreateOwnerCommand.Failed, exitCode);
        Assert.Contains("Users already exist", _error.ToString());
        Assert.Equal(1, await UserCountAsync());
    }

    [Fact]
    public async Task RejectsAWeakPassword_WithIdentitysReasons_AndCreatesNothing()
    {
        var exitCode = await RunAsync(new ScriptedPasswordPrompt("short", "short"),
            "--email", "owner@example.co.nz", "--name", "Mere Owner");

        Assert.Equal(CreateOwnerCommand.Failed, exitCode);
        Assert.Contains("at least 12 characters", _error.ToString());
        Assert.Contains("Nothing was changed.", _error.ToString());
        Assert.Equal(0, await UserCountAsync());
    }

    [Fact]
    public async Task GivesUpAfterThreeMismatchedPasswords()
    {
        var exitCode = await RunAsync(
            new ScriptedPasswordPrompt(StrongPassword, "different-1", StrongPassword, "different-2", StrongPassword, "different-3"),
            "--email", "owner@example.co.nz", "--name", "Mere Owner");

        Assert.Equal(CreateOwnerCommand.Failed, exitCode);
        Assert.Contains("did not match after 3 attempts", _error.ToString());
        Assert.Equal(0, await UserCountAsync());
    }

    [Theory]
    [InlineData("--name", "Mere Owner")]
    [InlineData("--email", "owner@example.co.nz")]
    [InlineData("--email")]
    [InlineData("--unknown", "x")]
    public async Task MissingOrUnknownArguments_ShowUsage(params string[] args)
    {
        var exitCode = await RunAsync(new ScriptedPasswordPrompt(), args);

        Assert.Equal(CreateOwnerCommand.UsageError, exitCode);
        Assert.Contains("Usage:", _error.ToString());
        Assert.Equal(0, await UserCountAsync());
    }

    [Fact]
    public async Task RejectsAnInvalidEmail()
    {
        var exitCode = await RunAsync(new ScriptedPasswordPrompt(StrongPassword, StrongPassword), "--email", "not-an-email", "--name", "Mere Owner");

        Assert.Equal(CreateOwnerCommand.Failed, exitCode);
        Assert.Contains("is not a valid email address", _error.ToString());
    }

    [Fact]
    public async Task ReportsMissingMigrations_AndChangesNothing()
    {
        // A database migrated only up to the migration before AddIdentity.
        var services = BuildServices(_postgres.ConnectionStringFor($"test_{Guid.NewGuid():N}"));
        await using (var scope = services.CreateAsyncScope())
        {
            var migrator = scope.ServiceProvider.GetRequiredService<AppDbContext>().GetService<IMigrator>();
            await migrator.MigrateAsync("20261120071731_SeedStartingServiceCategories");
        }

        var exitCode = await RunAsync(services, new ScriptedPasswordPrompt(StrongPassword, StrongPassword),
            "--email", "owner@example.co.nz", "--name", "Mere Owner");

        Assert.Equal(CreateOwnerCommand.Failed, exitCode);
        Assert.Contains("_AddIdentity", _error.ToString());
        Assert.Contains("dotnet ef database update", _error.ToString());
    }

    [Fact]
    public async Task ReportsAnUnreachableDatabase()
    {
        var services = BuildServices("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2");

        var exitCode = await RunAsync(services, new ScriptedPasswordPrompt(StrongPassword, StrongPassword),
            "--email", "owner@example.co.nz", "--name", "Mere Owner");

        Assert.Equal(CreateOwnerCommand.Failed, exitCode);
        Assert.Contains("Cannot connect to the database", _error.ToString());
    }

    [Fact]
    public async Task NeverWritesThePasswordToItsOutput()
    {
        await RunAsync(new ScriptedPasswordPrompt(StrongPassword, StrongPassword), "--email", "owner@example.co.nz", "--name", "Mere Owner");

        Assert.DoesNotContain(StrongPassword, _output.ToString() + _error.ToString());
    }

    private static ServiceProvider BuildServices(string connectionString) =>
        new ServiceCollection()
            .AddLogging()
            .AddInfrastructure(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:TradeJobbook"] = connectionString })
                .Build())
            .BuildServiceProvider();
}
