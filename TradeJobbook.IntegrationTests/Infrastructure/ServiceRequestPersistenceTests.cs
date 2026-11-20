using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.IntegrationTests.Infrastructure;

[Collection(PostgresCollection.Name)]
public sealed class ServiceRequestPersistenceTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private TestDatabase _database = null!;
    private Customer _customer = null!;
    private Property _property = null!;

    public ServiceRequestPersistenceTests(PostgresFixture postgres) => _postgres = postgres;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(_postgres);

        _customer = Customer.Create("Jane", "Smith", null, "021", null, null, DateTime.UtcNow);
        _property = Property.Create(_customer.Id, "1 Queen Street", null, "Auckland", null, null, DateTime.UtcNow);

        await using var scope = _database.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICustomerRepository>().AddAsync(_customer, default);
        await scope.ServiceProvider.GetRequiredService<IPropertyRepository>().AddAsync(_property, default);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    /// <summary>Builds a request against the seeded Plumbing / Blocked drain records, loaded as the service would.</summary>
    private async Task<ServiceRequest> NewRequestAsync(string referenceNumber, int photoCount)
    {
        await using var scope = _database.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ITradeCatalogRepository>();
        var tradeType = (await catalog.GetTradeTypeByIdAsync(TradeTypeSeed.PlumbingId, default))!;
        var category = (await catalog.GetServiceCategoryByIdAsync(ServiceCategorySeed.BlockedDrain.Id, default))!;

        var request = ServiceRequest.Create(
            referenceNumber, _customer, _property, tradeType, category, "Blocked sink", "Kitchen sink is blocked",
            ServiceRequestPriority.High, ServiceRequestSource.Phone, null, DateTime.UtcNow);

        for (var i = 0; i < photoCount; i++)
        {
            request.AddAttachment($"photo{i}.jpg", $"2026/11/{referenceNumber}-{i}.jpg", "image/jpeg", 1000 + i, DateTime.UtcNow);
        }

        return request;
    }

    [Fact]
    public async Task AddAsync_SavesRequestAndAttachmentsInOneSave()
    {
        var request = await NewRequestAsync("SR-TEST-1", photoCount: 3);

        await using (var scope = _database.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IServiceRequestRepository>().AddAsync(request, default);
        }

        await using (var scope = _database.CreateScope())
        {
            var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceRequests
                .AsNoTracking()
                .Include(r => r.Attachments)
                .SingleAsync(r => r.Id == request.Id);

            Assert.Equal("SR-TEST-1", saved.ReferenceNumber);
            Assert.Equal(ServiceRequestStatus.New, saved.Status);
            Assert.Equal(ServiceRequestPriority.High, saved.Priority);
            Assert.Equal(3, saved.Attachments.Count);
            Assert.All(saved.Attachments, a => Assert.Equal(request.Id, a.ServiceRequestId));
        }
    }

    [Fact]
    public async Task AddAsync_DuplicateReference_SavesNeitherRequestNorAttachments()
    {
        await using (var scope = _database.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IServiceRequestRepository>()
                .AddAsync(await NewRequestAsync("SR-DUPLICATE", photoCount: 1), default);
        }

        var duplicate = await NewRequestAsync("SR-DUPLICATE", photoCount: 2);

        await using (var scope = _database.CreateScope())
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => scope.ServiceProvider.GetRequiredService<IServiceRequestRepository>().AddAsync(duplicate, default));
        }

        await using (var scope = _database.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.ServiceRequests.AnyAsync(r => r.Id == duplicate.Id));
            Assert.False(await db.ServiceRequestAttachments.AnyAsync(a => a.ServiceRequestId == duplicate.Id));
            Assert.Equal(1, await db.ServiceRequestAttachments.CountAsync());
        }
    }

    [Fact]
    public async Task NumberGenerator_StartsAtSR000001AndIncrements()
    {
        await using var scope = _database.CreateScope();
        var generator = scope.ServiceProvider.GetRequiredService<IServiceRequestNumberGenerator>();

        Assert.Equal("SR-000001", await generator.NextAsync(default));
        Assert.Equal("SR-000002", await generator.NextAsync(default));
    }

    [Fact]
    public async Task NumberGenerator_ConcurrentCallers_AllGetDifferentNumbers()
    {
        // Each caller uses its own scope, so its own DbContext and database connection.
        var numbers = await Task.WhenAll(Enumerable.Range(0, 100).Select(async _ =>
        {
            await using var scope = _database.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IServiceRequestNumberGenerator>().NextAsync(default);
        }));

        Assert.Equal(100, numbers.Distinct().Count());
        Assert.All(numbers, n => Assert.Matches(new Regex(@"^SR-\d{6}$"), n));
    }
}
