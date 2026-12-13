namespace FinancialApp.DB.Entities;

public static class AuditActions
{
    public const string WalletCreated = "wallet.created";
    public const string WalletUpdated = "wallet.updated";
    public const string WalletDeleted = "wallet.deleted";
    public const string OperationCreated = "operation.created";
    public const string OperationUpdated = "operation.updated";
    public const string OperationDeleted = "operation.deleted";
    public const string CategoryCreated = "category.created";
    public const string CategoryUpdated = "category.updated";
    public const string CategoryDeleted = "category.deleted";
    public const string CategoriesReordered = "category.order_changed";
    public const string SubcategoryCreated = "subcategory.created";
    public const string UserCreated = "user.created";
    public const string PrimaryCurrencyChanged = "user.primary_currency_changed";
    public const string PlanUpdated = "plan.updated";
    public const string PlanCreated = "plan.created";
    public const string PlanConfirmed = "plan.confirmed";
    public const string PasswordReset = "user.password_reset";
    public const string RecurringCreated = "recurring.created";
    public const string RecurringDeleted = "recurring.deleted";
    public const string RecurringActiveChanged = "recurring.active_changed";
}
