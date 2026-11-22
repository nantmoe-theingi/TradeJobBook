using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

public class WorkOrderTests
{
    private static readonly Guid OtherAdminUserId = Guid.Parse("a0000000-0000-0000-0000-000000000002");

    private readonly TradeType _plumbing = TestData.NewTradeType("Plumbing");
    private readonly TradeType _electrical = TestData.NewTradeType("Electrical");
    private readonly ServiceCategory _blockedDrain;
    private readonly ServiceCategory _lighting;

    public WorkOrderTests()
    {
        _blockedDrain = TestData.NewCategory(_plumbing, "Blocked drain");
        _lighting = TestData.NewCategory(_electrical, "Lighting");
    }

    /// <summary>Converts a request with valid defaults; each test overrides only what it is checking.</summary>
    private WorkOrder Convert(
        ServiceRequest? request = null,
        TradeType? tradeType = null,
        ServiceCategory? category = null,
        ServiceRequestPriority priority = ServiceRequestPriority.Normal,
        string title = "Blocked sink",
        string description = "Kitchen sink is blocked",
        int estimatedDurationMinutes = SchedulingRules.DefaultEstimatedDurationMinutes)
    {
        request ??= TestData.NewReviewedRequest(_plumbing, _blockedDrain);

        return WorkOrder.ConvertFrom(
            request, "WO-000001", tradeType ?? _plumbing, category ?? _blockedDrain, priority, title, description,
            estimatedDurationMinutes, TestData.AdminUserId, TestData.UtcNow);
    }

    [Fact]
    public void ConvertFrom_ReviewedRequest_CreatesDraftAndMarksRequestConverted()
    {
        var request = TestData.NewReviewedRequest(_plumbing, _blockedDrain);

        var workOrder = Convert(request);

        Assert.NotEqual(Guid.Empty, workOrder.Id);
        Assert.Equal("WO-000001", workOrder.ReferenceNumber);
        Assert.Equal(WorkOrderStatus.Draft, workOrder.Status);
        Assert.Equal(request.Id, workOrder.ServiceRequestId);
        Assert.Equal(request.CustomerId, workOrder.CustomerId);
        Assert.Equal(request.PropertyId, workOrder.PropertyId);
        Assert.Equal(60, workOrder.EstimatedDurationMinutes);
        Assert.Equal(TestData.AdminUserId, workOrder.CreatedByUserId);
        Assert.Equal(TestData.UtcNow, workOrder.CreatedAtUtc);

        Assert.Equal(ServiceRequestStatus.Converted, request.Status);
        Assert.Equal(TestData.AdminUserId, request.ConvertedByUserId);
        Assert.Equal(TestData.UtcNow, request.ConvertedAtUtc);
    }

    [Fact]
    public void ConvertFrom_RecordsTheFirstHistoryEntry()
    {
        var workOrder = Convert();

        var entry = Assert.Single(workOrder.StatusHistory);
        Assert.Null(entry.FromStatus);
        Assert.Equal(WorkOrderStatus.Draft, entry.ToStatus);
        Assert.Equal(TestData.AdminUserId, entry.ChangedByUserId);
        Assert.Equal(TestData.UtcNow, entry.ChangedAtUtc);
        Assert.Equal(workOrder.Id, entry.WorkOrderId);
    }

    [Fact]
    public void ConvertFrom_WithCorrections_StoresThemOnTheWorkOrderOnly()
    {
        var request = TestData.NewReviewedRequest(_plumbing, _blockedDrain);

        var workOrder = Convert(
            request, _electrical, _lighting, ServiceRequestPriority.Urgent, "Lights flickering", "Whole house", 120);

        Assert.Equal(_electrical.Id, workOrder.TradeTypeId);
        Assert.Equal(_lighting.Id, workOrder.ServiceCategoryId);
        Assert.Equal(ServiceRequestPriority.Urgent, workOrder.Priority);
        Assert.Equal("Lights flickering", workOrder.Title);
        Assert.Equal("Whole house", workOrder.Description);
        Assert.Equal(120, workOrder.EstimatedDurationMinutes);

        // The original request keeps what the customer reported.
        Assert.Equal(_plumbing.Id, request.TradeTypeId);
        Assert.Equal(_blockedDrain.Id, request.ServiceCategoryId);
        Assert.Equal(ServiceRequestPriority.Normal, request.Priority);
        Assert.Equal("Blocked sink", request.Title);
        Assert.Equal("Kitchen sink is blocked", request.Description);
    }

    [Fact]
    public void ConvertFrom_NewRequest_ThrowsAndLeavesRequestNew()
    {
        var request = TestData.NewRequest(_plumbing, _blockedDrain);

        var exception = Assert.Throws<DomainException>(() => Convert(request));

        Assert.Contains("Only a reviewed service request", exception.Message);
        Assert.Equal(ServiceRequestStatus.New, request.Status);
    }

    [Fact]
    public void ConvertFrom_AlreadyConvertedRequest_Throws()
    {
        var request = TestData.NewReviewedRequest(_plumbing, _blockedDrain);
        Convert(request);

        Assert.Throws<DomainException>(() => Convert(request));
    }

    [Fact]
    public void ConvertFrom_InvalidCorrection_ThrowsAndLeavesRequestReviewed()
    {
        var request = TestData.NewReviewedRequest(_plumbing, _blockedDrain);

        // Lighting is an Electrical category, so it cannot be used with Plumbing.
        var exception = Assert.Throws<DomainException>(() => Convert(request, _plumbing, _lighting));

        Assert.Contains("category does not belong", exception.Message);
        Assert.Equal(ServiceRequestStatus.Reviewed, request.Status);
        Assert.Null(request.ConvertedAtUtc);
    }

    [Fact]
    public void ConvertFrom_InactiveCategory_Throws()
    {
        _blockedDrain.Deactivate();

        Assert.Throws<DomainException>(() => Convert());
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    [InlineData(600)]
    public void ConvertFrom_EstimateInRange_Succeeds(int minutes)
    {
        Assert.Equal(minutes, Convert(estimatedDurationMinutes: minutes).EstimatedDurationMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(70)]
    [InlineData(615)]
    public void ConvertFrom_EstimateOutOfRangeOrNotInSteps_ThrowsAndLeavesRequestReviewed(int minutes)
    {
        var request = TestData.NewReviewedRequest(_plumbing, _blockedDrain);

        var exception = Assert.Throws<DomainException>(() => Convert(request, estimatedDurationMinutes: minutes));

        Assert.Contains("between 15 and 600 minutes, in 15-minute steps", exception.Message);
        Assert.Equal(ServiceRequestStatus.Reviewed, request.Status);
    }

    [Fact]
    public void ConvertFrom_BlankTitle_Throws()
    {
        Assert.Throws<DomainException>(() => Convert(title: "  "));
    }

    [Fact]
    public void Edit_Draft_ChangesDetailsAndReportsChangedFields()
    {
        var workOrder = Convert();

        var changed = workOrder.Edit(
            _electrical, _lighting, ServiceRequestPriority.Normal, "Blocked sink", "Now also the bathroom", 90);

        Assert.Equal(new[] { "TradeType", "ServiceCategory", "Description", "EstimatedDuration" }, changed);
        Assert.Equal(_lighting.Id, workOrder.ServiceCategoryId);
        Assert.Equal("Now also the bathroom", workOrder.Description);
        Assert.Equal(90, workOrder.EstimatedDurationMinutes);
    }

    [Fact]
    public void Edit_NothingChanged_ReturnsNoFields()
    {
        var workOrder = Convert();

        var changed = workOrder.Edit(
            _plumbing, _blockedDrain, ServiceRequestPriority.Normal, " Blocked sink ", "Kitchen sink is blocked", 60);

        Assert.Empty(changed);
    }

    [Fact]
    public void Edit_Scheduled_ThrowsAndKeepsDetails()
    {
        var workOrder = Convert();
        workOrder.MarkScheduled(TestData.AdminUserId, TestData.UtcNow);

        var exception = Assert.Throws<DomainException>(() => workOrder.Edit(
            _plumbing, _blockedDrain, ServiceRequestPriority.Urgent, "Blocked sink", "Kitchen sink is blocked", 60));

        Assert.Equal("Only a draft work order can be edited.", exception.Message);
        Assert.Equal(ServiceRequestPriority.Normal, workOrder.Priority);
    }

    [Fact]
    public void Edit_InvalidEstimate_ThrowsAndKeepsDetails()
    {
        var workOrder = Convert();

        Assert.Throws<DomainException>(() => workOrder.Edit(
            _plumbing, _blockedDrain, ServiceRequestPriority.Urgent, "New title", "Kitchen sink is blocked", 601));

        Assert.Equal("Blocked sink", workOrder.Title);
        Assert.Equal(ServiceRequestPriority.Normal, workOrder.Priority);
    }

    [Fact]
    public void Edit_CategoryOfAnotherTrade_Throws()
    {
        var workOrder = Convert();

        Assert.Throws<DomainException>(() => workOrder.Edit(
            _plumbing, _lighting, ServiceRequestPriority.Normal, "Blocked sink", "Kitchen sink is blocked", 60));
    }

    [Fact]
    public void MarkScheduled_ThenReturnToUnscheduled_RecordsEachChangeWithWhoAndWhen()
    {
        var workOrder = Convert();
        var scheduledAt = TestData.UtcNow.AddMinutes(5);
        var cancelledAt = TestData.UtcNow.AddMinutes(10);

        workOrder.MarkScheduled(TestData.AdminUserId, scheduledAt);
        workOrder.ReturnToUnscheduled(OtherAdminUserId, "Customer away", cancelledAt);

        Assert.Equal(WorkOrderStatus.Draft, workOrder.Status);
        Assert.Collection(
            workOrder.StatusHistory,
            first => Assert.Equal((null, WorkOrderStatus.Draft), (first.FromStatus, first.ToStatus)),
            second =>
            {
                Assert.Equal((WorkOrderStatus.Draft, WorkOrderStatus.Scheduled), (second.FromStatus, second.ToStatus));
                Assert.Equal((TestData.AdminUserId, scheduledAt), (second.ChangedByUserId, second.ChangedAtUtc));
            },
            third =>
            {
                Assert.Equal((WorkOrderStatus.Scheduled, WorkOrderStatus.Draft), (third.FromStatus, third.ToStatus));
                Assert.Equal((OtherAdminUserId, cancelledAt), (third.ChangedByUserId, third.ChangedAtUtc));
                Assert.Equal("Customer away", third.Note);
            });
    }

    [Fact]
    public void MarkScheduled_AlreadyScheduled_Throws()
    {
        var workOrder = Convert();
        workOrder.MarkScheduled(TestData.AdminUserId, TestData.UtcNow);

        Assert.Throws<DomainException>(() => workOrder.MarkScheduled(TestData.AdminUserId, TestData.UtcNow));
        Assert.Equal(2, workOrder.StatusHistory.Count);
    }

    [Fact]
    public void ReturnToUnscheduled_WhenDraft_Throws()
    {
        var workOrder = Convert();

        Assert.Throws<DomainException>(() => workOrder.ReturnToUnscheduled(TestData.AdminUserId, null, TestData.UtcNow));
        Assert.Single(workOrder.StatusHistory);
    }

    [Fact]
    public void MarkScheduled_NoActor_ThrowsAndStaysDraft()
    {
        var workOrder = Convert();

        Assert.Throws<DomainException>(() => workOrder.MarkScheduled(Guid.Empty, TestData.UtcNow));

        Assert.Equal(WorkOrderStatus.Draft, workOrder.Status);
        Assert.Single(workOrder.StatusHistory);
    }
}
