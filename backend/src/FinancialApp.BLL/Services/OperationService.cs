using System.Globalization;
using System.Text.Json;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class OperationService(
    IOperationRepository operations,
    IWalletRepository wallets,
    ICategoryRepository categories) : IOperationService
{
    public const string DateFormat = "yyyy-MM-dd";
    public const int DefaultLimit = 100;
    public const int MaxLimit = 500;

    /// <summary>Largest value that fits the numeric(18,2) column.</summary>
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public async Task<CreateOperationResult> CreateAsync(int userId, CreateOperationRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
            list.Add(message);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var walletId = ValidateWalletId(request.WalletId, Fail);
        var type = ValidateType(request.Type, Fail);
        var title = ValidateTitle(request.Title, Fail);
        var amount = ValidateAmount(request.Amount, Fail);
        var date = ValidateDate(request.Date, today, Fail);
        var categoryId = ValidateOptionalId(request.CategoryId, "categoryId", "Category id", Fail);
        var subcategoryId = ValidateOptionalId(request.SubcategoryId, "subcategoryId", "Subcategory id", Fail);
        var comment = ValidateComment(request.Comment, Fail);
        var taxAmount = ValidateTaxAmount(request.TaxAmount, errors.ContainsKey("amount") ? null : amount, Fail);

        // The category and subcategory must be the user's own, belong together, and match the operation type.
        // The subcategory's flag is the default for the operation's own flag.
        var subcategoryMandatory = false;
        if (!errors.ContainsKey("categoryId") && !errors.ContainsKey("subcategoryId"))
            (categoryId, subcategoryId, subcategoryMandatory) =
                await ResolveCategoryAsync(categoryId, subcategoryId, type, userId, Fail, ct);

        var mandatory = ValidateMandatory(request.Mandatory, type, subcategoryMandatory, Fail);

        if (errors.Count > 0)
            return CreateOperationResult.Invalid(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));

        // Another user's wallet answers the same as a missing one, so wallet ids of other users can't be probed.
        if (!await wallets.ExistsForUserAsync(walletId!.Value, userId, ct))
            return CreateOperationResult.WalletNotFound();

        var operation = new Operation
        {
            WalletId = walletId.Value,
            Type = type!,
            Title = title!,
            Amount = amount,
            OccurredAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            CategoryId = categoryId,
            SubcategoryId = subcategoryId,
            IsMandatory = mandatory,
            Comment = comment,
            TaxAmount = taxAmount,
        };

        await operations.CreateWithAuditAsync(operation, userId, ct);

        return CreateOperationResult.Created(ToDto(operation));
    }

    public async Task<GetOperationsResult> GetAsync(
        int userId, string? walletId, string? type, string? limit, string? offset, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();

        int? walletIdValue = null;
        if (!string.IsNullOrWhiteSpace(walletId))
        {
            if (TryParseWhole(walletId, out var parsedWalletId)) walletIdValue = parsedWalletId;
            else errors["walletId"] = ["Wallet id must be a whole number."];
        }

        string? typeValue = null;
        if (!string.IsNullOrWhiteSpace(type))
        {
            typeValue = OperationTypes.All.FirstOrDefault(t =>
                string.Equals(t, type.Trim(), StringComparison.OrdinalIgnoreCase));
            if (typeValue is null)
                errors["type"] = [$"\"{type}\" is not an allowed type. Allowed types: {string.Join(", ", OperationTypes.All)}."];
        }

        var limitValue = DefaultLimit;
        if (!string.IsNullOrWhiteSpace(limit))
        {
            if (TryParseWhole(limit, out var parsedLimit) && parsedLimit is >= 1 and <= MaxLimit) limitValue = parsedLimit;
            else errors["limit"] = [$"Limit must be a whole number from 1 to {MaxLimit}."];
        }

        var offsetValue = 0;
        if (!string.IsNullOrWhiteSpace(offset))
        {
            if (TryParseWhole(offset, out var parsedOffset)) offsetValue = parsedOffset;
            else errors["offset"] = ["Offset must be a whole number, 0 or more."];
        }

        if (errors.Count > 0)
            return GetOperationsResult.Invalid(errors);

        // Another user's wallet answers the same as a missing one.
        if (walletIdValue is not null && !await wallets.ExistsForUserAsync(walletIdValue.Value, userId, ct))
            return GetOperationsResult.WalletNotFound();

        var list = await operations.GetForUserAsync(userId, walletIdValue, typeValue, limitValue, offsetValue, ct);
        return GetOperationsResult.Found(list.Select(ToDto).ToList());
    }

    private static int? ValidateWalletId(JsonElement? value, Action<string, string> fail)
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            fail("walletId", "Wallet is required.");
            return null;
        }

        if (value.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetInt32(out var id))
        {
            fail("walletId", "Wallet id must be a whole number.");
            return null;
        }

        return id;
    }

    /// <summary>"income" or "expense", any capitalisation. A missing type means "expense".</summary>
    private static string? ValidateType(JsonElement? json, Action<string, string> fail)
    {
        if (json is null || json.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return OperationTypes.Expense;

        var allowed = string.Join(", ", OperationTypes.All);
        if (json.Value.ValueKind != JsonValueKind.String)
        {
            fail("type", $"Type must be text. Allowed types: {allowed}.");
            return null;
        }

        var value = json.Value.GetString()!;
        if (string.IsNullOrWhiteSpace(value))
            return OperationTypes.Expense;

        // Accept any capitalisation, store the canonical spelling
        var type = OperationTypes.All.FirstOrDefault(t => string.Equals(t, value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (type is null)
            fail("type", $"\"{value}\" is not an allowed type. Allowed types: {allowed}.");
        return type;
    }

    /// <summary>Required. Trimmed, at most 100 characters.</summary>
    private static string? ValidateTitle(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrEmpty(value))
        {
            fail("title", "Title is required.");
            return null;
        }

        var title = value.Trim();
        if (title.Length == 0)
        {
            fail("title", "Title cannot be only spaces.");
            return null;
        }

        if (title.Length > Operation.MaxTitleLength)
        {
            fail("title", $"Title can be at most {Operation.MaxTitleLength} characters.");
            return null;
        }

        return title;
    }

    private static decimal ValidateAmount(JsonElement? value, Action<string, string> fail)
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            fail("amount", "Amount is required.");
            return 0;
        }

        if (value.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetDecimal(out var amount))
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

    /// <summary>Missing means today. Otherwise it must be a day of the current month (UTC).</summary>
    private static DateOnly ValidateDate(string? value, DateOnly today, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
            return today;

        if (!DateOnly.TryParseExact(value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            fail("date", $"Date must be in the format {DateFormat}.");
            return today;
        }

        var firstDay = new DateOnly(today.Year, today.Month, 1);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);
        if (date < firstDay || date > lastDay)
            fail("date", $"Date must be in the current month ({firstDay.ToString(DateFormat, CultureInfo.InvariantCulture)} " +
                         $"to {lastDay.ToString(DateFormat, CultureInfo.InvariantCulture)}).");

        return date;
    }

    /// <summary>Optional whole number. Missing or null means no value.</summary>
    private static int? ValidateOptionalId(JsonElement? value, string field, string label, Action<string, string> fail)
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return null;

        if (value.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetInt32(out var id))
        {
            fail(field, $"{label} must be a whole number.");
            return null;
        }

        return id;
    }

    /// <summary>
    /// A subcategory brings its category with it. A category alone is allowed too.
    /// Either way the kind must match the operation type. Returns the ids to save,
    /// and the flag of the subcategory (false without one), which is the default for the operation's own flag.
    /// </summary>
    private async Task<(int? CategoryId, int? SubcategoryId, bool SubcategoryMandatory)> ResolveCategoryAsync(
        int? categoryId, int? subcategoryId, string? type, int userId, Action<string, string> fail, CancellationToken ct)
    {
        if (subcategoryId is not null)
        {
            // Another user's subcategory answers the same as a missing one.
            var sub = await categories.GetSubcategoryForUserAsync(subcategoryId.Value, userId, ct);
            if (sub is null)
            {
                fail("subcategoryId", "Subcategory not found.");
                return (categoryId, null, false);
            }

            if (categoryId is not null && categoryId != sub.ParentId)
            {
                fail("subcategoryId", $"\"{sub.Name}\" belongs to {sub.Parent!.Name}, not to the category you sent.");
                return (categoryId, null, false);
            }

            if (type is not null && sub.Parent!.Kind != type)
                fail("subcategoryId",
                    $"\"{sub.Name}\" belongs to {sub.Parent.Name}, an {sub.Parent.Kind} category. An {type} needs an {type} category.");

            return (sub.ParentId, sub.Id, sub.IsMandatory);
        }

        if (categoryId is not null)
        {
            var category = await categories.GetForUserAsync(categoryId.Value, userId, ct);
            if (category is null)
                fail("categoryId", "Category not found.");
            else if (type is not null && category.Kind != type)
                fail("categoryId", $"\"{category.Name}\" is an {category.Kind} category. An {type} needs an {type} category.");
        }

        return (categoryId, null, false);
    }

    /// <summary>
    /// Expenses: true or false. When it is missing, the subcategory's flag is used (false without a subcategory).
    /// Income has no flag: missing, null or false is fine (stored as none), true is an error.
    /// Returns null when there is no flag.
    /// </summary>
    private static bool? ValidateMandatory(
        JsonElement? value, string? type, bool subcategoryDefault, Action<string, string> fail)
    {
        bool? flag;
        switch (value?.ValueKind)
        {
            case null or JsonValueKind.Undefined or JsonValueKind.Null:
                flag = null;
                break;
            case JsonValueKind.True or JsonValueKind.False:
                flag = value.Value.GetBoolean();
                break;
            default:
                fail("mandatory", "Mandatory must be true or false.");
                return null;
        }

        if (type == OperationTypes.Income)
        {
            if (flag == true)
                fail("mandatory", "Only expenses can be mandatory.");
            return null;
        }

        // type is null when the type itself is wrong, and that error is enough
        return type is null ? null : flag ?? subcategoryDefault;
    }

    /// <summary>Optional. Missing, empty or only spaces means no comment.</summary>
    private static string? ValidateComment(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var comment = value.Trim();
        if (comment.Length > Operation.MaxCommentLength)
            fail("comment", $"Comment can be at most {Operation.MaxCommentLength} characters.");
        return comment;
    }

    /// <summary>
    /// Optional. Between 0 and the amount, with at most 2 decimals.
    /// <paramref name="amount"/> is null when the amount itself is wrong; then only the tax amount's own rules are checked.
    /// </summary>
    private static decimal? ValidateTaxAmount(JsonElement? value, decimal? amount, Action<string, string> fail)
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return null;

        if (value.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetDecimal(out var tax))
        {
            fail("taxAmount", "Tax amount must be a number.");
            return null;
        }

        if (tax < 0)
            fail("taxAmount", "Tax amount must be 0 or more.");
        else if (tax != decimal.Round(tax, 2))
            fail("taxAmount", "Tax amount can have at most 2 decimals.");
        else if (amount is not null && tax > amount)
            fail("taxAmount", "Tax amount cannot be bigger than the amount.");

        return tax;
    }

    private static bool TryParseWhole(string value, out int result) =>
        int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out result);

    private static OperationDto ToDto(Operation o) => new(
        o.Id, o.WalletId, o.Type, o.Title, o.Amount, DateOnly.FromDateTime(o.OccurredAt),
        o.CategoryId, o.SubcategoryId, o.IsMandatory, o.Comment, o.TaxAmount);
}