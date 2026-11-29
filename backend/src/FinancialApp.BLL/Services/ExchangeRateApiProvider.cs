using System.Net.Http.Headers;
using System.Text.Json;
using FinancialApp.BLL.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinancialApp.BLL.Services;

/// <summary>
/// Adapter for exchangerate-api.com: GET {BaseUrl}latest/{BaseCurrency}.
/// The key is sent in the Authorization header, never in the URL, so it does not end up in
/// request logs or error messages.
/// </summary>
public class ExchangeRateApiProvider(
    HttpClient http,
    IOptions<RateProviderOptions> options,
    ILogger<ExchangeRateApiProvider> logger) : IRateProvider
{
    /// <summary>Largest value that fits the numeric(18,8) column.</summary>
    private const decimal MaxRate = 9_999_999_999.99999999m;

    /// <summary>Longest piece of a refused value that is copied into an error message.</summary>
    private const int MaxShownValueLength = 40;

    public async Task<RateBatch> GetLatestRatesAsync(
        IReadOnlyCollection<string> currencies, CancellationToken ct = default)
    {
        try
        {
            var batch = await FetchAsync(options.Value, currencies, ct);
            logger.LogInformation("Fetched {Count} exchange rates for {Date} (base {Base}).",
                batch.Rates.Count, batch.RateDate, batch.BaseCurrency);
            return batch;
        }
        catch (RateProviderException ex)
        {
            logger.LogWarning("{Message}", ex.Message);
            throw;
        }
    }

    private async Task<RateBatch> FetchAsync(
        RateProviderOptions o, IReadOnlyCollection<string> currencies, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(o.ApiKey))
            throw new RateProviderException($"{RateProviderOptions.Section}:ApiKey is not set in the configuration.");

        var baseCurrency = o.BaseCurrency.Trim().ToUpperInvariant();
        var wanted = currencies.Select(c => c.Trim().ToUpperInvariant()).Distinct().ToList();

        var (status, body) = await SendAsync(o, baseCurrency, ct);

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            throw new RateProviderException($"The rate provider's answer is not JSON (HTTP {status}).", ex);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new RateProviderException("The rate provider's answer is not a JSON object.");

            var result = GetString(root, "result");
            if (result == "error")
                throw new RateProviderException(
                    $"The rate provider answered with an error: {GetString(root, "error-type") ?? "unknown"}.");
            if (status is < 200 or > 299)
                throw new RateProviderException($"The rate provider answered with HTTP {status}.");
            if (result != "success")
                throw new RateProviderException("The rate provider's answer does not say \"result\": \"success\".");

            var answerBase = GetString(root, "base_code");
            if (answerBase != baseCurrency)
                throw new RateProviderException(
                    $"The rate provider sent rates for base {answerBase ?? "(none)"} instead of {baseCurrency}.");

            var date = GetRateDate(root);

            if (!root.TryGetProperty("conversion_rates", out var list) || list.ValueKind != JsonValueKind.Object)
                throw new RateProviderException("The rate provider's answer has no conversion_rates.");

            var problems = new List<string>();
            var rates = new Dictionary<string, decimal>();
            foreach (var code in wanted)
            {
                var problem = ReadRate(list, code, out var rate);
                if (problem is null) rates[code] = rate;
                else problems.Add(problem);
            }

            if (problems.Count > 0)
                throw new RateProviderException(problems);

            return new RateBatch(baseCurrency, date, rates);
        }
    }

    private async Task<(int Status, string Body)> SendAsync(
        RateProviderOptions o, string baseCurrency, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));

        try
        {
            var url = new Uri(new Uri(o.BaseUrl.TrimEnd('/') + "/"), $"latest/{Uri.EscapeDataString(baseCurrency)}");
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);

            using var response = await http.SendAsync(request, timeout.Token);
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(timeout.Token));
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new RateProviderException(
                $"Timeout: the rate provider did not answer within {o.TimeoutSeconds} seconds.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new RateProviderException(
                "Could not reach the rate provider: " + ex.Message.Replace(o.ApiKey, "***"), ex);
        }
    }

    /// <summary>The day the rates are for (UTC), from time_last_update_unix.</summary>
    private static DateOnly GetRateDate(JsonElement root)
    {
        if (root.TryGetProperty("time_last_update_unix", out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var seconds)
            && seconds is >= 0 and <= 253_402_300_799)
            return DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime);

        throw new RateProviderException("The rate provider's answer has no valid time_last_update_unix.");
    }

    /// <summary>Null if the rate is usable, otherwise why it is refused.</summary>
    private static string? ReadRate(JsonElement list, string code, out decimal rate)
    {
        rate = 0;
        if (!list.TryGetProperty(code, out var value))
            return $"There is no rate for {code}.";

        if (value.ValueKind != JsonValueKind.Number)
            return $"The rate for {code} is not a number: {Shorten(value.GetRawText())}.";
        if (!value.TryGetDecimal(out var raw))
            return $"The rate for {code} is too large: {Shorten(value.GetRawText())}.";

        // The column keeps 8 decimals; a rate that rounds to 0 there is as unusable as 0 itself.
        rate = decimal.Round(raw, 8, MidpointRounding.AwayFromZero);
        if (rate <= 0)
            return $"The rate for {code} must be above 0: {Shorten(value.GetRawText())}.";
        if (rate > MaxRate)
            return $"The rate for {code} is too large: {Shorten(value.GetRawText())}.";

        return null;
    }

    private static string? GetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Shorten(string text) =>
        text.Length <= MaxShownValueLength ? text : text[..MaxShownValueLength] + "...";
}
