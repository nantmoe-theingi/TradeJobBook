using TradeJobbook.Domain.Common;
using TradeJobbook.Domain.Scheduling;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.WorkOrders;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Domain;

/// <summary>Scenario 4: the customer charge, material unit costs and travel or other costs on a completed work order.</summary>
public class WorkOrderCostingTests
{
    private static readonly Guid TechnicianId = Guid.Parse("f0000000-0000-0000-0000-000000000001");
    private static readonly Guid TechnicianUserId = Guid.Parse("f0000000-0000-0000-0000-000000000002");
    private static readonly Guid OwnerUserId = Guid.Parse("f0000000-0000-0000-0000-000000000003");

    // 01:00 UTC on Saturday 21 November 2026 is 14:00 in Auckland.
    private static readonly DateTime VisitStart = TestData.UtcNow.AddDays(1);
    private static readonly DateTime DuringVisit = VisitStart.AddMinutes(30);
    private static readonly DateTime Later = VisitStart.AddDays(2);

    private readonly WorkOrder _workOrder;
    private readonly Appointment _visit;
    private MaterialUsage _material = null!;

    public WorkOrderCostingTests()
    {
        var plumbing = TestData.NewTradeType();
        var blockedDrain = TestData.NewCategory(plumbing);
        _workOrder = WorkOrder.ConvertFrom(
            TestData.NewReviewedRequest(plumbing, blockedDrain), "WO-000001", plumbing, blockedDrain,
            ServiceRequestPriority.High, "Blocked sink", "Kitchen sink is blocked", 60, TestData.AdminUserId, TestData.UtcNow);
        _visit = Appointment.Schedule(_workOrder.Id, TechnicianId, VisitStart, 60, TestData.AdminUserId, TestData.UtcNow);
        _workOrder.MarkScheduled(TestData.AdminUserId, TestData.UtcNow);
    }

    /// <summary>Starts the job, records labour and one material, and completes it, as the technician would.</summary>
    private void CompleteJob()
    {
        StartAndRecord();
        _workOrder.Complete(_visit, TechnicianUserId, "Cleared the drain", DuringVisit);
    }

    private void StartAndRecord()
    {
        _workOrder.Start(_visit, TechnicianUserId, VisitStart);
        _workOrder.AddLabour(_visit, TechnicianUserId, VisitStart, DuringVisit, null, DuringVisit);
        _material = _workOrder.AddMaterial(_visit, TechnicianUserId, "Trap", 2, "each", DuringVisit);
    }

    // ---- only once the job is completed ------------------------------------------

    public static TheoryData<string> CostingActions => new() { "charge", "unit cost", "add cost", "change cost", "delete cost" };

    private void RunCosting(string action)
    {
        switch (action)
        {
            case "charge": _workOrder.SetCustomerCharge(450m, TestData.AdminUserId, Later); break;
            case "unit cost": _workOrder.SetMaterialUnitCost(_material?.Id ?? Guid.NewGuid(), 12.50m, TestData.AdminUserId, Later); break;
            case "add cost": _workOrder.AddCost(JobCostType.Travel, "Call-out travel", 30m, TestData.AdminUserId, Later); break;
            case "change cost": _workOrder.ChangeCost(Guid.NewGuid(), JobCostType.Travel, "Travel", 30m, TestData.AdminUserId, Later); break;
            case "delete cost": _workOrder.DeleteCost(Guid.NewGuid()); break;
        }
    }

    [Theory]
    [MemberData(nameof(CostingActions))]
    public void Costing_BeforeTheJobIsCompleted_Throws(string action)
    {
        // Scheduled, then in progress: neither allows costing.
        var whileScheduled = Assert.Throws<DomainException>(() => RunCosting(action));
        StartAndRecord();
        var whileInProgress = Assert.Throws<DomainException>(() => RunCosting(action));

        Assert.Equal("Charges and costs can only be entered once the job is completed.", whileScheduled.Message);
        Assert.Equal(whileScheduled.Message, whileInProgress.Message);
        Assert.Null(_workOrder.CustomerCharge);
        Assert.Empty(_workOrder.Costs);
        Assert.Null(_material.UnitCost);
    }

    [Fact]
    public void WorkRecords_StayReadOnly_WhileCostingIsEntered()
    {
        CompleteJob();
        _workOrder.SetCustomerCharge(450m, TestData.AdminUserId, Later);

        var exception = Assert.Throws<DomainException>(() =>
            _workOrder.ChangeMaterial(_material.Id, TechnicianUserId, "Trap", 3, "each"));

        Assert.Equal("This job is completed and can't be changed.", exception.Message);
        Assert.Equal(2, _material.Quantity);
    }

    // ---- customer charge -----------------------------------------------------------

    [Fact]
    public void SetCustomerCharge_RecordsTheAmount_AndWhoSetItAndWhen()
    {
        CompleteJob();

        var change = _workOrder.SetCustomerCharge(450m, TestData.AdminUserId, Later);

        Assert.Equal(new AmountChange(null, 450m), change);
        Assert.True(change.HasChanged);
        Assert.Equal((450m, TestData.AdminUserId, Later),
            (_workOrder.CustomerCharge, _workOrder.CustomerChargeSetByUserId, _workOrder.CustomerChargeSetAtUtc));
    }

    [Fact]
    public void SetCustomerCharge_Changed_ReturnsTheOldAndNewAmount()
    {
        CompleteJob();
        _workOrder.SetCustomerCharge(450m, TestData.AdminUserId, Later);

        var change = _workOrder.SetCustomerCharge(480.50m, OwnerUserId, Later.AddHours(1));

        Assert.Equal(new AmountChange(450m, 480.50m), change);
        Assert.Equal((480.50m, OwnerUserId, Later.AddHours(1)),
            (_workOrder.CustomerCharge, _workOrder.CustomerChargeSetByUserId, _workOrder.CustomerChargeSetAtUtc));
    }

    [Fact]
    public void SetCustomerCharge_SameAmount_ChangesNothing()
    {
        CompleteJob();
        _workOrder.SetCustomerCharge(450m, TestData.AdminUserId, Later);

        var change = _workOrder.SetCustomerCharge(450.00m, OwnerUserId, Later.AddHours(1));

        Assert.False(change.HasChanged);
        Assert.Equal((TestData.AdminUserId, Later), (_workOrder.CustomerChargeSetByUserId, _workOrder.CustomerChargeSetAtUtc));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.01)]
    [InlineData(999_999.99)]
    public void SetCustomerCharge_FromZeroToTheMaximum_IsAccepted(decimal amount)
    {
        CompleteJob();

        _workOrder.SetCustomerCharge(amount, TestData.AdminUserId, Later);

        Assert.Equal(amount, _workOrder.CustomerCharge);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1_000_000)]
    [InlineData(12.345)]
    public void SetCustomerCharge_OutOfRangeOrPartCents_Throws(decimal amount)
    {
        CompleteJob();

        var exception = Assert.Throws<DomainException>(() => _workOrder.SetCustomerCharge(amount, TestData.AdminUserId, Later));

        Assert.Equal("Customer charge must be between $0.00 and $999,999.99, in dollars and cents.", exception.Message);
        Assert.Null(_workOrder.CustomerCharge);
    }

    [Fact]
    public void SetCustomerCharge_WithoutWhoSetIt_Throws()
    {
        CompleteJob();

        Assert.Throws<DomainException>(() => _workOrder.SetCustomerCharge(450m, Guid.Empty, Later));
        Assert.Null(_workOrder.CustomerCharge);
    }

    // ---- material unit costs -------------------------------------------------------

    [Fact]
    public void SetMaterialUnitCost_RecordsTheCostOnTheLine_AndReturnsTheChange()
    {
        CompleteJob();

        var first = _workOrder.SetMaterialUnitCost(_material.Id, 12.50m, TestData.AdminUserId, Later);
        var second = _workOrder.SetMaterialUnitCost(_material.Id, 14m, OwnerUserId, Later.AddHours(1));

        Assert.Equal(new AmountChange(null, 12.50m), first);
        Assert.Equal(new AmountChange(12.50m, 14m), second);
        Assert.Equal((14m, OwnerUserId, Later.AddHours(1)), (_material.UnitCost, _material.UnitCostSetByUserId, _material.UnitCostSetAtUtc));
    }

    [Fact]
    public void SetMaterialUnitCost_SameCost_ChangesNothing()
    {
        CompleteJob();
        _workOrder.SetMaterialUnitCost(_material.Id, 12.50m, TestData.AdminUserId, Later);

        var change = _workOrder.SetMaterialUnitCost(_material.Id, 12.5m, OwnerUserId, Later.AddHours(1));

        Assert.False(change!.HasChanged);
        Assert.Equal((TestData.AdminUserId, Later), (_material.UnitCostSetByUserId, _material.UnitCostSetAtUtc));
    }

    [Fact]
    public void SetMaterialUnitCost_UnknownLine_ReturnsNull()
    {
        CompleteJob();

        Assert.Null(_workOrder.SetMaterialUnitCost(Guid.NewGuid(), 12.50m, TestData.AdminUserId, Later));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1_000_000)]
    [InlineData(0.001)]
    public void SetMaterialUnitCost_InvalidCost_Throws(decimal unitCost)
    {
        CompleteJob();

        var exception = Assert.Throws<DomainException>(() =>
            _workOrder.SetMaterialUnitCost(_material.Id, unitCost, TestData.AdminUserId, Later));

        Assert.Equal("Unit cost must be between $0.00 and $999,999.99, in dollars and cents.", exception.Message);
        Assert.Null(_material.UnitCost);
    }

    // ---- travel and other costs ----------------------------------------------------

    [Fact]
    public void AddCost_AddsTheLine_WithWhoAddedItAndWhen()
    {
        CompleteJob();

        var cost = _workOrder.AddCost(JobCostType.Travel, "  Call-out travel  ", 30m, TestData.AdminUserId, Later);

        Assert.Same(cost, Assert.Single(_workOrder.Costs));
        Assert.Equal((_workOrder.Id, JobCostType.Travel, "Call-out travel", 30m), (cost.WorkOrderId, cost.Type, cost.Description, cost.Amount));
        Assert.Equal((TestData.AdminUserId, Later), (cost.CreatedByUserId, cost.CreatedAtUtc));
        Assert.Null(cost.ChangedByUserId);
        Assert.Null(cost.ChangedAtUtc);
    }

    [Fact]
    public void AddCost_InvalidDetails_Throws()
    {
        CompleteJob();

        Assert.Throws<DomainException>(() => _workOrder.AddCost((JobCostType)0, "Travel", 30m, TestData.AdminUserId, Later));
        Assert.Throws<DomainException>(() => _workOrder.AddCost(JobCostType.Other, "  ", 30m, TestData.AdminUserId, Later));
        Assert.Throws<DomainException>(() =>
            _workOrder.AddCost(JobCostType.Other, new string('x', JobCost.DescriptionMaxLength + 1), 30m, TestData.AdminUserId, Later));
        var amount = Assert.Throws<DomainException>(() => _workOrder.AddCost(JobCostType.Other, "Skip bin", -5m, TestData.AdminUserId, Later));

        Assert.Equal("Cost amount must be between $0.00 and $999,999.99, in dollars and cents.", amount.Message);
        Assert.Empty(_workOrder.Costs);
    }

    [Fact]
    public void AddCost_AfterTheMaximum_Throws()
    {
        CompleteJob();
        for (var i = 0; i < WorkOrder.MaxCosts; i++)
        {
            _workOrder.AddCost(JobCostType.Other, $"Cost {i}", 1m, TestData.AdminUserId, Later);
        }

        var exception = Assert.Throws<DomainException>(() => _workOrder.AddCost(JobCostType.Other, "One more", 1m, TestData.AdminUserId, Later));

        Assert.Equal("A work order can have at most 50 cost lines.", exception.Message);
        Assert.Equal(WorkOrder.MaxCosts, _workOrder.Costs.Count);
    }

    [Fact]
    public void ChangeCost_ByAnyOfficeUser_RecordsWhatChanged_WithTheOldAndNewTypeAndAmount()
    {
        CompleteJob();
        var cost = _workOrder.AddCost(JobCostType.Travel, "Travel", 30m, TestData.AdminUserId, Later);

        var change = _workOrder.ChangeCost(cost.Id, JobCostType.Other, "Parking", 12.50m, OwnerUserId, Later.AddHours(1));

        Assert.NotNull(change);
        Assert.Equal(new[] { "Type", "Description", "Amount" }, change.ChangedFields);
        Assert.Equal((JobCostType.Travel, 30m, JobCostType.Other, 12.50m), (change.OldType, change.OldAmount, change.NewType, change.NewAmount));
        Assert.Equal((JobCostType.Other, "Parking", 12.50m), (cost.Type, cost.Description, cost.Amount));
        Assert.Equal((OwnerUserId, Later.AddHours(1)), (cost.ChangedByUserId, cost.ChangedAtUtc));
    }

    [Fact]
    public void ChangeCost_NothingDifferent_RecordsNoChange()
    {
        CompleteJob();
        var cost = _workOrder.AddCost(JobCostType.Travel, "Travel", 30m, TestData.AdminUserId, Later);

        var change = _workOrder.ChangeCost(cost.Id, JobCostType.Travel, " Travel ", 30.00m, OwnerUserId, Later.AddHours(1));

        Assert.False(change!.HasChanges);
        Assert.Null(cost.ChangedByUserId);
    }

    [Fact]
    public void ChangeCost_InvalidAmount_Throws_AndKeepsTheCost()
    {
        CompleteJob();
        var cost = _workOrder.AddCost(JobCostType.Travel, "Travel", 30m, TestData.AdminUserId, Later);

        Assert.Throws<DomainException>(() => _workOrder.ChangeCost(cost.Id, JobCostType.Other, "Parking", 1.005m, OwnerUserId, Later));

        Assert.Equal((JobCostType.Travel, "Travel", 30m), (cost.Type, cost.Description, cost.Amount));
    }

    [Fact]
    public void ChangeOrDeleteCost_UnknownLine_ReturnsNull()
    {
        CompleteJob();

        Assert.Null(_workOrder.ChangeCost(Guid.NewGuid(), JobCostType.Travel, "Travel", 30m, TestData.AdminUserId, Later));
        Assert.Null(_workOrder.DeleteCost(Guid.NewGuid()));
    }

    [Fact]
    public void DeleteCost_RemovesTheLine_AndReturnsIt()
    {
        CompleteJob();
        var travel = _workOrder.AddCost(JobCostType.Travel, "Travel", 30m, TestData.AdminUserId, Later);
        var parking = _workOrder.AddCost(JobCostType.Other, "Parking", 8m, TestData.AdminUserId, Later);

        var deleted = _workOrder.DeleteCost(travel.Id);

        Assert.Same(travel, deleted);
        Assert.Same(parking, Assert.Single(_workOrder.Costs));
    }
}
