using System.ComponentModel.DataAnnotations;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Domain.ServiceRequests;

namespace TradeJobbook.Api.Models.ServiceRequests;

/// <summary>
/// multipart/form-data body for creating a service request. Send photos as repeated "photos" file parts.
/// IDs, priority, and source must be present (400 otherwise); all other rules are enforced by the Domain.
/// </summary>
public sealed class CreateServiceRequestForm
{
    [Required]
    public Guid? CustomerId { get; set; }

    [Required]
    public Guid? PropertyId { get; set; }

    [Required]
    public Guid? TradeTypeId { get; set; }

    [Required]
    public Guid? ServiceCategoryId { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    /// <summary>Low, Normal, High, or Urgent.</summary>
    [Required]
    public ServiceRequestPriority? Priority { get; set; }

    /// <summary>Phone or Email.</summary>
    [Required]
    public ServiceRequestSource? Source { get; set; }

    /// <summary>Optional, formatted yyyy-MM-dd.</summary>
    public DateOnly? PreferredServiceDate { get; set; }

    public List<IFormFile> Photos { get; set; } = [];

    // [Required] has already guaranteed the nullable values are present when this is called.
    public CreateServiceRequestCommand ToCommand(IReadOnlyList<AttachmentInput> attachments) => new(
        CustomerId!.Value,
        PropertyId!.Value,
        TradeTypeId!.Value,
        ServiceCategoryId!.Value,
        Title ?? string.Empty,
        Description ?? string.Empty,
        Priority!.Value,
        Source!.Value,
        PreferredServiceDate,
        attachments);
}
