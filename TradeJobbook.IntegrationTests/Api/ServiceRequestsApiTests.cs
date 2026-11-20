using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TradeJobbook.IntegrationTests.Support;
using TradeJobbook.Infrastructure.Persistence.Seed;

namespace TradeJobbook.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class ServiceRequestsApiTests : ApiTestBase
{
    public ServiceRequestsApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    /// <summary>Builds a valid multipart form; overrides replace a field, and a null value removes it.</summary>
    private async Task<MultipartFormDataContent> FormAsync(
        Dictionary<string, string?>? overrides = null,
        params (string FileName, string ContentType, byte[] Bytes)[] photos)
    {
        var customerId = await CreateCustomerAsync();
        var propertyId = await CreatePropertyAsync(customerId);

        var fields = new Dictionary<string, string?>
        {
            ["customerId"] = customerId.ToString(),
            ["propertyId"] = propertyId.ToString(),
            ["tradeTypeId"] = TradeTypeSeed.PlumbingId.ToString(),
            ["serviceCategoryId"] = ServiceCategorySeed.BlockedDrain.Id.ToString(),
            ["title"] = "Blocked sink",
            ["description"] = "Kitchen sink is blocked",
            ["priority"] = "Urgent",
            ["source"] = "Phone"
        };

        foreach (var (key, value) in overrides ?? new())
        {
            fields[key] = value;
        }

        var form = new MultipartFormDataContent();

        foreach (var (key, value) in fields.Where(f => f.Value is not null))
        {
            form.Add(new StringContent(value!), key);
        }

        foreach (var (fileName, contentType, bytes) in photos)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(part, "photos", fileName);
        }

        return form;
    }

    private Task<HttpResponseMessage> PostAsync(HttpContent content) => Client.PostAsync("/api/service-requests", content);

    [Fact]
    public async Task Post_ValidRequestWithPhotos_Returns201AndStoresFiles()
    {
        var response = await PostAsync(await FormAsync(null,
            ("sink.jpg", "image/jpeg", TestImages.Jpeg()),
            ("drain.png", "image/png", TestImages.Png()),
            ("IMG_0001.HEIC", "image/heic", TestImages.Heic())));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var body = await ReadJsonAsync(response);

        Assert.Equal("SR-000001", body.GetProperty("referenceNumber").GetString());
        Assert.Equal("Urgent", body.GetProperty("priority").GetString());
        Assert.Equal("New", body.GetProperty("status").GetString());
        Assert.Equal(
            new[] { "sink.jpg", "drain.png", "IMG_0001.HEIC" },
            body.GetProperty("attachments").EnumerateArray().Select(a => a.GetProperty("originalFileName").GetString()));
        Assert.DoesNotContain("storagePath", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, Database.StoredFileCount());
    }

    [Fact]
    public async Task Post_WithoutPhotos_Returns201()
    {
        var response = await PostAsync(await FormAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Empty((await ReadJsonAsync(response)).GetProperty("attachments").EnumerateArray());
    }

    public static TheoryData<string, (string, string, byte[])[], string> RejectedUploads => new()
    {
        {
            "eleven photos",
            Enumerable.Range(1, 11).Select(i => ($"{i}.jpg", "image/jpeg", TestImages.Jpeg())).ToArray(),
            "A service request can have at most 10 photos."
        },
        {
            "over 10 MB",
            new[] { ("big.jpg", "image/jpeg", TestImages.Jpeg(10 * 1024 * 1024 + 1)) },
            "Photo 'big.jpg' is larger than 10 MB."
        },
        {
            "unsupported type",
            new[] { ("animation.gif", "image/gif", TestImages.Gif()) },
            "Photo 'animation.gif' has an unsupported type. Only JPEG, PNG, and HEIC photos are allowed."
        },
        {
            "content does not match type",
            new[] { ("ok.jpg", "image/jpeg", TestImages.Jpeg()), ("fake.jpg", "image/jpeg", TestImages.Png()) },
            "Photo 'fake.jpg' is not a valid JPEG file."
        }
    };

    [Theory]
    [MemberData(nameof(RejectedUploads))]
    public async Task Post_RejectedUpload_Returns400AndStoresNothing(
        string scenario, (string, string, byte[])[] photos, string expectedDetail)
    {
        var response = await PostAsync(await FormAsync(null, photos));

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{scenario}: expected 400, got {(int)response.StatusCode}");
        Assert.Equal(expectedDetail, await ReadProblemDetailAsync(response));
        Assert.Equal(0, Database.StoredFileCount());
    }

    [Fact]
    public async Task Post_MissingCustomerId_Returns400ValidationProblem()
    {
        var response = await PostAsync(await FormAsync(new() { ["customerId"] = null }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadJsonAsync(response)).GetProperty("errors").TryGetProperty("CustomerId", out _));
    }

    [Fact]
    public async Task Post_BlankTitle_Returns400WithDomainMessage()
    {
        var response = await PostAsync(await FormAsync(new() { ["title"] = " " }, ("a.jpg", "image/jpeg", TestImages.Jpeg())));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Title is required.", await ReadProblemDetailAsync(response));
        Assert.Equal(0, Database.StoredFileCount());
    }

    [Fact]
    public async Task Post_UnknownCustomer_Returns404()
    {
        var response = await PostAsync(await FormAsync(new() { ["customerId"] = Guid.NewGuid().ToString() }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.StartsWith("Customer '", await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task Post_JsonBody_Returns415()
    {
        var response = await PostAsync(JsonContent.Create(new { title = "Blocked sink" }));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }
}
