using Microsoft.EntityFrameworkCore;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.WorkOrders;

namespace TradeJobbook.Infrastructure.Persistence.Repositories;

internal sealed class AppointmentRepository : IAppointmentRepository
{
    private readonly AppDbContext _dbContext;

    public AppointmentRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<BookedAppointment>> ListUnfinishedForTechnicianAsync(
        Guid technicianId, DateTime utcNow, CancellationToken ct) =>
        // A job in progress keeps its appointment Scheduled until it is completed or needs another visit, so it still
        // counts after its booked end.
        await Booked(a => a.TechnicianId == technicianId
                && (a.EndUtc > utcNow
                    || _dbContext.WorkOrders.Any(w => w.Id == a.WorkOrderId && w.Status == WorkOrderStatus.InProgress)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<BookedAppointment>> ListScheduledOverlappingAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        await Booked(a => a.StartUtc < toUtc && fromUtc < a.EndUtc).ToListAsync(ct);

    public async Task<IReadOnlyList<CalendarAppointment>> ListCalendarAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var rows = await (
                from appointment in _dbContext.Appointments.AsNoTracking()
                join workOrder in _dbContext.WorkOrders on appointment.WorkOrderId equals workOrder.Id
                join category in _dbContext.ServiceCategories on workOrder.ServiceCategoryId equals category.Id
                join customer in _dbContext.Customers on workOrder.CustomerId equals customer.Id
                join property in _dbContext.Properties on workOrder.PropertyId equals property.Id
                where (appointment.Status == AppointmentStatus.Scheduled || appointment.Status == AppointmentStatus.Completed)
                    && appointment.StartUtc < toUtc && fromUtc < appointment.EndUtc
                orderby appointment.StartUtc
                select new
                {
                    appointment.Id,
                    appointment.TechnicianId,
                    appointment.WorkOrderId,
                    workOrder.ReferenceNumber,
                    workOrder.Title,
                    workOrder.Priority,
                    CategoryName = category.Name,
                    customer.FirstName,
                    customer.LastName,
                    customer.CompanyName,
                    property.StreetAddress,
                    property.Suburb,
                    property.City,
                    property.Postcode,
                    appointment.StartUtc,
                    appointment.EndUtc,
                    appointment.Status,
                    appointment.Outcome,
                    WorkOrderStatus = workOrder.Status
                })
            .ToListAsync(ct);

        return rows
            .Select(r => new CalendarAppointment(
                r.Id, r.TechnicianId, r.WorkOrderId, r.ReferenceNumber, r.Title, r.Priority, r.CategoryName,
                DisplayFormat.CustomerName(r.FirstName, r.LastName, r.CompanyName),
                DisplayFormat.Address(r.StreetAddress, r.Suburb, r.City, r.Postcode),
                r.StartUtc, r.EndUtc, r.Status, r.Outcome, r.WorkOrderStatus))
            .ToList();
    }

    public async Task<IReadOnlyList<MyJob>> ListJobsForTechnicianAsync(
        Guid technicianId, DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        await Jobs(a => a.TechnicianId == technicianId && a.StartUtc >= fromUtc && a.StartUtc < toUtc).ToListAsync(ct);

    public Task<MyJob?> GetJobForTechnicianAsync(Guid technicianId, Guid appointmentId, CancellationToken ct) =>
        Jobs(a => a.TechnicianId == technicianId && a.Id == appointmentId).SingleOrDefaultAsync(ct);

    public Task<AppointmentOwnership?> GetOwnershipAsync(Guid appointmentId, CancellationToken ct) =>
        _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id == appointmentId)
            .Select(a => new AppointmentOwnership(a.WorkOrderId, a.TechnicianId, a.Status))
            .SingleOrDefaultAsync(ct);

    public Task<Appointment?> GetForChangeAsync(Guid appointmentId, CancellationToken ct) =>
        _dbContext.Appointments.SingleOrDefaultAsync(a => a.Id == appointmentId, ct);

    public Task<Appointment?> GetScheduledForWorkOrderAsync(Guid workOrderId, CancellationToken ct) =>
        _dbContext.Appointments.SingleOrDefaultAsync(
            a => a.WorkOrderId == workOrderId && a.Status == AppointmentStatus.Scheduled, ct);

    public void Add(Appointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        _dbContext.Appointments.Add(appointment);
    }

    /// <summary>
    /// Scheduled and completed (not cancelled) appointments matching the filter, with the job details a technician needs.
    /// </summary>
    private IQueryable<MyJob> Jobs(System.Linq.Expressions.Expression<Func<Appointment, bool>> filter) =>
        from appointment in _dbContext.Appointments.AsNoTracking()
            .Where(a => a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.Completed)
            .Where(filter)
        join workOrder in _dbContext.WorkOrders on appointment.WorkOrderId equals workOrder.Id
        join tradeType in _dbContext.TradeTypes on workOrder.TradeTypeId equals tradeType.Id
        join category in _dbContext.ServiceCategories on workOrder.ServiceCategoryId equals category.Id
        join customer in _dbContext.Customers on workOrder.CustomerId equals customer.Id
        join property in _dbContext.Properties on workOrder.PropertyId equals property.Id
        orderby appointment.StartUtc
        select new MyJob(
            appointment.Id,
            workOrder.Id,
            workOrder.ReferenceNumber,
            appointment.StartUtc,
            appointment.EndUtc,
            workOrder.Title,
            workOrder.Description,
            workOrder.Priority,
            tradeType.Name,
            category.Name,
            DisplayFormat.CustomerName(customer.FirstName, customer.LastName, customer.CompanyName),
            customer.Phone,
            DisplayFormat.Address(property.StreetAddress, property.Suburb, property.City, property.Postcode),
            property.AccessNotes,
            appointment.Status,
            appointment.Outcome,
            appointment.OutcomeReason,
            appointment.CompletedAtUtc,
            workOrder.Status,
            workOrder.CompletionSummary);

    /// <summary>Scheduled appointments matching the filter, with their work order's reference and category.</summary>
    private IQueryable<BookedAppointment> Booked(System.Linq.Expressions.Expression<Func<Appointment, bool>> filter) =>
        from appointment in _dbContext.Appointments.AsNoTracking()
            .Where(a => a.Status == AppointmentStatus.Scheduled)
            .Where(filter)
        join workOrder in _dbContext.WorkOrders on appointment.WorkOrderId equals workOrder.Id
        orderby appointment.StartUtc
        select new BookedAppointment(
            appointment.Id, appointment.TechnicianId, appointment.WorkOrderId, workOrder.ReferenceNumber,
            workOrder.ServiceCategoryId, appointment.StartUtc, appointment.EndUtc);
}
