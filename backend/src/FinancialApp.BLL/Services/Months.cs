using System.Globalization;

namespace FinancialApp.BLL.Services;

/// <summary>A month is written "yyyy-MM" in the API and handled as the date of its first day.</summary>
public static class Months
{
    public const string Format = "yyyy-MM";

    public static bool TryParse(string? value, out DateOnly firstDay)
    {
        firstDay = default;
        if (string.IsNullOrWhiteSpace(value)
            || !DateTime.TryParseExact(value.Trim(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;

        firstDay = new DateOnly(parsed.Year, parsed.Month, 1);
        return true;
    }

    public static DateOnly FirstDay(DateOnly date) => new(date.Year, date.Month, 1);

    public static string ToText(DateOnly month) => month.ToString(Format, CultureInfo.InvariantCulture);

    public static string InvalidMessage(string? value) => $"\"{value}\" is not a month. Use the format {Format}, e.g. 2026-12.";
}
