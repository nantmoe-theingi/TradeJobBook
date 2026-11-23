using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.IntegrationTests.Support;

namespace TradeJobbook.IntegrationTests.Api;

/// <summary>Scenario 3, step 3: job photos: upload, caption, deletion and download.</summary>
/// <remarks>The technicians' clock and set-up are described on <see cref="TechnicianJobApiTestBase"/>.</remarks>
[Collection(PostgresCollection.Name)]
public sealed class JobPhotoApiTests : TechnicianJobApiTestBase
{
    public JobPhotoApiTests(PostgresFixture postgres) : base(postgres)
    {
    }

    // ---- helpers --------------------------------------------------------------

    private static Task<HttpResponseMessage> UploadAsync(
        HttpClient client, Guid appointmentId, string? caption, params (string Name, string ContentType, byte[] Bytes)[] photos)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, contentType, bytes) in photos)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(part, "photos", name);
        }
        if (caption is not null)
        {
            form.Add(new StringContent(caption), "caption");
        }
        return client.PostAsync($"/api/me/appointments/{appointmentId}/photos", form);
    }

    private static (string, string, byte[]) Jpeg(string name = "sink.jpg") => (name, "image/jpeg", TestImages.Jpeg());

    /// <summary>A technician with a job started at 09:00 (the clock is then at 09:10).</summary>
    private async Task<(Guid WorkOrderId, Guid AppointmentId, HttpClient Technician)> StartedJobAsync(string name = "Zoe")
    {
        var (techId, tech) = await TechnicianAsync(name);
        var (workOrderId, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/start"));
        await AdvanceToAsync(NineAm.AddMinutes(10));
        return (workOrderId, appointmentId, tech);
    }

    private static List<JsonElement> Photos(JsonElement job) => job.GetProperty("photos").EnumerateArray().ToList();

    // ---- upload and download ---------------------------------------------------------------

    [Fact]
    public async Task Upload_StoresThePhotos_WithTheCaption_AndTheyCanBeDownloaded()
    {
        var (workOrderId, appointmentId, tech) = await StartedJobAsync();
        var jpeg = TestImages.Jpeg(4096);
        var heic = TestImages.Heic(4096);

        var response = await UploadAsync(tech, appointmentId, "  Before  ", ("sink.jpg", "image/jpeg", jpeg), ("IMG_0001.HEIC", "image/heic", heic));

        var raw = await response.Content.ReadAsStringAsync();
        var photos = Photos(await OkJsonAsync(response));
        // Photos uploaded together share a time, so compare them as a set.
        Assert.Equal(new[] { "IMG_0001.HEIC", "sink.jpg" }, photos.Select(p => p.GetProperty("originalFileName").GetString()).Order());
        Assert.All(photos, p =>
        {
            Assert.Equal(("Before", "Zoe", true), (p.GetProperty("caption").GetString(), p.GetProperty("recordedByName").GetString(), p.GetProperty("isOwn").GetBoolean()));
            Assert.Equal(appointmentId, p.GetProperty("appointmentId").GetGuid());
        });
        Assert.DoesNotContain("storagePath", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, Database.StoredFileCount());

        Guid IdOf(string name) => photos.Single(p => p.GetProperty("originalFileName").GetString() == name).GetProperty("id").GetGuid();
        var technicianDownload = await tech.GetAsync($"/api/me/appointments/{appointmentId}/photos/{IdOf("IMG_0001.HEIC")}");
        Assert.Equal(HttpStatusCode.OK, technicianDownload.StatusCode);
        Assert.Equal("image/heic", technicianDownload.Content.Headers.ContentType?.MediaType);
        Assert.Equal(heic, await technicianDownload.Content.ReadAsByteArrayAsync());
        Assert.Contains("no-store", technicianDownload.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", technicianDownload.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("inline", technicianDownload.Content.Headers.ContentDisposition?.DispositionType);

        var officeDownload = await Client.GetAsync($"/api/work-orders/{workOrderId}/photos/{IdOf("sink.jpg")}");
        Assert.Equal(HttpStatusCode.OK, officeDownload.StatusCode);
        Assert.Equal(jpeg, await officeDownload.Content.ReadAsByteArrayAsync());

        // Adding photos isn't audited.
        Assert.Empty(await WorkOrderAuditAsync(workOrderId));
    }

    [Fact]
    public async Task OtherTechniciansAndUnknownPhotos_Get404_AndTechniciansCantUseTheOfficeDownload()
    {
        var (workOrderId, appointmentId, tech) = await StartedJobAsync();
        var (_, other) = await TechnicianAsync("Ana");
        var photoId = Photos(await OkJsonAsync(await UploadAsync(tech, appointmentId, null, Jpeg())))[0].GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/me/appointments/{appointmentId}/photos/{photoId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(other, appointmentId, null, Jpeg())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tech.GetAsync($"/api/me/appointments/{appointmentId}/photos/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/work-orders/{workOrderId}/photos/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/work-orders/{Guid.NewGuid()}/photos/{photoId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tech.GetAsync($"/api/work-orders/{workOrderId}/photos/{photoId}")).StatusCode);
        Assert.Equal(1, Database.StoredFileCount());
    }

    [Fact]
    public async Task Upload_BeforeTheJobIsStarted_Returns409_AndStoresNothing()
    {
        var (techId, tech) = await TechnicianAsync("Zoe");
        var (_, appointmentId) = await BookAsync(techId);
        await AdvanceToAsync(NineAm);

        var response = await UploadAsync(tech, appointmentId, null, Jpeg());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Work can only be recorded while the job is in progress.", await ReadProblemDetailAsync(response));
        Assert.Equal(0, Database.StoredFileCount());
    }

    public static TheoryData<string, string, string, int, int> InvalidUploads => new()
    {
        { "an unsupported type", "image/gif", "gif", 2048, 1 },
        { "content that isn't the claimed type", "image/jpeg", "png", 2048, 1 },
        { "a file over 10 MB", "image/jpeg", "jpeg", 10 * 1024 * 1024 + 1, 1 },
        { "more than 10 at once", "image/jpeg", "jpeg", 2048, 11 },
        { "no photos", "image/jpeg", "jpeg", 2048, 0 },
    };

    [Theory]
    [MemberData(nameof(InvalidUploads))]
    public async Task Upload_InvalidPhotos_Return400_AndStoreNothing(string description, string contentType, string content, int size, int count)
    {
        var (_, appointmentId, tech) = await StartedJobAsync();
        var bytes = content switch { "gif" => TestImages.Gif(size), "png" => TestImages.Png(size), _ => TestImages.Jpeg(size) };
        var photos = Enumerable.Range(0, count).Select(i => ($"{i}.jpg", contentType, bytes)).ToArray();

        var response = await UploadAsync(tech, appointmentId, null, photos);

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{description}: {(int)response.StatusCode}");
        Assert.Equal(0, Database.StoredFileCount());
    }

    [Fact]
    public async Task Upload_CaptionTooLong_Returns400_AndLeavesNoFileBehind()
    {
        var (_, appointmentId, tech) = await StartedJobAsync();

        var response = await UploadAsync(tech, appointmentId, new string('a', 201), Jpeg());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, Database.StoredFileCount());
        Assert.Empty(Photos(await ReadJsonAsync(await tech.GetAsync($"/api/me/appointments/{appointmentId}"))));
    }

    [Fact]
    public async Task AtMost20PhotosPerWorkOrder_AndDeletingOneFreesAPlace()
    {
        var (_, appointmentId, tech) = await StartedJobAsync();
        var ten = Enumerable.Range(0, 10).Select(i => Jpeg($"{i}.jpg")).ToArray();
        await OkJsonAsync(await UploadAsync(tech, appointmentId, null, ten));
        var twenty = Photos(await OkJsonAsync(await UploadAsync(tech, appointmentId, null, ten)));
        Assert.Equal(20, twenty.Count);

        var tooMany = await UploadAsync(tech, appointmentId, null, Jpeg("21.jpg"));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal("A work order can have at most 20 photos; 0 more can be added.", await ReadProblemDetailAsync(tooMany));
        Assert.Equal(20, Database.StoredFileCount());

        await OkJsonAsync(await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/photos/{twenty[0].GetProperty("id").GetGuid()}"));
        Assert.Equal(20, Photos(await OkJsonAsync(await UploadAsync(tech, appointmentId, null, Jpeg("21.jpg")))).Count);
        Assert.Equal(20, Database.StoredFileCount());
    }

    // ---- captions and deletion ---------------------------------------------------------------

    [Fact]
    public async Task CaptionChanges_AreAudited_WithoutTheCaptionText()
    {
        var (workOrderId, appointmentId, tech) = await StartedJobAsync();
        var photoId = Photos(await OkJsonAsync(await UploadAsync(tech, appointmentId, "Before", Jpeg())))[0].GetProperty("id").GetGuid();
        var url = $"/api/me/appointments/{appointmentId}/photos/{photoId}";

        await OkJsonAsync(await tech.PutAsJsonAsync(url, new { caption = " Before " }));      // unchanged: not audited
        var changed = await OkJsonAsync(await tech.PutAsJsonAsync(url, new { caption = "After: secret detail" }));
        var cleared = await OkJsonAsync(await tech.PutAsJsonAsync(url, new { caption = "  " }));
        Assert.Equal(HttpStatusCode.BadRequest, (await tech.PutAsJsonAsync(url, new { caption = new string('a', 201) })).StatusCode);

        Assert.Equal("After: secret detail", Photos(changed)[0].GetProperty("caption").GetString());
        Assert.Equal(JsonValueKind.Null, Photos(cleared)[0].GetProperty("caption").ValueKind);
        var audit = await WorkOrderAuditAsync(workOrderId);
        Assert.Equal(new[] { AuditAction.JobAttachmentChanged, AuditAction.JobAttachmentChanged }, audit.Select(e => e.Action));
        Assert.All(audit, e =>
        {
            var details = JsonDocument.Parse(e.Details!).RootElement;
            Assert.Equal(photoId, details.GetProperty("attachmentId").GetGuid());
            Assert.Equal(new[] { "Caption" }, details.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
            Assert.DoesNotContain("secret", e.Details);
        });
    }

    [Fact]
    public async Task Deleting_RemovesThePhotoAndItsFile_AndIsAuditedWithoutTheNameOrCaption()
    {
        var (workOrderId, appointmentId, tech) = await StartedJobAsync();
        var photoId = Photos(await OkJsonAsync(await UploadAsync(tech, appointmentId, "Secret caption", ("secret-name.jpg", "image/jpeg", TestImages.Jpeg(3000)))))[0]
            .GetProperty("id").GetGuid();

        var deleted = await OkJsonAsync(await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/photos/{photoId}"));

        Assert.Empty(Photos(deleted));
        Assert.Equal(0, Database.StoredFileCount());
        Assert.Equal(HttpStatusCode.NotFound, (await tech.GetAsync($"/api/me/appointments/{appointmentId}/photos/{photoId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/photos/{photoId}")).StatusCode);

        var audit = Assert.Single(await WorkOrderAuditAsync(workOrderId));
        Assert.Equal(AuditAction.JobAttachmentDeleted, audit.Action);
        var details = JsonDocument.Parse(audit.Details!).RootElement;
        Assert.Equal((photoId, "image/jpeg", 3000L),
            (details.GetProperty("attachmentId").GetGuid(), details.GetProperty("contentType").GetString(), details.GetProperty("fileSizeBytes").GetInt64()));
        Assert.DoesNotContain("secret", audit.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ACompletedJob_KeepsItsPhotos_ButNoMoreCanBeAdded()
    {
        var (workOrderId, appointmentId, tech) = await StartedJobAsync();
        var photoId = Photos(await OkJsonAsync(await UploadAsync(tech, appointmentId, null, Jpeg())))[0].GetProperty("id").GetGuid();
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/labour", new { start = Iso(NineAm), end = Iso(NineAm.AddMinutes(10)) }));
        await OkJsonAsync(await PostAsync(tech, $"/api/me/appointments/{appointmentId}/complete", new { summary = "Done" }));

        var upload = await UploadAsync(tech, appointmentId, null, Jpeg("late.jpg"));
        Assert.Equal(HttpStatusCode.Conflict, upload.StatusCode);
        Assert.Equal("This job is completed and can't be changed.", await ReadProblemDetailAsync(upload));
        Assert.Equal(HttpStatusCode.Conflict, (await tech.DeleteAsync($"/api/me/appointments/{appointmentId}/photos/{photoId}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await tech.GetAsync($"/api/me/appointments/{appointmentId}/photos/{photoId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/work-orders/{workOrderId}/photos/{photoId}")).StatusCode);
        Assert.Equal(1, Database.StoredFileCount());
    }

    // ---- several visits (decisions F and R2) ----------------------------------------------

    [Fact]
    public async Task ALaterVisitsTechnician_SeesEarlierPhotos_ButTheEarlierTechnicianCantSeeLaterOnes()
    {
        var (workOrderId, firstVisit, zoe) = await StartedJobAsync("Zoe");
        var (anaId, ana) = await TechnicianAsync("Ana");
        var zoesPhoto = Photos(await OkJsonAsync(await UploadAsync(zoe, firstVisit, "Before", Jpeg("before.jpg"))))[0].GetProperty("id").GetGuid();
        await OkJsonAsync(await PostAsync(zoe, $"/api/me/appointments/{firstVisit}/needs-another-visit", new { reason = "Part on order" }));

        var secondVisit = await BookAnotherVisitDirectlyAsync(workOrderId, anaId, NzTime.At(Monday, 13));
        await AdvanceToAsync(NzTime.At(Monday, 13));
        var anasView = await OkJsonAsync(await PostAsync(ana, $"/api/me/appointments/{secondVisit}/start"));

        var earlier = Assert.Single(Photos(anasView));
        Assert.Equal(("Zoe", false), (earlier.GetProperty("recordedByName").GetString(), earlier.GetProperty("isOwn").GetBoolean()));
        Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync($"/api/me/appointments/{secondVisit}/photos/{zoesPhoto}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PutAsJsonAsync($"/api/me/appointments/{secondVisit}/photos/{zoesPhoto}", new { caption = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.DeleteAsync($"/api/me/appointments/{secondVisit}/photos/{zoesPhoto}")).StatusCode);

        var anasPhoto = Photos(await OkJsonAsync(await UploadAsync(ana, secondVisit, "After", Jpeg("after.jpg"))))
            .Single(p => p.GetProperty("isOwn").GetBoolean()).GetProperty("id").GetGuid();

        // Zoe's completed visit shows only the photos added up to its end.
        var zoesView = await OkJsonAsync(await zoe.GetAsync($"/api/me/appointments/{firstVisit}"));
        Assert.Equal(zoesPhoto, Assert.Single(Photos(zoesView)).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await zoe.GetAsync($"/api/me/appointments/{firstVisit}/photos/{zoesPhoto}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await zoe.GetAsync($"/api/me/appointments/{firstVisit}/photos/{anasPhoto}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UploadAsync(zoe, firstVisit, null, Jpeg("late.jpg"))).StatusCode);

        // The office sees both.
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/work-orders/{workOrderId}/photos/{anasPhoto}")).StatusCode);
        Assert.Equal(2, Database.StoredFileCount());
    }

    [Fact]
    public async Task OfficeRoles_CantUploadThroughTheTechnicianEndpoints()
    {
        var (_, appointmentId, _) = await StartedJobAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(Client, appointmentId, null, Jpeg())).StatusCode);
        Assert.Equal(0, Database.StoredFileCount());
    }
}
