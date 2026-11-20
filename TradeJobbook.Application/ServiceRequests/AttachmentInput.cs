namespace TradeJobbook.Application.ServiceRequests;

/// <summary>
/// An uploaded photo to attach to a new service request.
/// The caller owns <see cref="Content"/> and is responsible for disposing it.
/// </summary>
public sealed record AttachmentInput(
    string FileName,
    string ContentType,
    long FileSizeBytes,
    Stream Content);
