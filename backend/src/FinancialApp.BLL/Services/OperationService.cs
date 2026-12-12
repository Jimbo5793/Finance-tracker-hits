using System.Globalization;
using System.Text.Json;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class OperationService(
    IOperationRepository operations,
    IWalletRepository wallets,
    ICategoryRepository categories,
    ICurrencyConverter converter,
    IMonthRule months) : IOperationService
{
    public const string DateFormat = "yyyy-MM-dd";
    public const int DefaultLimit = 100;
    public const int MaxLimit = 500;

    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public const string PreviousMonthMessage = "Operations of previous months cannot be changed.";
    public const string TransferMessage = "Transfers cannot be edited.";
    public const string MoveIntoClosedMonthMessage =
        "Operations cannot be moved into a closed month. Months before the current month are closed.";

    public async Task<CreateOperationResult> CreateAsync(int userId, CreateOperationRequest request, CancellationToken ct = default)
    {
        var (operation, errors) = await ValidateAsync(userId, request, OperationTypes.Expense, null, ct);
        if (operation is null)
            return CreateOperationResult.Invalid(errors);

        if (!await wallets.ExistsForUserAsync(operation.WalletId, userId, ct))
            return CreateOperationResult.WalletNotFound();

        await operations.CreateWithAuditAsync(operation, userId, ct);

        return CreateOperationResult.Created(ToDto(operation));
    }

    public async Task<UpdateOperationResult> UpdateAsync(
        int userId, int id, CreateOperationRequest request, CancellationToken ct = default)
    {
        var old = await operations.GetForUserAsync(id, userId, ct);
        if (old is null)
            return UpdateOperationResult.NotFound();
        if (old.Type == OperationTypes.Transfer)
            return UpdateOperationResult.NotEditable(TransferMessage);

        // The closed-month rule (IMonthRule): nothing moves out of a closed month, and nothing moves into one.
        var oldDate = DateOnly.FromDateTime(old.OccurredAt);
        if (months.IsClosed(oldDate))
            return UpdateOperationResult.NotEditable(PreviousMonthMessage);
        // A refusal that still names the field, as PUT has answered a date of a previous month since T3FIN-152.
        if (DateOnly.TryParseExact(request.Date?.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var newDate)
            && months.IsClosed(newDate))
            return UpdateOperationResult.Invalid(new Dictionary<string, string[]> { ["date"] = [MoveIntoClosedMonthMessage] });

        // Same rules as POST, except that a missing type or date keeps the operation's own value.
        var (operation, errors) = await ValidateAsync(userId, request, old.Type, oldDate, ct);
        if (operation is null)
            return UpdateOperationResult.Invalid(errors);

        if (operation.WalletId != old.WalletId && !await wallets.ExistsForUserAsync(operation.WalletId, userId, ct))
            return UpdateOperationResult.WalletNotFound();

        operation.Id = old.Id;
        await operations.UpdateWithAuditAsync(old, operation, userId, ct);

        return UpdateOperationResult.Updated(ToDto(operation));
    }

    public async Task<DeleteOperationResult> DeleteAsync(int userId, int id, CancellationToken ct = default)
    {
        var operation = await operations.GetForUserAsync(id, userId, ct);
        if (operation is null)
            return DeleteOperationResult.NotFound();

        if (months.IsClosed(DateOnly.FromDateTime(operation.OccurredAt)))
            return DeleteOperationResult.NotDeletable(PreviousMonthMessage);

        // Balances are calculated from the operations, so both wallets of a transfer are right again at once.
        return await operations.DeleteWithAuditAsync(operation, userId, ct)
            ? DeleteOperationResult.Deleted()
            : DeleteOperationResult.NotFound(); // deleted by a parallel request
    }

    public async Task<OperationDto?> GetByIdAsync(int userId, int id, CancellationToken ct = default) =>
        await operations.GetForUserAsync(id, userId, ct) is { } operation ? ToDto(operation) : null;

    /// <summary>
    /// Checks an income or expense the way POST and PUT /operations do. Returns the operation (not saved, no id)
    /// or the errors per field. <paramref name="defaultType"/> and <paramref name="defaultDate"/> (null: today)
    /// are used when the request has no type or date. Whether the wallet is the user's is checked by the caller.
    /// </summary>
    private async Task<(Operation? Operation, Dictionary<string, string[]> Errors)> ValidateAsync(
        int userId, CreateOperationRequest request, string defaultType, DateOnly? defaultDate, CancellationToken ct)
    {
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
            list.Add(message);
        }

        var today = months.Today;

        var walletId = ValidateWalletId(request.WalletId, "walletId", "Wallet", Fail);
        var type = ValidateType(request.Type, defaultType, Fail);
        var title = ValidateTitle(request.Title, Fail);
        var amount = ValidateAmount(request.Amount, Fail);
        var date = ValidateDate(request.Date, today, defaultDate ?? today, Fail);
        var categoryId = ValidateOptionalId(request.CategoryId, "categoryId", "Category id", Fail);
        var subcategoryId = ValidateOptionalId(request.SubcategoryId, "subcategoryId", "Subcategory id", Fail);
        var comment = ValidateComment(request.Comment, Fail);
        var taxAmount = ValidateTaxAmount(request.TaxAmount, errors.ContainsKey("amount") ? null : amount, Fail);
        
        var subcategoryMandatory = false;
        if (!errors.ContainsKey("categoryId") && !errors.ContainsKey("subcategoryId"))
            (categoryId, subcategoryId, subcategoryMandatory) =
                await ResolveCategoryAsync(categoryId, subcategoryId, type, userId, Fail, ct);

        var mandatory = ValidateMandatory(request.Mandatory, type, subcategoryMandatory, Fail);

        if (errors.Count > 0)
            return (null, ToArrays(errors));

        return (new Operation
        {
            WalletId = walletId!.Value,
            Type = type!,
            Title = title!,
            Amount = amount,
            OccurredAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            CategoryId = categoryId,
            SubcategoryId = subcategoryId,
            IsMandatory = mandatory,
            Comment = comment,
            TaxAmount = taxAmount,
        }, []);
    }

    public async Task<CreateOperationResult> CreateTransferAsync(
        int userId, CreateTransferRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
            list.Add(message);
        }

        var today = months.Today;

        var walletId = ValidateWalletId(request.WalletId, "walletId", "Source wallet", Fail);
        var toWalletId = ValidateWalletId(request.ToWalletId, "toWalletId", "Destination wallet", Fail);
        if (walletId is not null && walletId == toWalletId)
            Fail("toWalletId", "A transfer needs two different wallets.");
        var title = ValidateTitle(request.Title, Fail);
        var amount = ValidateAmount(request.Amount, Fail);
        var date = ValidateDate(request.Date, today, today, Fail);
        var comment = ValidateComment(request.Comment, Fail);

        if (errors.Count > 0)
            return CreateOperationResult.Invalid(ToArrays(errors));

        var currencies = await operations.GetWalletCurrenciesAsync(userId, [walletId!.Value, toWalletId!.Value], ct);
        if (currencies.Count != 2)
            return CreateOperationResult.WalletNotFound();

        var fromCurrency = currencies[walletId.Value];
        var toCurrency = currencies[toWalletId.Value];

        decimal? toAmount = null;
        decimal? exchangeRate = null;
        DateOnly? rateDate = null;
        
        if (fromCurrency != toCurrency)
        {
            var converted = await converter.ConvertAsync(amount, fromCurrency, toCurrency, date, ct);
            if (!converted.Succeeded)
            {
                if (converted.NoCommonDate)
                    Fail("toWalletId", $"{fromCurrency} and {toCurrency} have no exchange rate on the same day.");
                else
                    foreach (var code in converted.MissingCurrencies)
                    {
                        var message = $"There is no exchange rate for {code}.";
                        if (code == fromCurrency) Fail("walletId", message);
                        if (code == toCurrency) Fail("toWalletId", message);
                    }
                return CreateOperationResult.Invalid(ToArrays(errors));
            }

            var conversion = converted.Conversion!;
            if (conversion.Amount <= 0)
            {
                Fail("amount", $"This amount is too small to convert to {toCurrency}.");
                return CreateOperationResult.Invalid(ToArrays(errors));
            }
            if (conversion.Amount > MaxAmount)
            {
                Fail("amount", $"This amount is too large to convert to {toCurrency}.");
                return CreateOperationResult.Invalid(ToArrays(errors));
            }

            toAmount = conversion.Amount;
            exchangeRate = conversion.Rate;
            rateDate = conversion.RateDate;
        }

        var operation = new Operation
        {
            WalletId = walletId.Value,
            ToWalletId = toWalletId.Value,
            Type = OperationTypes.Transfer,
            Title = title!,
            Amount = amount,
            OccurredAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            Comment = comment,
            ToAmount = toAmount,
            ConversionRate = exchangeRate,
            RateDate = rateDate,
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

        if (walletIdValue is not null && !await wallets.ExistsForUserAsync(walletIdValue.Value, userId, ct))
            return GetOperationsResult.WalletNotFound();

        var list = await operations.GetForUserAsync(userId, walletIdValue, typeValue, limitValue, offsetValue, ct);
        return GetOperationsResult.Found(list.Select(ToDto).ToList());
    }

    private static bool HasValue(JsonElement? value) =>
        value is not null && value.Value.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);

    private static Dictionary<string, string[]> ToArrays(Dictionary<string, List<string>> errors) =>
        errors.ToDictionary(e => e.Key, e => e.Value.ToArray());

    private static int? ValidateWalletId(JsonElement? value, string field, string label, Action<string, string> fail)
    {
        if (!HasValue(value))
        {
            fail(field, $"{label} is required.");
            return null;
        }

        if (value!.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetInt32(out var id))
        {
            fail(field, $"{label} id must be a whole number.");
            return null;
        }

        return id;
    }

    private static string? ValidateType(JsonElement? json, string whenMissing, Action<string, string> fail)
    {
        if (!HasValue(json))
            return whenMissing;

        var allowed = string.Join(", ", OperationTypes.Creatable);
        if (json!.Value.ValueKind != JsonValueKind.String)
        {
            fail("type", $"Type must be text. Allowed types: {allowed}.");
            return null;
        }

        var value = json.Value.GetString()!;
        if (string.IsNullOrWhiteSpace(value))
            return whenMissing;

        if (string.Equals(value.Trim(), OperationTypes.Transfer, StringComparison.OrdinalIgnoreCase))
        {
            fail("type", "Transfers are created with POST /operations/transfers.");
            return null;
        }

        var type = OperationTypes.Creatable.FirstOrDefault(t => string.Equals(t, value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (type is null)
            fail("type", $"\"{value}\" is not an allowed type. Allowed types: {allowed}.");
        return type;
    }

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
        if (!HasValue(value))
        {
            fail("amount", "Amount is required.");
            return 0;
        }

        if (value!.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetDecimal(out var amount))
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

    private DateOnly ValidateDate(string? value, DateOnly today, DateOnly whenEmpty, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
            return whenEmpty;

        if (!DateOnly.TryParseExact(value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            fail("date", $"Date must be in the format {DateFormat}.");
            return today;
        }

        var firstDay = new DateOnly(today.Year, today.Month, 1);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);
        if (!months.IsCurrent(date))
            fail("date", $"Date must be in the current month ({firstDay.ToString(DateFormat, CultureInfo.InvariantCulture)} " +
                         $"to {lastDay.ToString(DateFormat, CultureInfo.InvariantCulture)}).");

        return date;
    }

    private static int? ValidateOptionalId(JsonElement? value, string field, string label, Action<string, string> fail)
    {
        if (!HasValue(value))
            return null;

        if (value!.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetInt32(out var id))
        {
            fail(field, $"{label} must be a whole number.");
            return null;
        }

        return id;
    }
    
    private async Task<(int? CategoryId, int? SubcategoryId, bool SubcategoryMandatory)> ResolveCategoryAsync(
        int? categoryId, int? subcategoryId, string? type, int userId, Action<string, string> fail, CancellationToken ct)
    {
        if (subcategoryId is not null)
        {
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

        if (type is null)
            return null;

        if (type != OperationTypes.Expense)
        {
            if (flag == true)
                fail("mandatory", "Only expenses can be mandatory.");
            return null;
        }

        return flag ?? subcategoryDefault;
    }

    private static string? ValidateComment(string? value, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var comment = value.Trim();
        if (comment.Length > Operation.MaxCommentLength)
            fail("comment", $"Comment can be at most {Operation.MaxCommentLength} characters.");
        return comment;
    }
    
    private static decimal? ValidateTaxAmount(JsonElement? value, decimal? amount, Action<string, string> fail)
    {
        if (!HasValue(value))
            return null;

        if (value!.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetDecimal(out var tax))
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
        o.CategoryId, o.SubcategoryId, o.IsMandatory, o.Comment, o.TaxAmount,
        o.ToWalletId, o.ToAmount, o.ConversionRate, o.RateDate);
}