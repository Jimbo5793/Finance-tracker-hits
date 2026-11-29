namespace FinancialApp.DB.Entities;

public static class RateJobStatuses
{
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";

    public static readonly string[] All = [Succeeded, Failed];
}
