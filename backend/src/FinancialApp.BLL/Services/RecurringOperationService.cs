using System.Globalization;
using System.Text.Json;
using FinancialApp.BLL.Models;
using FinancialApp.DAL.Repositories;
using FinancialApp.DB.Entities;

namespace FinancialApp.BLL.Services;

public class RecurringOperationService(
    IRecurringOperationRepository recurring,
    IWalletRepository wallets,
    ICategoryRepository categories,
    IMonthRule months) : IRecurringOperationService
{
    public const int MaxRunsLimit = 1000;
    public const int MaxYearsAhead = 20;
    public const string NotFoundMessage = "Recurring operation not found.";

    public async Task<ServiceResult<RecurringOperationDto>> CreateAsync(
        int userId, CreateRecurringOperationRequest request, CancellationToken ct = default)
    {
        var errors = new FieldErrors();
        var today = months.Today;

        var walletId = OperationService.ValidateWalletId(request.WalletId, "walletId", "Wallet", errors.Add);
        var type = ValidateType(request.Type, errors);
        var title = OperationService.ValidateTitle(request.Title, errors.Add);
        var amount = OperationService.ValidateAmount(request.Amount, errors.Add);
        var day = ValidateDay(request.Day, errors);
        var categoryId = OperationService.ValidateOptionalId(request.CategoryId, "categoryId", "Category id", errors.Add);
        var subcategoryId = OperationService.ValidateOptionalId(request.SubcategoryId, "subcategoryId", "Subcategory id", errors.Add);
        var comment = OperationService.ValidateComment(request.Comment, errors.Add);
        var startsOn = ValidateStartDate(request.StartsOn, today, errors);
        var endsOn = ValidateEndDate(request.EndsOn, startsOn, today, errors);
        var maxRuns = ValidateMaxRuns(request.MaxRuns, errors);
        if (endsOn is not null && maxRuns is not null)
            errors.Add("maxRuns", "Send either endsOn or maxRuns, not both.");
        var countInPlan = ValidateFlag(request.CountInPlan, "countInPlan", "Count in plan", true, errors);
        var active = ValidateFlag(request.Active, "active", "Active", true, errors);

        var subcategoryMandatory = false;
        if (!errors.Has("categoryId") && !errors.Has("subcategoryId"))
            (categoryId, subcategoryId, subcategoryMandatory) = await OperationService.ResolveCategoryAsync(
                categories, categoryId, subcategoryId, type, userId, errors.Add, ct);

        var mandatory = OperationService.ValidateMandatory(request.Mandatory, type, subcategoryMandatory, errors.Add);

        if (errors.Any)
            return ServiceResult<RecurringOperationDto>.Invalid(errors.ToDictionary());

        if (!await wallets.ExistsForUserAsync(walletId!.Value, userId, ct))
            return ServiceResult<RecurringOperationDto>.NotFound("Wallet not found.");

        var schedule = new RecurringOperation
        {
            UserId = userId,
            WalletId = walletId.Value,
            Type = type!,
            Title = title!,
            Amount = amount,
            CategoryId = categoryId,
            SubcategoryId = subcategoryId,
            IsMandatory = mandatory,
            Comment = comment,
            DayOfMonth = day!.Value,
            StartsOn = startsOn,
            EndsOn = endsOn,
            MaxRuns = maxRuns,
            CountInPlan = countInPlan,
            IsActive = active,
        };
        await recurring.CreateWithAuditAsync(schedule, ct);

        return ServiceResult<RecurringOperationDto>.Ok(ToDto(schedule, today));
    }

    public async Task<IReadOnlyList<RecurringOperationDto>> GetAllAsync(int userId, CancellationToken ct = default)
    {
        var today = months.Today;
        var list = await recurring.ListForUserAsync(userId, ct);
        return list.Select(r => ToDto(r, today)).ToList();
    }

    public async Task<ServiceResult<RecurringOperationDto>> SetActiveAsync(
        int userId, int id, SetRecurringActiveRequest request, CancellationToken ct = default)
    {
        var errors = new FieldErrors();
        if (!OperationService.HasValue(request.Active))
            errors.Add("active", "Active is required.");
        else
        {
            var kind = request.Active!.Value.ValueKind;
            if (kind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add("active", "Active must be true or false.");
        }
        if (errors.Any)
            return ServiceResult<RecurringOperationDto>.Invalid(errors.ToDictionary());

        var row = await recurring.SetActiveWithAuditAsync(id, userId, request.Active!.Value.GetBoolean(), ct);
        return row is null
            ? ServiceResult<RecurringOperationDto>.NotFound(NotFoundMessage)
            : ServiceResult<RecurringOperationDto>.Ok(ToDto(row, months.Today));
    }

    public Task<bool> DeleteAsync(int userId, int id, CancellationToken ct = default) =>
        recurring.DeleteWithAuditAsync(id, userId, ct);

    private static string? ValidateType(JsonElement? json, FieldErrors errors)
    {
        var allowed = string.Join(", ", OperationTypes.Creatable);
        if (!OperationService.HasValue(json))
            return OperationTypes.Expense;

        if (json!.Value.ValueKind != JsonValueKind.String)
        {
            errors.Add("type", $"Type must be text. Allowed types: {allowed}.");
            return null;
        }

        var value = json.Value.GetString()!;
        if (string.IsNullOrWhiteSpace(value))
            return OperationTypes.Expense;

        var type = OperationTypes.Creatable.FirstOrDefault(t =>
            string.Equals(t, value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (type is null)
            errors.Add("type", $"\"{value}\" is not an allowed type. Allowed types: {allowed}.");
        return type;
    }

    private static int? ValidateDay(JsonElement? value, FieldErrors errors)
    {
        if (!OperationService.HasValue(value))
        {
            errors.Add("day", "Day is required.");
            return null;
        }

        if (value!.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetInt32(out var day)
            || day is < RecurringSchedule.MinDay or > RecurringSchedule.MaxDay)
        {
            errors.Add("day", $"Day must be a whole number from {RecurringSchedule.MinDay} to {RecurringSchedule.MaxDay}.");
            return null;
        }

        return day;
    }

    private static DateOnly ValidateStartDate(string? value, DateOnly today, FieldErrors errors)
    {
        if (string.IsNullOrWhiteSpace(value))
            return today;

        if (!TryParseDate(value, out var date))
        {
            errors.Add("startsOn", $"Start date must be in the format {OperationService.DateFormat}.");
            return today;
        }

        if (date < today)
            errors.Add("startsOn", "Start date cannot be in the past.");
        else if (date > today.AddYears(MaxYearsAhead))
            errors.Add("startsOn", $"Start date can be at most {MaxYearsAhead} years ahead.");
        return date;
    }

    private static DateOnly? ValidateEndDate(string? value, DateOnly startsOn, DateOnly today, FieldErrors errors)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (!TryParseDate(value, out var date))
        {
            errors.Add("endsOn", $"End date must be in the format {OperationService.DateFormat}.");
            return null;
        }

        if (date < startsOn)
            errors.Add("endsOn", "End date cannot be before the start date.");
        else if (date > today.AddYears(MaxYearsAhead))
            errors.Add("endsOn", $"End date can be at most {MaxYearsAhead} years ahead.");
        return date;
    }

    private static int? ValidateMaxRuns(JsonElement? value, FieldErrors errors)
    {
        if (!OperationService.HasValue(value))
            return null;

        if (value!.Value.ValueKind != JsonValueKind.Number || !value.Value.TryGetInt32(out var runs)
            || runs is < 1 or > MaxRunsLimit)
        {
            errors.Add("maxRuns", $"Number of runs must be a whole number from 1 to {MaxRunsLimit}.");
            return null;
        }

        return runs;
    }

    private static bool ValidateFlag(JsonElement? value, string field, string label, bool whenMissing, FieldErrors errors)
    {
        if (!OperationService.HasValue(value))
            return whenMissing;

        if (value!.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return value.Value.GetBoolean();

        errors.Add(field, $"{label} must be true or false.");
        return whenMissing;
    }

    private static bool TryParseDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value.Trim(), OperationService.DateFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date);

    private static RecurringOperationDto ToDto(RecurringOperation r, DateOnly today)
    {
        var madeAllRuns = r.MaxRuns is { } maxRuns && r.RunsDone >= maxRuns;
        return new RecurringOperationDto(
            r.Id, r.WalletId, r.Type, r.Title, r.Amount, r.CategoryId, r.SubcategoryId, r.IsMandatory, r.Comment,
            r.DayOfMonth, r.StartsOn, r.EndsOn, r.MaxRuns, r.CountInPlan, r.IsActive,
            r.IsActive && !madeAllRuns
                ? RecurringSchedule.NextRunOn(r.StartsOn, r.DayOfMonth, r.EndsOn, r.LastRunOn, today)
                : null,
            r.LastRunOn, r.RunsDone);
    }
}