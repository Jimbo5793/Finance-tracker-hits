using System.Text.Json;

namespace FinancialApp.BLL.Models;

/// <summary>A planned amount: a number with at most 2 decimals, 0 or more. null or missing means "not set".</summary>
public record PlanAmountRequest(JsonElement? Amount);

public record PlanItemRequest(JsonElement? CategoryId, JsonElement? Amount);

/// <summary>
/// The whole plan of a month, sent when the user finishes it. A list that is sent replaces that part of the plan;
/// a list that is not sent leaves it as it is. A savings target that is not sent (or null) stays as it is.
/// </summary>
public record SavePlanRequest(
    IReadOnlyList<PlanItemRequest>? Limits,
    IReadOnlyList<PlanItemRequest>? ExpectedIncome = null,
    JsonElement? SavingsTarget = null);
