using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

/// <summary>Scenario 3: starting, needing another visit, completing, and recording work on a work order.</summary>
public class WorkOrderCompletionTests
{
    private static readonly Guid TechnicianId = Guid.Parse("e0000000-0000-0000-0000-000000000001");
    private static readonly Guid TechnicianUserId = Guid.Parse("e0000000-0000-0000-0000-000000000002");
    private static readonly Guid SecondTechnicianId = Guid.Parse("e0000000-0000-0000-0000-000000000003");
    private static readonly Guid SecondTechnicianUserId = Guid.Parse("e0000000-0000-0000-0000-000000000004");

    // 01:00 UTC on Saturday 21 November 2026 is 14:00 in Auckland: a quarter-hour boundary.
    private static readonly DateTime VisitStart = TestData.UtcNow.AddDays(1);
    private static readonly DateTime DuringVisit = VisitStart.AddMinutes(30);

    private readonly WorkOrder _workOrder;
    private readonly Appointment _visit;

    public WorkOrderCompletionTests()
    {
        var plumbing = TestData.NewTradeType();
        var blockedDrain = TestData.NewCategory(plumbing);
        _workOrder = WorkOrder.ConvertFrom(
            TestData.NewReviewedRequest(plumbing, blockedDrain), "WO-000001", plumbing, blockedDrain,
            ServiceRequestPriority.High, "Blocked sink", "Kitchen sink is blocked", 60, TestData.AdminUserId, TestData.UtcNow);
        _visit = Book(TechnicianId, VisitStart);
    }

    /// <summary>Books a visit for the work order and marks it Scheduled, as the scheduling service does.</summary>
    private Appointment Book(Guid technicianId, DateTime startUtc)
    {
        var appointment = Appointment.Schedule(_workOrder.Id, technicianId, startUtc, 60, TestData.AdminUserId, startUtc.AddDays(-1));
        _workOrder.MarkScheduled(TestData.AdminUserId, startUtc.AddDays(-1));
        return appointment;
    }

    private void StartVisit() => _workOrder.Start(_visit, TechnicianUserId, DuringVisit);

    private LabourEntry AddLabour(Appointment? visit = null, Guid? userId = null) => _workOrder.AddLabour(
        visit ?? _visit, userId ?? TechnicianUserId, DuringVisit.AddMinutes(-20), DuringVisit, null, DuringVisit);

    // ---- start ------------------------------------------------------------------

    [Fact]
    public void Start_AtTheAppointmentStart_MakesItInProgress_AndRecordsTheFirstStart()
    {
        _workOrder.Start(_visit, TechnicianUserId, VisitStart);

        Assert.Equal(WorkOrderStatus.InProgress, _workOrder.Status);
        Assert.Equal((VisitStart, TechnicianUserId), (_workOrder.StartedAtUtc, _workOrder.StartedByUserId));
        Assert.Equal(AppointmentStatus.Scheduled, _visit.Status); // starting doesn't end the visit
        var change = _workOrder.StatusHistory.Last();
        Assert.Equal((WorkOrderStatus.Scheduled, WorkOrderStatus.InProgress, TechnicianUserId),
            (change.FromStatus, change.ToStatus, change.ChangedByUserId));
    }

    [Fact]
    public void Start_BeforeTheAppointmentStart_Throws()
    {
        var exception = Assert.Throws<DomainException>(() => _workOrder.Start(_visit, TechnicianUserId, VisitStart.AddMinutes(-1)));

        Assert.Equal("This can only be done at or after the appointment's start time.", exception.Message);
        Assert.Equal(WorkOrderStatus.Scheduled, _workOrder.Status);
        Assert.Null(_workOrder.StartedAtUtc);
    }

    [Fact]
    public void Start_WithAnotherWorkOrdersAppointment_OrACancelledOne_Throws()
    {
        var otherWorkOrdersVisit = Appointment.Schedule(Guid.NewGuid(), TechnicianId, VisitStart, 60, TestData.AdminUserId, TestData.UtcNow);
        Assert.Throws<DomainException>(() => _workOrder.Start(otherWorkOrdersVisit, TechnicianUserId, DuringVisit));

        _visit.Cancel(TestData.AdminUserId, "Rescheduled", TestData.UtcNow);
        var exception = Assert.Throws<DomainException>(() => _workOrder.Start(_visit, TechnicianUserId, DuringVisit));
        Assert.Equal("This visit is no longer scheduled.", exception.Message);
    }

    [Fact]
    public void Start_WhenNotScheduled_Throws()
    {
        StartVisit();

        Assert.Throws<DomainException>(() => _workOrder.Start(_visit, TechnicianUserId, DuringVisit));
    }

    // ---- needs another visit -------------------------------------------------------

    [Fact]
    public void NeedsAnotherVisit_FromScheduled_AfterTheStartTime_PutsItOnHold_WithoutStartingIt()
    {
        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "  No access: gate locked  ", DuringVisit);

        Assert.Equal(WorkOrderStatus.OnHold, _workOrder.Status);
        Assert.Null(_workOrder.StartedAtUtc);
        Assert.Equal(1, _workOrder.CompletedVisitCount);
        Assert.Equal((AppointmentStatus.Completed, AppointmentOutcome.NeedsAnotherVisit, "No access: gate locked"),
            (_visit.Status, _visit.Outcome, _visit.OutcomeReason));
        Assert.Equal((DuringVisit, TechnicianUserId), (_visit.CompletedAtUtc, _visit.CompletedByUserId));
        var change = _workOrder.StatusHistory.Last();
        Assert.Equal((WorkOrderStatus.Scheduled, WorkOrderStatus.OnHold, "No access: gate locked"),
            (change.FromStatus, change.ToStatus, change.Note));
    }

    [Fact]
    public void NeedsAnotherVisit_FromInProgress_PutsItOnHold_AndCompletesTheVisit()
    {
        StartVisit();
        AddLabour();

        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "Waiting for a part", DuringVisit.AddMinutes(5));

        Assert.Equal(WorkOrderStatus.OnHold, _workOrder.Status);
        Assert.Equal(AppointmentOutcome.NeedsAnotherVisit, _visit.Outcome);
        Assert.Equal((WorkOrderStatus.InProgress, WorkOrderStatus.OnHold),
            (_workOrder.StatusHistory.Last().FromStatus, _workOrder.StatusHistory.Last().ToStatus));
        Assert.Single(_workOrder.LabourEntries); // records stay for the next visit
    }

    [Fact]
    public void NeedsAnotherVisit_BeforeTheStartTime_Throws_AndChangesNothing()
    {
        Assert.Throws<DomainException>(() =>
            _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "No access", VisitStart.AddMinutes(-15)));

        Assert.Equal(WorkOrderStatus.Scheduled, _workOrder.Status);
        Assert.Equal(AppointmentStatus.Scheduled, _visit.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NeedsAnotherVisit_WithoutAReason_Throws_AndChangesNothing(string reason)
    {
        Assert.Throws<DomainException>(() => _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, reason, DuringVisit));

        Assert.Equal(WorkOrderStatus.Scheduled, _workOrder.Status);
        Assert.Equal(AppointmentStatus.Scheduled, _visit.Status);
        Assert.Equal(0, _workOrder.CompletedVisitCount);
    }

    [Fact]
    public void NeedsAnotherVisit_ReasonOf501Characters_Throws()
    {
        Assert.Throws<DomainException>(() =>
            _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, new string('a', 501), DuringVisit));
    }

    // ---- scheduling another visit and cancelling (R1) -------------------------------------

    [Fact]
    public void AnotherVisit_CanBeScheduledFromOnHold()
    {
        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "No access", DuringVisit);

        Book(SecondTechnicianId, VisitStart.AddDays(2));

        Assert.Equal(WorkOrderStatus.Scheduled, _workOrder.Status);
        Assert.Equal((WorkOrderStatus.OnHold, WorkOrderStatus.Scheduled),
            (_workOrder.StatusHistory.Last().FromStatus, _workOrder.StatusHistory.Last().ToStatus));
    }

    [Fact]
    public void CancellingAFirstVisit_ReturnsToDraft()
    {
        _workOrder.ReturnToUnscheduled(TestData.AdminUserId, "Customer away", TestData.UtcNow);

        Assert.Equal(WorkOrderStatus.Draft, _workOrder.Status);
    }

    [Fact]
    public void CancellingALaterVisit_ReturnsToOnHold_SoTheJobCantBeEdited()
    {
        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "No access", DuringVisit);
        Book(SecondTechnicianId, VisitStart.AddDays(2));

        _workOrder.ReturnToUnscheduled(TestData.AdminUserId, "Technician unwell", DuringVisit.AddHours(1));

        Assert.Equal(WorkOrderStatus.OnHold, _workOrder.Status);
        Assert.Equal("Technician unwell", _workOrder.StatusHistory.Last().Note);
    }

    [Theory]
    [InlineData(WorkOrderStatus.InProgress)]
    [InlineData(WorkOrderStatus.OnHold)]
    [InlineData(WorkOrderStatus.Completed)]
    public void Edit_IsOnlyAllowedWhileDraft(WorkOrderStatus status)
    {
        MoveTo(status);
        var plumbing = TestData.NewTradeType();
        var category = TestData.NewCategory(plumbing);

        Assert.Throws<DomainException>(() => _workOrder.Edit(plumbing, category, ServiceRequestPriority.Low, "x", "y", 60));
    }

    [Theory]
    [InlineData(WorkOrderStatus.InProgress)]
    [InlineData(WorkOrderStatus.Completed)]
    public void Scheduling_IsRefusedWhenInProgressOrCompleted(WorkOrderStatus status)
    {
        MoveTo(status);

        Assert.Throws<DomainException>(() => _workOrder.MarkScheduled(TestData.AdminUserId, DuringVisit));
        Assert.Throws<DomainException>(() => _workOrder.ReturnToUnscheduled(TestData.AdminUserId, "x", DuringVisit));
    }

    // ---- complete --------------------------------------------------------------------------

    [Fact]
    public void Complete_WithASummaryAndLabour_CompletesTheJobAndTheVisit()
    {
        StartVisit();
        AddLabour();
        var completedAt = DuringVisit.AddMinutes(10);

        _workOrder.Complete(_visit, TechnicianUserId, "  Replaced the trap and cleared the drain  ", completedAt);

        Assert.Equal(WorkOrderStatus.Completed, _workOrder.Status);
        Assert.Equal(("Replaced the trap and cleared the drain", completedAt, TechnicianUserId),
            (_workOrder.CompletionSummary, _workOrder.CompletedAtUtc, _workOrder.CompletedByUserId));
        Assert.Equal((AppointmentStatus.Completed, AppointmentOutcome.JobCompleted, (string?)null),
            (_visit.Status, _visit.Outcome, _visit.OutcomeReason));
        Assert.Equal((WorkOrderStatus.InProgress, WorkOrderStatus.Completed),
            (_workOrder.StatusHistory.Last().FromStatus, _workOrder.StatusHistory.Last().ToStatus));
    }

    [Fact]
    public void Complete_WithoutLabour_Throws_AndStaysInProgress()
    {
        StartVisit();

        var exception = Assert.Throws<DomainException>(() => _workOrder.Complete(_visit, TechnicianUserId, "Done", DuringVisit));

        Assert.Equal("Record at least one labour entry before completing the job.", exception.Message);
        Assert.Equal(WorkOrderStatus.InProgress, _workOrder.Status);
        Assert.Equal(AppointmentStatus.Scheduled, _visit.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Complete_WithoutASummary_Throws(string summary)
    {
        StartVisit();
        AddLabour();

        Assert.Throws<DomainException>(() => _workOrder.Complete(_visit, TechnicianUserId, summary, DuringVisit));
        Assert.Equal(WorkOrderStatus.InProgress, _workOrder.Status);
    }

    [Fact]
    public void Complete_SummaryOf4000Characters_IsAccepted_And4001IsRejected()
    {
        StartVisit();
        AddLabour();

        Assert.Throws<DomainException>(() => _workOrder.Complete(_visit, TechnicianUserId, new string('a', 4001), DuringVisit));
        _workOrder.Complete(_visit, TechnicianUserId, new string('a', 4000), DuringVisit);
        Assert.Equal(WorkOrderStatus.Completed, _workOrder.Status);
    }

    [Fact]
    public void Complete_FromScheduled_Throws()
    {
        Assert.Throws<DomainException>(() => _workOrder.Complete(_visit, TechnicianUserId, "Done", DuringVisit));
    }

    [Fact]
    public void Complete_OnALaterVisit_CountsLabourFromAnEarlierVisit_AndKeepsTheFirstStart()
    {
        StartVisit();
        AddLabour();
        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "Part on order", DuringVisit);
        var secondVisit = Book(SecondTechnicianId, VisitStart.AddDays(2));
        var secondVisitTime = secondVisit.StartUtc.AddMinutes(5);

        _workOrder.Start(secondVisit, SecondTechnicianUserId, secondVisitTime);
        _workOrder.Complete(secondVisit, SecondTechnicianUserId, "Fitted the part", secondVisitTime.AddMinutes(30));

        Assert.Equal(WorkOrderStatus.Completed, _workOrder.Status);
        Assert.Equal((DuringVisit, TechnicianUserId), (_workOrder.StartedAtUtc, _workOrder.StartedByUserId));
        Assert.Equal(
            new[] { WorkOrderStatus.Draft, WorkOrderStatus.Scheduled, WorkOrderStatus.InProgress, WorkOrderStatus.OnHold,
                WorkOrderStatus.Scheduled, WorkOrderStatus.InProgress, WorkOrderStatus.Completed },
            _workOrder.StatusHistory.Select(c => c.ToStatus));
    }

    [Fact]
    public void ACompletedJob_IsFinal()
    {
        MoveTo(WorkOrderStatus.Completed);

        var exception = Assert.Throws<DomainException>(() => AddLabour());
        Assert.Equal("This job is completed and can't be changed.", exception.Message);
        Assert.Throws<DomainException>(() => _workOrder.DeleteLabour(_workOrder.LabourEntries.Single().Id, TechnicianUserId));
        Assert.Throws<DomainException>(() => _workOrder.AddNote(_visit, TechnicianUserId, "Late note", DuringVisit));
        Assert.Throws<DomainException>(() => _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "x", DuringVisit));
    }

    // ---- recording work ------------------------------------------------------------------

    [Fact]
    public void Records_CanOnlyBeAddedWhileInProgress()
    {
        var exception = Assert.Throws<DomainException>(() => AddLabour());
        Assert.Equal("Work can only be recorded while the job is in progress.", exception.Message);

        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "No access", DuringVisit);
        Assert.Throws<DomainException>(() => _workOrder.AddNote(_visit, TechnicianUserId, "Note", DuringVisit));
    }

    [Fact]
    public void Records_RememberWhoWhenAndWhichVisit()
    {
        StartVisit();

        var labour = AddLabour();
        var material = _workOrder.AddMaterial(_visit, TechnicianUserId, " 40 mm trap ", 1, "each", DuringVisit);
        var note = _workOrder.AddNote(_visit, TechnicianUserId, "Roots in the drain", DuringVisit);
        var photo = _workOrder.AddAttachment(_visit, TechnicianUserId, "sink.jpg", "2026/11/a.jpg", "image/JPEG", 2048, " Before ", DuringVisit);

        Assert.Equal((_visit.Id, TechnicianId, TechnicianUserId), (labour.AppointmentId, labour.TechnicianId, labour.CreatedByUserId));
        Assert.Equal(("40 mm trap", 1m, "each", _visit.Id), (material.Description, material.Quantity, material.Unit, material.AppointmentId));
        Assert.Equal((DuringVisit, _visit.Id), (note.CreatedAtUtc, note.AppointmentId));
        Assert.Equal(("image/jpeg", "Before", TechnicianUserId), (photo.ContentType, photo.Caption, photo.CreatedByUserId));
    }

    [Theory]
    [InlineData(-30, -40, "Labour must end after it starts.")]   // ends before it starts
    [InlineData(-30, 5, "Labour can't end in the future.")]
    [InlineData(-781, -60, "A labour entry can be at most 12 hours long.")]
    public void Labour_InvalidTimes_Throw(int startMinutes, int endMinutes, string expected)
    {
        StartVisit();

        var exception = Assert.Throws<DomainException>(() => _workOrder.AddLabour(
            _visit, TechnicianUserId, DuringVisit.AddMinutes(startMinutes), DuringVisit.AddMinutes(endMinutes), null, DuringVisit));

        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public void Labour_ExactlyTwelveHours_EndingNow_IsAllowed()
    {
        StartVisit();

        var entry = _workOrder.AddLabour(_visit, TechnicianUserId, DuringVisit.AddHours(-12), DuringVisit, null, DuringVisit);

        Assert.Equal(TimeSpan.FromHours(12), entry.Duration);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.005")]
    [InlineData("100000000")]
    public void Material_InvalidQuantity_Throws(string quantity)
    {
        StartVisit();

        Assert.Throws<DomainException>(() =>
            _workOrder.AddMaterial(_visit, TechnicianUserId, "Copper pipe", decimal.Parse(quantity), "m", DuringVisit));
    }

    [Fact]
    public void Material_TwoDecimalPlaces_IsAllowed_AndAUnitIsRequired()
    {
        StartVisit();

        Assert.Equal(2.75m, _workOrder.AddMaterial(_visit, TechnicianUserId, "Copper pipe", 2.75m, "m", DuringVisit).Quantity);
        Assert.Throws<DomainException>(() => _workOrder.AddMaterial(_visit, TechnicianUserId, "Copper pipe", 1, " ", DuringVisit));
    }

    [Fact]
    public void ChangingOwnLabour_ReportsTheFieldsAndTimesBeforeAndAfter()
    {
        StartVisit();
        var entry = AddLabour();
        var newStart = entry.StartUtc.AddMinutes(-10);

        var change = _workOrder.ChangeLabour(entry.Id, TechnicianUserId, newStart, entry.EndUtc, "Travel included", DuringVisit)!;

        Assert.Equal(new[] { "Start", "Note" }, change.ChangedFields);
        Assert.Equal((DuringVisit.AddMinutes(-20), newStart), (change.OldStartUtc, change.NewStartUtc));
        Assert.Equal(newStart, entry.StartUtc);
    }

    [Fact]
    public void ChangingOwnMaterial_ReportsTheQuantityBeforeAndAfter()
    {
        StartVisit();
        var usage = _workOrder.AddMaterial(_visit, TechnicianUserId, "Copper pipe", 2, "m", DuringVisit);

        var change = _workOrder.ChangeMaterial(usage.Id, TechnicianUserId, "Copper pipe", 2.5m, "m")!;

        Assert.Equal(new[] { "Quantity" }, change.ChangedFields);
        Assert.Equal((2m, 2.5m), (change.OldQuantity, change.NewQuantity));
    }

    [Fact]
    public void SomeoneElsesRecords_CanBeReadButNotChangedOrDeleted()
    {
        StartVisit();
        var labour = AddLabour();
        var material = _workOrder.AddMaterial(_visit, TechnicianUserId, "Trap", 1, "each", DuringVisit);
        var photo = _workOrder.AddAttachment(_visit, TechnicianUserId, "a.jpg", "a.jpg", "image/jpeg", 10, null, DuringVisit);

        var exception = Assert.Throws<DomainException>(() =>
            _workOrder.ChangeLabour(labour.Id, SecondTechnicianUserId, labour.StartUtc, labour.EndUtc, null, DuringVisit));
        Assert.Equal("You can only change or delete what you recorded yourself.", exception.Message);
        Assert.Throws<DomainException>(() => _workOrder.DeleteLabour(labour.Id, SecondTechnicianUserId));
        Assert.Throws<DomainException>(() => _workOrder.ChangeMaterial(material.Id, SecondTechnicianUserId, "Trap", 2, "each"));
        Assert.Throws<DomainException>(() => _workOrder.DeleteMaterial(material.Id, SecondTechnicianUserId));
        Assert.Throws<DomainException>(() => _workOrder.ChangeAttachmentCaption(photo.Id, SecondTechnicianUserId, "After"));
        Assert.Throws<DomainException>(() => _workOrder.DeleteAttachment(photo.Id, SecondTechnicianUserId));

        Assert.Single(_workOrder.LabourEntries);
        Assert.Single(_workOrder.MaterialUsages);
        Assert.Single(_workOrder.Attachments);
    }

    [Fact]
    public void DeletingOwnRecords_ReturnsThem_AndUnknownIdsReturnNull()
    {
        StartVisit();
        var labour = AddLabour();
        var material = _workOrder.AddMaterial(_visit, TechnicianUserId, "Trap", 1, "each", DuringVisit);

        Assert.Same(labour, _workOrder.DeleteLabour(labour.Id, TechnicianUserId));
        Assert.Same(material, _workOrder.DeleteMaterial(material.Id, TechnicianUserId));
        Assert.Null(_workOrder.DeleteLabour(Guid.NewGuid(), TechnicianUserId));
        Assert.Null(_workOrder.ChangeMaterial(Guid.NewGuid(), TechnicianUserId, "x", 1, "each"));
        Assert.Empty(_workOrder.LabourEntries);
        Assert.Empty(_workOrder.MaterialUsages);
    }

    [Fact]
    public void Photos_AtMost20_AndDeletingOneFreesAPlace()
    {
        StartVisit();
        for (var i = 0; i < WorkOrder.MaxAttachments; i++)
        {
            _workOrder.AddAttachment(_visit, TechnicianUserId, $"{i}.jpg", $"{i}.jpg", "image/jpeg", 100, null, DuringVisit);
        }

        var exception = Assert.Throws<DomainException>(() =>
            _workOrder.AddAttachment(_visit, TechnicianUserId, "21.jpg", "21.jpg", "image/jpeg", 100, null, DuringVisit));
        Assert.Equal("A work order can have at most 20 photos.", exception.Message);

        _workOrder.DeleteAttachment(_workOrder.Attachments.First().Id, TechnicianUserId);
        _workOrder.AddAttachment(_visit, TechnicianUserId, "21.jpg", "21.jpg", "image/jpeg", 100, null, DuringVisit);
        Assert.Equal(20, _workOrder.Attachments.Count);
    }

    [Theory]
    [InlineData("image/gif", 100)]
    [InlineData("image/jpeg", 0)]
    [InlineData("image/jpeg", 10 * 1024 * 1024 + 1)]
    public void Photos_WrongTypeOrSize_Throw(string contentType, long size)
    {
        StartVisit();

        Assert.Throws<DomainException>(() =>
            _workOrder.AddAttachment(_visit, TechnicianUserId, "a", "a", contentType, size, null, DuringVisit));
    }

    [Fact]
    public void PhotoCaption_ChangeReportsWhetherItChanged()
    {
        StartVisit();
        var photo = _workOrder.AddAttachment(_visit, TechnicianUserId, "a.jpg", "a.jpg", "image/jpeg", 10, "Before", DuringVisit);

        Assert.False(_workOrder.ChangeAttachmentCaption(photo.Id, TechnicianUserId, " Before "));
        Assert.True(_workOrder.ChangeAttachmentCaption(photo.Id, TechnicianUserId, "After"));
        Assert.Null(_workOrder.ChangeAttachmentCaption(Guid.NewGuid(), TechnicianUserId, "x"));
        Assert.Throws<DomainException>(() => _workOrder.ChangeAttachmentCaption(photo.Id, TechnicianUserId, new string('a', 201)));
    }

    [Fact]
    public void Notes_AreAppendOnly_AndLimitedTo2000Characters()
    {
        StartVisit();

        _workOrder.AddNote(_visit, TechnicianUserId, new string('a', 2000), DuringVisit);
        Assert.Throws<DomainException>(() => _workOrder.AddNote(_visit, TechnicianUserId, new string('a', 2001), DuringVisit));
        Assert.Throws<DomainException>(() => _workOrder.AddNote(_visit, TechnicianUserId, "  ", DuringVisit));

        // There is no method to change or delete a note: the public surface offers only AddNote.
        Assert.DoesNotContain(typeof(WorkOrder).GetMethods(), m => m.Name is "ChangeNote" or "DeleteNote" or "RemoveNote");
        Assert.Single(_workOrder.Notes);
    }

    [Fact]
    public void ALaterVisitsTechnician_CanRecordOnTheirVisit_ButNotOnAnEarlierOne()
    {
        StartVisit();
        AddLabour();
        _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "Part on order", DuringVisit);
        var secondVisit = Book(SecondTechnicianId, VisitStart.AddDays(2));
        _workOrder.Start(secondVisit, SecondTechnicianUserId, secondVisit.StartUtc);

        var labour = _workOrder.AddLabour(
            secondVisit, SecondTechnicianUserId, secondVisit.StartUtc, secondVisit.StartUtc.AddMinutes(30), null, secondVisit.StartUtc.AddMinutes(30));

        Assert.Equal((secondVisit.Id, SecondTechnicianId), (labour.AppointmentId, labour.TechnicianId));
        Assert.Throws<DomainException>(() => _workOrder.AddNote(_visit, TechnicianUserId, "On the old visit", DuringVisit));
        Assert.Equal(2, _workOrder.LabourEntries.Count);
    }

    /// <summary>Moves the work order to a status the usual way, so its history and visit stay consistent.</summary>
    private void MoveTo(WorkOrderStatus status)
    {
        switch (status)
        {
            case WorkOrderStatus.InProgress:
                StartVisit();
                break;
            case WorkOrderStatus.OnHold:
                _workOrder.MarkNeedsAnotherVisit(_visit, TechnicianUserId, "No access", DuringVisit);
                break;
            case WorkOrderStatus.Completed:
                StartVisit();
                AddLabour();
                _workOrder.Complete(_visit, TechnicianUserId, "Done", DuringVisit);
                break;
        }
    }
}
