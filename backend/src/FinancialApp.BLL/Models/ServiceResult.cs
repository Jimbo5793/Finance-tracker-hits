namespace FinancialApp.BLL.Models;

public enum ResultStatus { Ok, Invalid, NotFound, Refused }

/// <summary>
/// The value, the errors per field (400), "not found" (404), or a refusal with the reason (409).
/// <see cref="Message"/> is the text for "not found" and for a refusal.
/// </summary>
public record ServiceResult<T>(
    ResultStatus Status,
    T? Value = default,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    string? Message = null)
{
    public static ServiceResult<T> Ok(T value) => new(ResultStatus.Ok, value);
    public static ServiceResult<T> Invalid(IReadOnlyDictionary<string, string[]> errors) => new(ResultStatus.Invalid, Errors: errors);
    public static ServiceResult<T> Invalid(string field, string message) => Invalid(new Dictionary<string, string[]> { [field] = [message] });
    public static ServiceResult<T> NotFound(string message) => new(ResultStatus.NotFound, Message: message);
    public static ServiceResult<T> Refused(string message) => new(ResultStatus.Refused, Message: message);
}

/// <summary>Collects error messages per field, in the shape the API returns them.</summary>
public class FieldErrors
{
    private readonly Dictionary<string, List<string>> _errors = new();

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list)) _errors[field] = list = [];
        list.Add(message);
    }

    public bool Any => _errors.Count > 0;
    public bool Has(string field) => _errors.ContainsKey(field);

    public IReadOnlyDictionary<string, string[]> ToDictionary() => _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
}
