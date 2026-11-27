namespace FinancialApp.BLL.Models;

public record Conversion(decimal Amount, decimal Rate, DateOnly? RateDate);

/// <summary>Either the conversion, or the currencies that have no rate.</summary>
public record ConversionResult(Conversion? Conversion, IReadOnlyList<string> MissingCurrencies, bool NoCommonDate)
{
    public bool Succeeded => Conversion is not null;

    public static ConversionResult Ok(Conversion conversion) => new(conversion, [], false);

    public static ConversionResult NoRate(IReadOnlyList<string> missing, bool noCommonDate) =>
        new(null, missing, noCommonDate);
}