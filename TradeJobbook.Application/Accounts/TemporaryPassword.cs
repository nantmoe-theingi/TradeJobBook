using System.Security.Cryptography;

namespace TradeJobbook.Application.Accounts;

/// <summary>
/// A one-time password generated on the server for a new or reset Technician account. It is shown once to the
/// person who issued it and stored only as a hash.
/// </summary>
/// <remarks>
/// <see cref="ToString"/> never returns the value, so the password cannot reach a log by accident through string
/// formatting or a logged result object. Read <see cref="Value"/> only to hash it or to return it in the response.
/// </remarks>
public sealed class TemporaryPassword
{
    public const int Length = 16;

    // Letters and digits that can't be confused when read aloud or copied by hand (no 0/O, 1/l/I).
    private const string Uppercase = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lowercase = "abcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";
    private const string Alphabet = Uppercase + Lowercase + Digits;

    private TemporaryPassword(string value) => Value = value;

    public string Value { get; }

    /// <summary>16 cryptographically random characters with at least one uppercase letter, lowercase letter and digit.</summary>
    public static TemporaryPassword Generate()
    {
        while (true)
        {
            var candidate = RandomNumberGenerator.GetString(Alphabet, Length);

            if (candidate.Any(Uppercase.Contains) && candidate.Any(Lowercase.Contains) && candidate.Any(Digits.Contains))
            {
                return new TemporaryPassword(candidate);
            }
        }
    }

    public override string ToString() => "[temporary password]";
}
