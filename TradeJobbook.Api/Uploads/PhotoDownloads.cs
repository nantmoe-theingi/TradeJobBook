using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using TradeJobbook.Application.ServiceRequests;

namespace TradeJobbook.Api.Uploads;

internal static class PhotoDownloads
{
    /// <summary>
    /// Sends a stored photo for display in the browser. Never cached (photos show customers' homes), and marked
    /// "nosniff" so the browser uses the stored, already-checked content type. The framework disposes the stream.
    /// </summary>
    public static IActionResult InlinePhoto(this ControllerBase controller, AttachmentDownload download)
    {
        var headers = controller.Response.Headers;
        headers.CacheControl = "private, no-store";
        headers.XContentTypeOptions = "nosniff";

        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(download.FileName);
        headers.ContentDisposition = disposition.ToString();

        return controller.File(download.Content, download.ContentType);
    }
}
