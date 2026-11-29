namespace FinancialApp.BLL.Services;

/// <summary>The rate provider's answer was refused. <see cref="Problems"/> lists every reason (one per currency).</summary>
public class RateProviderException(IReadOnlyList<string> problems, Exception? inner = null)
    : Exception("Exchange rates refused: " + string.Join(" ", problems), inner)
{
    public RateProviderException(string problem, Exception? inner = null) : this([problem], inner) { }

    public IReadOnlyList<string> Problems { get; } = problems;
}
