using TradeJobbook.Application.Common;

namespace TradeJobbook.UnitTests.Application;

public class SessionLifetimeTests
{
    private static readonly DateTimeOffset SignedInAt = new(2026, 11, 21, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Limits_Are30MinutesIdleAnd8HoursAbsolute()
    {
        Assert.Equal(TimeSpan.FromMinutes(30), SessionLifetime.IdleTimeout);
        Assert.Equal(TimeSpan.FromHours(8), SessionLifetime.AbsoluteLimit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(479)]
    public void AbsoluteLimit_IsNotReachedBefore8Hours(int minutesAfterSignIn)
    {
        Assert.False(SessionLifetime.HasReachedAbsoluteLimit(SignedInAt, SignedInAt.AddMinutes(minutesAfterSignIn)));
    }

    [Theory]
    [InlineData(480)]
    [InlineData(481)]
    [InlineData(24 * 60)]
    public void AbsoluteLimit_IsReachedAtAndAfter8Hours(int minutesAfterSignIn)
    {
        Assert.True(SessionLifetime.HasReachedAbsoluteLimit(SignedInAt, SignedInAt.AddMinutes(minutesAfterSignIn)));
    }
}
