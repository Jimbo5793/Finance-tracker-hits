using System.Globalization;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;

namespace FinancialApp.BLL.Services;

public class ExchangeRateService(ICurrencyConverter converter, ICurrencyRepository currencies) : IExchangeRateService
{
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