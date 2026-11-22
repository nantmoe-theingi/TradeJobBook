using Microsoft.EntityFrameworkCore;

namespace TradeJobbook.Infrastructure.Persistence;

/// <summary>
/// Builds reference numbers such as SR-000001 or WO-000001 from a PostgreSQL sequence.
/// </summary>
/// <remarks>
/// PostgreSQL's nextval() is atomic: concurrent callers always receive different values, even across separate
/// connections and transactions. Values are never reused, so a failed save leaves a gap in the numbering rather than a
/// duplicate.
/// </remarks>
internal static class ReferenceNumberSequence
{
    public static async Task<string> NextAsync(AppDbContext dbContext, string sequenceName, string prefix, CancellationToken ct)
    {
        // The sequence name is sent as a parameter, never inserted into the SQL text.
        var nextValue = await dbContext.Database
            .SqlQuery<long>($"SELECT nextval({sequenceName}::regclass) AS \"Value\"")
            .SingleAsync(ct);

        // At least six digits; numbers beyond 999999 simply grow longer (SR-1000000).
        return $"{prefix}{nextValue:D6}";
    }
}
