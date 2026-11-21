namespace TradeJobbook.Application.Common;

/// <summary>
/// How long a signed-in browser session lasts.
/// </summary>
/// <remarks>
/// Two separate limits apply. The idle timeout slides: each request made while signed in extends it.
/// The absolute limit never moves: it is measured from the moment of sign-in, so even a session that
/// is active all day ends 8 hours after the user signed in.
/// </remarks>
public static class SessionLifetime
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan AbsoluteLimit = TimeSpan.FromHours(8);

    /// <summary>True once the absolute limit, counted from sign-in, has been reached.</summary>
    public static bool HasReachedAbsoluteLimit(DateTimeOffset signedInAtUtc, DateTimeOffset nowUtc) =>
        nowUtc - signedInAtUtc >= AbsoluteLimit;
}
