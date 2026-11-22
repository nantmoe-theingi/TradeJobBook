using System.Text.RegularExpressions;

namespace TradeJobbook.Domain.Common;

/// <summary>
/// The phone number format shared by customers and technicians.
/// </summary>
internal static class PhoneNumber
{
    public const string InvalidFormatMessage = "Phone may only contain digits, spaces, and the characters + - ( ).";

    private static readonly Regex Pattern = new(@"^[0-9+\-() ]+$", RegexOptions.Compiled);

    public static bool IsValid(string phone) => Pattern.IsMatch(phone);
}
