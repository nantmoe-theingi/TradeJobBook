using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeJobbook.Application.Common;
using TradeJobbook.Infrastructure.Persistence;
using TradeJobbook.Infrastructure.Persistence.Seed;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Scenario 2, step 3: the request inbox, viewing a request with its photos, and marking it reviewed.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ServiceRequestReviewApiTests : ApiTestBase
{
    public ServiceRequestReviewApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    private static readonly string AnyId = Guid.NewGuid().ToString();

    /// <summary>The new request review and work order endpoints (Business Owner and Administrator only).</summary>
    public static TheoryData<string, string> OfficeEndpoints => new()
    {
        { "GET", "/api/service-requests" },
        { "GET", $"/api/service-requests/{AnyId}" },
        { "GET", $"/api/service-requests/{AnyId}/attachments/{AnyId}" },
        { "POST", $"/api/service-requests/{AnyId}/review" },
        { "POST", $"/api/service-requests/{AnyId}/convert" },
        { "GET", "/api/work-orders" },
        { "GET", $"/api/work-orders/{AnyId}" },
        { "PUT", $"/api/work-orders/{AnyId}" },
    };

    private Task<HttpResponseMessage> ReviewAsync(Guid id, string? note = null) =>
        Client.PostAsJsonAsync($"/api/service-requests/{id}/review", new { note });

    // ---- access -----------------------------------------------------------------

    [Theory]
    [MemberData(nameof(OfficeEndpoints))]
    public async Task Anonymous_Gets401(string method, string url)
    {
        var (anonymous, _) = CreateBrowserClient();

        var response = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(OfficeEndpoints))]
    public async Task Technician_Gets403(string method, string url)
    {
        var (technician, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(technician, antiforgery, "tech@example.co.nz", Roles.Technician);

        var response = await technician.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task BusinessOwner_CanReviewAndConvert()
    {
        var id = await CreateServiceRequestAsync();
        var (owner, antiforgery) = CreateBrowserClient();
        await SignInAsNewUserAsync(owner, antiforgery, "owner@example.co.nz", Roles.BusinessOwner);

        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync($"/api/service-requests/{id}/review", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync($"/api/service-requests/{id}/convert", new { })).StatusCode);
    }

    // ---- inbox ------------------------------------------------------------------

    [Fact]
    public async Task List_ReturnsNewestFirst_AndCanFilterByStatus()
    {
        var first = await CreateServiceRequestAsync();
        var second = await CreateServiceRequestAsync(("sink.jpg", "image/jpeg", TestImages.Jpeg()));
        await ReviewAsync(first);

        var all = (await ReadJsonAsync(await Client.GetAsync("/api/service-requests"))).EnumerateArray().ToList();
        var onlyNew = (await ReadJsonAsync(await Client.GetAsync("/api/service-requests?status=New"))).EnumerateArray().ToList();

        Assert.Equal(new[] { second, first }, all.Select(r => r.GetProperty("id").GetGuid()));
        Assert.Equal(new[] { "New", "Reviewed" }, all.Select(r => r.GetProperty("status").GetString()));
        var row = all[0];
        Assert.Equal("SR-000002", row.GetProperty("referenceNumber").GetString());
        Assert.Equal("Jane Smith", row.GetProperty("customerName").GetString());
        Assert.Equal("22 Queen Street, Auckland", row.GetProperty("propertyAddress").GetString());
        Assert.Equal(("Plumbing", "Blocked drain"), (row.GetProperty("tradeTypeName").GetString(), row.GetProperty("serviceCategoryName").GetString()));
        Assert.Equal(1, row.GetProperty("attachmentCount").GetInt32());
        Assert.Equal(new[] { second }, onlyNew.Select(r => r.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task List_UnknownStatus_Returns400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/service-requests?status=Archived")).StatusCode);
    }

    // ---- viewing a request ------------------------------------------------------------

    [Fact]
    public async Task Get_ReturnsTheJobCustomerPropertyAndPhotos_WithoutStoragePaths()
    {
        var id = await CreateServiceRequestAsync(("sink.jpg", "image/jpeg", TestImages.Jpeg()));

        var response = await Client.GetAsync($"/api/service-requests/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var body = await ReadJsonAsync(response);
        Assert.Equal(("New", "High", "Phone"), (body.GetProperty("status").GetString(), body.GetProperty("priority").GetString(), body.GetProperty("source").GetString()));
        Assert.Equal("Jane Smith", body.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("021 555 1234", body.GetProperty("customer").GetProperty("phone").GetString());
        Assert.Equal("22 Queen Street, Auckland", body.GetProperty("property").GetProperty("address").GetString());
        Assert.Equal("Blocked drain", body.GetProperty("serviceCategory").GetProperty("name").GetString());
        Assert.Equal("sink.jpg", Assert.Single(body.GetProperty("attachments").EnumerateArray()).GetProperty("originalFileName").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("review").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("conversion").ValueKind);
        Assert.DoesNotContain("storagePath", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Get_UnknownRequest_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/service-requests/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Create_NowReturnsALocationHeader_ThatLeadsToTheRequest()
    {
        var customerId = await CreateCustomerAsync();
        var propertyId = await CreatePropertyAsync(customerId);
        var form = new MultipartFormDataContent
        {
            { new StringContent(customerId.ToString()), "customerId" },
            { new StringContent(propertyId.ToString()), "propertyId" },
            { new StringContent(TradeTypeSeed.PlumbingId.ToString()), "tradeTypeId" },
            { new StringContent(ServiceCategorySeed.BlockedDrain.Id.ToString()), "serviceCategoryId" },
            { new StringContent("Blocked sink"), "title" },
            { new StringContent("Kitchen sink is blocked"), "description" },
            { new StringContent("Normal"), "priority" },
            { new StringContent("Email"), "source" },
        };

        var created = await Client.PostAsync("/api/service-requests", form);
        var id = (await ReadJsonAsync(created)).GetProperty("id").GetGuid();

        Assert.Equal($"/api/service-requests/{id}", created.Headers.Location?.AbsolutePath);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(created.Headers.Location)).StatusCode);
    }

    // ---- photos -------------------------------------------------------------------------

    [Fact]
    public async Task Attachment_ReturnsThePhoto_InlineAndUncached()
    {
        var photo = TestImages.Png(4096);
        var id = await CreateServiceRequestAsync(("drain.png", "image/png", photo));
        var attachmentId = (await ReadJsonAsync(await Client.GetAsync($"/api/service-requests/{id}")))
            .GetProperty("attachments")[0].GetProperty("id").GetGuid();

        var response = await Client.GetAsync($"/api/service-requests/{id}/attachments/{attachmentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(photo, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Attachment_OfAnotherRequest_Returns404()
    {
        var withPhoto = await CreateServiceRequestAsync(("sink.jpg", "image/jpeg", TestImages.Jpeg()));
        var other = await CreateServiceRequestAsync();
        var attachmentId = (await ReadJsonAsync(await Client.GetAsync($"/api/service-requests/{withPhoto}")))
            .GetProperty("attachments")[0].GetProperty("id").GetGuid();

        var response = await Client.GetAsync($"/api/service-requests/{other}/attachments/{attachmentId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Attachment_WhoseFileIsMissingFromStorage_Returns404()
    {
        var id = await CreateServiceRequestAsync(("sink.jpg", "image/jpeg", TestImages.Jpeg()));
        var attachmentId = (await ReadJsonAsync(await Client.GetAsync($"/api/service-requests/{id}")))
            .GetProperty("attachments")[0].GetProperty("id").GetGuid();
        foreach (var file in Directory.GetFiles(Database.StoragePath, "*", SearchOption.AllDirectories))
        {
            File.Delete(file);
        }

        var response = await Client.GetAsync($"/api/service-requests/{id}/attachments/{attachmentId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- reviewing ------------------------------------------------------------------------

    [Fact]
    public async Task Review_MarksTheRequestReviewed_WithWhoWhenAndNote()
    {
        var id = await CreateServiceRequestAsync();

        var response = await ReviewAsync(id, "  Customer confirmed access via side gate  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Reviewed", body.GetProperty("status").GetString());
        var review = body.GetProperty("review");
        Assert.Equal(await UserIdOfAsync(SignedInAdministratorEmail), review.GetProperty("reviewedByUserId").GetGuid());
        Assert.Equal("Test Administrator", review.GetProperty("reviewedByName").GetString());
        Assert.Equal("Customer confirmed access via side gate", review.GetProperty("note").GetString());
        Assert.True(DateTime.UtcNow - review.GetProperty("reviewedAtUtc").GetDateTime().ToUniversalTime() < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Review_WithoutABodyOrNote_IsAllowed()
    {
        var id = await CreateServiceRequestAsync();

        var response = await Client.PostAsync($"/api/service-requests/{id}/review", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, (await ReadJsonAsync(response)).GetProperty("review").GetProperty("note").ValueKind);
    }

    [Fact]
    public async Task Review_Twice_Returns409()
    {
        var id = await CreateServiceRequestAsync();
        await ReviewAsync(id, "First");

        var response = await ReviewAsync(id, "Second");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This service request has already been reviewed.", await ReadProblemDetailAsync(response));
        Assert.Equal("First", (await ReadJsonAsync(await Client.GetAsync($"/api/service-requests/{id}"))).GetProperty("review").GetProperty("note").GetString());
    }

    [Fact]
    public async Task Review_NoteTooLong_Returns400_AndStaysNew()
    {
        var id = await CreateServiceRequestAsync();

        var response = await ReviewAsync(id, new string('a', 501));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("New", (await ReadJsonAsync(await Client.GetAsync($"/api/service-requests/{id}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Review_UnknownRequest_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await ReviewAsync(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Review_FiveAtTheSameTime_ExactlyOneSucceeds()
    {
        var id = await CreateServiceRequestAsync();

        var responses = await Task.WhenAll(Enumerable.Range(1, 5).Select(i => ReviewAsync(id, $"Reviewer {i}")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Review_DoesNotChangeTheRequestsJobDetails()
    {
        var id = await CreateServiceRequestAsync();
        await ReviewAsync(id);

        await using var scope = Database.CreateScope();
        var request = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceRequests.AsNoTracking().SingleAsync(r => r.Id == id);
        Assert.Equal(("Blocked sink", "Kitchen sink is blocked"), (request.Title, request.Description));
    }
}
