namespace FinancialApp.BLL.Models;

public record ConversionPreviewResult(ConversionPreviewDto? Preview, IReadOnlyDictionary<string, string[]> Errors)
{
    public bool Succeeded => Preview is not null;

    public static ConversionPreviewResult Ok(ConversionPreviewDto preview) =>
        new(preview, new Dictionary<string, string[]>());

    public static ConversionPreviewResult Invalid(IReadOnlyDictionary<string, string[]> errors) => new(null, errors);
}