using System.Globalization;

namespace EarningsUtility.UI.Approvals;

public static class DateInputParser
{
    public const string Format = "yyyy-MM-dd";

    public static bool TryParse(string? input, out DateTime date)
    {
        return DateTime.TryParseExact(input?.Trim(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
