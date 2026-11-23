using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.Technicians;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Application.Scheduling;

/// <summary>Whether one technician can take the proposed slot, and if not, why.</summary>
public sealed record TechnicianOption(
    Guid TechnicianId,
    string DisplayName,
    bool IsAvailable,
    IReadOnlyList<UnavailableReason> UnavailableReasons);

/// <summary>Every technician's availability for a proposed slot: available technicians first, then by name.</summary>
public sealed record TechnicianOptions(DateTime StartUtc, DateTime EndUtc, int DurationMinutes, IReadOnlyList<TechnicianOption> Technicians);

/// <summary>
/// A scheduled or completed appointment as shown on the weekly calendar, with the visit's status and outcome and the
/// job's current status (for example In progress).
/// </summary>
public sealed record CalendarAppointment(
    Guid AppointmentId,
    Guid TechnicianId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    string Title,
    ServiceRequestPriority Priority,
    string ServiceCategoryName,
    string CustomerName,
    string PropertyAddress,
    DateTime StartUtc,
    DateTime EndUtc,
    AppointmentStatus AppointmentStatus,
    AppointmentOutcome? Outcome,
    WorkOrderStatus WorkOrderStatus);

/// <summary>Technicians as rows and the seven New Zealand days (Monday first) as columns.</summary>
public sealed record WeekSchedule(DateOnly WeekStart, DateTime StartUtc, DateTime EndUtc, IReadOnlyList<DateOnly> Days, IReadOnlyList<TechnicianWeek> Technicians);

/// <summary>
/// One technician's row: weekly working hours (New Zealand time), time off overlapping the week (times only; the
/// reason is shown on the technician's profile), and scheduled appointments overlapping the week.
/// </summary>
public sealed record TechnicianWeek(
    Guid TechnicianId,
    string DisplayName,
    bool IsActive,
    IReadOnlyList<WorkingHoursBlock> WorkingHours,
    IReadOnlyList<TimeOffPeriod> TimeOff,
    IReadOnlyList<CalendarAppointment> Appointments);

public sealed record TimeOffPeriod(Guid Id, DateTime StartUtc, DateTime EndUtc);

/// <summary>
/// One of a technician's own visits (scheduled or completed), with what they need to do the job. The customer's email
/// address is deliberately left out: technicians get only the name and phone.
/// </summary>
/// <remarks>
/// For a completed visit, <see cref="WorkOrderStatus"/> and <see cref="CompletionSummary"/> show the job as that visit
/// left it (Completed, or OnHold for "needs another visit"), never what happened on later visits.
/// </remarks>
public sealed record MyJob(
    Guid AppointmentId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    DateTime StartUtc,
    DateTime EndUtc,
    string Title,
    string Description,
    ServiceRequestPriority Priority,
    string TradeTypeName,
    string ServiceCategoryName,
    string CustomerName,
    string? CustomerPhone,
    string PropertyAddress,
    string? AccessNotes,
    AppointmentStatus AppointmentStatus,
    AppointmentOutcome? Outcome,
    string? OutcomeReason,
    DateTime? CompletedAtUtc,
    WorkOrderStatus WorkOrderStatus,
    string? CompletionSummary);

/// <summary>A visit with the work records the technician may see on it.</summary>
public sealed record MyJobDetails(
    MyJob Job,
    IReadOnlyList<LabourRecord> Labour,
    IReadOnlyList<MaterialRecord> Materials,
    IReadOnlyList<NoteRecord> Notes,
    IReadOnlyList<PhotoRecord> Photos);

/// <summary>A labour entry; <see cref="IsOwn"/> says whether the viewer recorded it (and so may change it).</summary>
public sealed record LabourRecord(
    Guid Id, Guid AppointmentId, DateTime StartUtc, DateTime EndUtc, string? Note, string RecordedByName, DateTime CreatedAtUtc, bool IsOwn);

public sealed record MaterialRecord(
    Guid Id, Guid AppointmentId, string Description, decimal Quantity, string Unit, string RecordedByName, DateTime CreatedAtUtc, bool IsOwn);

/// <summary>A job photo's details (never its storage path). The file is downloaded separately.</summary>
public sealed record PhotoRecord(
    Guid Id, Guid AppointmentId, string OriginalFileName, string ContentType, long FileSizeBytes, string? Caption,
    string RecordedByName, DateTime CreatedAtUtc, bool IsOwn);

/// <summary>A note. Notes are append-only, so none can be changed.</summary>
public sealed record NoteRecord(Guid Id, Guid AppointmentId, string Text, string RecordedByName, DateTime CreatedAtUtc);

/// <summary>A work order's labour, materials and notes as stored, with who recorded each.</summary>
public sealed record JobRecordRows(
    IReadOnlyList<JobRecordRow<LabourEntryData>> Labour,
    IReadOnlyList<JobRecordRow<MaterialUsageData>> Materials,
    IReadOnlyList<JobRecordRow<string>> Notes,
    IReadOnlyList<JobRecordRow<PhotoData>> Photos);

public sealed record JobRecordRow<T>(Guid Id, Guid AppointmentId, T Data, Guid RecordedByUserId, string RecordedByName, DateTime CreatedAtUtc);

public sealed record LabourEntryData(DateTime StartUtc, DateTime EndUtc, string? Note);

public sealed record MaterialUsageData(string Description, decimal Quantity, string Unit);

public sealed record PhotoData(string OriginalFileName, string ContentType, long FileSizeBytes, string? Caption);

/// <summary>Where a job photo is stored, and when it was added (for deciding who may see it).</summary>
public sealed record JobPhotoFile(string StoragePath, string ContentType, string OriginalFileName, DateTime CreatedAtUtc);

/// <summary>A technician's jobs for a run of New Zealand days (inclusive), earliest first.</summary>
public sealed record MyJobs(DateOnly From, DateOnly To, IReadOnlyList<MyJob> Jobs);

/// <summary>A booked appointment that blocks a profile change, and why.</summary>
public sealed record ConflictingAppointment(
    Guid AppointmentId,
    Guid WorkOrderId,
    string WorkOrderReferenceNumber,
    DateTime StartUtc,
    DateTime EndUtc,
    ProfileConflictReason Reason);
