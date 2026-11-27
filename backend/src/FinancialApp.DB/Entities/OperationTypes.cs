namespace FinancialApp.DB.Entities;

public static class OperationTypes
{
    public const string Income = "income";
    public const string Expense = "expense";
    public const string Transfer = "transfer";

    public static readonly string[] All = [Income, Expense, Transfer];
    public static readonly string[] Stored = All;
    public static readonly string[] Creatable = [Income, Expense];
}