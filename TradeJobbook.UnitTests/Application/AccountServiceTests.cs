using TradeJobbook.Application.Accounts;
using TradeJobbook.Application.Audit;
using TradeJobbook.Application.Common;
using TradeJobbook.Domain.Audit;
using TradeJobbook.Domain.Common;
using TradeJobbook.UnitTests.TestDoubles;

namespace TradeJobbook.UnitTests.Application;

public class AccountServiceTests
{
    private readonly RecordingUserAccounts _accounts = new();
    private readonly RecordingAuditLog _auditLog = new();
    private readonly RecordingUnitOfWork _unitOfWork = new();
    private readonly AccountService _service;

    public AccountServiceTests()
    {
        _service = new AccountService(_accounts, _auditLog, _unitOfWork, new FixedTimeProvider(TestData.UtcNow));
    }

    [Fact]
    public async Task ChangePassword_ChangesItAndAuditsWhoAndWhen_InOneCommittedTransaction()
    {
        await _service.ChangePasswordAsync(TestData.AdminUserId, "Old-Password-1", "New-Password-2", CancellationToken.None);

        Assert.Equal(TestData.AdminUserId, _accounts.ChangedUserId);
        var auditEvent = Assert.Single(_auditLog.Events);
        Assert.Equal(
            (AuditTargetType.User, TestData.AdminUserId, AuditAction.PasswordChanged, TestData.AdminUserId, TestData.UtcNow, (string?)null),
            (auditEvent.TargetType, auditEvent.TargetId, auditEvent.Action, auditEvent.ActorUserId, auditEvent.OccurredAtUtc, auditEvent.Details));
        Assert.True(_unitOfWork.Saved);
        Assert.True(_unitOfWork.Committed);
    }

    [Theory]
    [InlineData(null, "New-Password-2")]
    [InlineData("Old-Password-1", "")]
    public async Task ChangePassword_MissingPassword_IsRejectedBeforeAnythingChanges(string? current, string? next)
    {
        await Assert.ThrowsAsync<DomainException>(
            () => _service.ChangePasswordAsync(TestData.AdminUserId, current, next, CancellationToken.None));

        AssertNothingChanged();
    }

    [Fact]
    public async Task ChangePassword_SameAsCurrent_IsRejectedBeforeAnythingChanges()
    {
        var exception = await Assert.ThrowsAsync<DomainException>(
            () => _service.ChangePasswordAsync(TestData.AdminUserId, "Same-Password-1", "Same-Password-1", CancellationToken.None));

        Assert.Equal("The new password must be different from the current password.", exception.Message);
        AssertNothingChanged();
    }

    [Fact]
    public async Task ChangePassword_RejectedByTheAccountStore_IsNotAuditedOrCommitted()
    {
        _accounts.Failure = new DomainException("The current password is incorrect.");

        await Assert.ThrowsAsync<DomainException>(
            () => _service.ChangePasswordAsync(TestData.AdminUserId, "Wrong-Password-1", "New-Password-2", CancellationToken.None));

        Assert.Empty(_auditLog.Events);
        Assert.False(_unitOfWork.Committed);
    }

    private void AssertNothingChanged()
    {
        Assert.Null(_accounts.ChangedUserId);
        Assert.Empty(_auditLog.Events);
        Assert.False(_unitOfWork.Committed);
    }

    private sealed class RecordingUserAccounts : IUserAccounts
    {
        public Guid? ChangedUserId { get; private set; }
        public Exception? Failure { get; set; }

        public Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            ChangedUserId = userId;
            return Task.CompletedTask;
        }

        public Task<Guid> CreateTechnicianAsync(string email, string displayName, TemporaryPassword temporaryPassword, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<bool> ChangeDisplayNameAsync(Guid userId, string displayName, CancellationToken ct) => throw new NotSupportedException();

        public Task IssueTemporaryPasswordAsync(Guid userId, TemporaryPassword temporaryPassword, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task EndSessionsAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class RecordingAuditLog : IAuditLog
    {
        public List<AuditEvent> Events { get; } = new();

        public void Add(AuditEvent auditEvent) => Events.Add(auditEvent);
    }

    private sealed class RecordingUnitOfWork : IUnitOfWork, IUnitOfWorkTransaction
    {
        public bool Saved { get; private set; }
        public bool Committed { get; private set; }

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct) => Task.FromResult<IUnitOfWorkTransaction>(this);

        public Task SaveChangesAsync(CancellationToken ct)
        {
            Saved = true;
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken ct)
        {
            Committed = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
