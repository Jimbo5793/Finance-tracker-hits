namespace FinancialApp.BLL.Models;

public class AppTimeOptions
{
    public const string Section = "App";

    /// <summary>
    /// The one time zone the whole app uses to decide what "today" and "the current month" are (IANA id, e.g.
    /// "Asia/Tomsk"). Default UTC. Exchange rate days stay in UTC, as the rate API gives them.
    /// </summary>
    public string TimeZone { get; set; } = "UTC";
}
