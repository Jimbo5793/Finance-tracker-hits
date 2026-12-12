using System.Globalization;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;

namespace FinancialApp.BLL.Services;

public class ExchangeRateService(
    ICurrencyConverter converter,
    ICurrencyRepository currencies,
    IExchangeRateRepository rates,
    TimeProvider time) : IExchangeRateService
{
    public const int DefaultHistoryDays = 30;
    /// <summary>The rule: a longer range is an error (it is not cut), so the answer never holds less than was asked for.</summary>
    public const int MaxHistoryDays = 366;

    /// <summary>Largest value that fits the numeric(18,2) column.</summary>
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public async Task<ConversionPreviewResult> PreviewAsync(
        string? from, string? to, string? amount, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
            list.Add(message);
        }

        var codes = (await currencies.GetAllAsync(ct)).Select(c => c.Code).ToList();
        var fromCode = ValidateCurrency(from, "from", codes, Fail);
        var toCode = ValidateCurrency(to, "to", codes, Fail);
        var value = ValidateAmount(amount, Fail);

        if (errors.Count > 0)
            return ConversionPreviewResult.Invalid(ToArrays(errors));

        // Today's rates (UTC), or the newest day before it on which both currencies have one.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await converter.ConvertAsync(value, fromCode!, toCode!, today, ct);

        if (!result.Succeeded)
        {
            if (result.NoCommonDate)
                Fail("to", $"{fromCode} and {toCode} have no exchange rate on the same day.");
            else
                foreach (var code in result.MissingCurrencies)
                {
                    var message = $"There is no exchange rate for {code}.";
                    if (code == fromCode) Fail("from", message);
                    if (code == toCode) Fail("to", message);
                }

            return ConversionPreviewResult.Invalid(ToArrays(errors));
        }

        var conversion = result.Conversion!;
        return ConversionPreviewResult.Ok(new ConversionPreviewDto(
            fromCode!, toCode!, value, conversion.Amount, conversion.Rate, conversion.RateDate));
    }

    public async Task<ServiceResult<RateHistoryDto>> GetHistoryAsync(
        string? from, string? to, string? start, string? end, CancellationToken ct = default)
    {
        var errors = new FieldErrors();
        var codes = (await currencies.GetAllAsync(ct)).Select(c => c.Code).ToList();
        var fromCode = ValidateCurrency(from, "from", codes, errors.Add);
        var toCode = ValidateCurrency(to, "to", codes, errors.Add);
        // The rule: a currency against itself is not a pair, so the answer is an error and not a list of 1s.
        if (fromCode is not null && fromCode == toCode)
            errors.Add("to", "\"from\" and \"to\" must be different currencies.");

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var endDate = ValidateDate(end, "end", errors) ?? today;
        var startDate = ValidateDate(start, "start", errors) ?? endDate.AddDays(1 - DefaultHistoryDays);

        if (!errors.Has("start") && !errors.Has("end"))
        {
            if (startDate > endDate)
                errors.Add("start", $"The start ({startDate:yyyy-MM-dd}) must not be after the end ({endDate:yyyy-MM-dd}).");
            else if (endDate.DayNumber - startDate.DayNumber + 1 > MaxHistoryDays)
                errors.Add("end", $"The range can be at most {MaxHistoryDays} days.");
        }

        if (errors.Any)
            return ServiceResult<RateHistoryDto>.Invalid(errors.ToDictionary());

        var rows = await rates.GetHistoryAsync([fromCode!, toCode!], startDate, endDate, ct);
        var byDay = rows.GroupBy(r => r.RateDate).ToDictionary(g => g.Key, g => g.ToDictionary(r => r.CurrencyCode, r => r.Rate));

        // Only days with a rate for both currencies, calculated like CurrencyConverter (to / from, 8 decimals).
        var list = byDay
            .Where(d => d.Value.ContainsKey(fromCode!) && d.Value.ContainsKey(toCode!))
            .Select(d => new DailyRateDto(d.Key,
                decimal.Round(d.Value[toCode!] / d.Value[fromCode!], 8, MidpointRounding.AwayFromZero)))
            .OrderByDescending(d => d.Date)
            .ToList();

        return ServiceResult<RateHistoryDto>.Ok(new RateHistoryDto(fromCode!, toCode!, startDate, endDate, list));
    }

    private static DateOnly? ValidateDate(string? value, string parameter, FieldErrors errors)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;

        errors.Add(parameter, $"\"{value}\" is not a date. Use the format yyyy-MM-dd.");
        return null;
    }

    private static string? ValidateCurrency(
        string? value, string parameter, List<string> allowed, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            fail(parameter, $"Parameter \"{parameter}\" is required.");
            return null;
        }

        var code = allowed.FirstOrDefault(c => string.Equals(c, value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (code is null)
            fail(parameter, $"\"{value}\" is not in the currency list. Allowed: {string.Join(", ", allowed)}.");
        return code;
    }

    private static decimal ValidateAmount(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            fail("amount", "Amount is required.");
            return 0;
        }

        // A sign is allowed so that "-5" says "more than 0" instead of "not a number".
        if (!decimal.TryParse(value.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var amount))
        {
            fail("amount", "Amount must be a number.");
            return 0;
        }

        if (amount <= 0)
            fail("amount", "Amount must be more than 0.");
        else if (amount != decimal.Round(amount, 2))
            fail("amount", "Amount can have at most 2 decimals.");
        else if (amount > MaxAmount)
            fail("amount", "Amount is too large.");

        return amount;
    }

    private static Dictionary<string, string[]> ToArrays(Dictionary<string, List<string>> errors) =>
        errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
}