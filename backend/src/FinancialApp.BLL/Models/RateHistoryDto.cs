namespace FinancialApp.BLL.Models;

/// <summary>The rate of a currency pair per day, newest first. A day without a rate for both currencies is not listed.</summary>
public record RateHistoryDto(string From, string To, DateOnly Start, DateOnly End, IReadOnlyList<DailyRateDto> Rates);

/// <param name="Rate">How much of "to" one unit of "from" is worth on that day.</param>
public record DailyRateDto(DateOnly Date, decimal Rate);
