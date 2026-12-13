using System.Text.Json;

namespace FinancialApp.BLL.Models;

public record CreateRecurringOperationRequest(
    JsonElement? WalletId,
    JsonElement? Type,
    string? Title,
    JsonElement? Amount,
    JsonElement? Day,
    JsonElement? CategoryId = null,
    JsonElement? SubcategoryId = null,
    JsonElement? Mandatory = null,
    string? Comment = null,
    string? StartsOn = null,
    string? EndsOn = null,
    JsonElement? MaxRuns = null,
    JsonElement? CountInPlan = null,
    JsonElement? Active = null);

public record SetRecurringActiveRequest(JsonElement? Active);

public record RecurringOperationDto(
    int Id,
    int WalletId,
    string Type,
    string Title,
    decimal Amount,
    int? CategoryId,
    int? SubcategoryId,
    bool? Mandatory,
    string? Comment,
    int Day,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    int? MaxRuns,
    bool CountInPlan,
    bool Active,
    DateOnly? NextRunOn,
    DateOnly? LastRunOn,
    int RunsDone);