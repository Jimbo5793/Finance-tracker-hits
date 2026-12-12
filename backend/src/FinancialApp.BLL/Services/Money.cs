using System.Globalization;

namespace FinancialApp.BLL.Services;

public static class Money
{
    private static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = "." };

    /// <summary>An amount for a message: "5 000", "1 234.5".</summary>
    public static string Format(decimal amount) => amount.ToString("#,0.##", Numbers);
}
