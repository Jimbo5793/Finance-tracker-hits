using System.Net;
using System.Text;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinancialApp.API.Tests;

/// <summary>
/// The rate provider adapter (T3FIN-125), one test per check. The API is replaced by a fake answer,
/// so no Docker and no key are needed. Only <see cref="RealApi_ReturnsARateForEachCurrency"/> calls the
/// real API, and only when a key is configured.
/// </summary>
public class RateProviderTests
{
    private static readonly string[] Currencies = ["EUR", "GBP", "IDR", "RUB", "USD"];
    private const string FakeKey = "test-key-0123456789abcdef";

    // --- Check 1: real API ---------------------------------------------------

    /// <summary>
    /// Runs only with a key in the configuration, e.g.
    /// <c>dotnet user-secrets set RateProvider:ApiKey &lt;key&gt; --project src/FinancialApp.API</c>
    /// or the environment variable RateProvider__ApiKey.
    /// </summary>
    [RealRateApiFact]
    public async Task RealApi_ReturnsARateForEachCurrency()
    {
        var logs = new ListLogger();
        var provider = new ExchangeRateApiProvider(
            new HttpClient(), Options.Create(RealRateApiFact.LoadOptions()), logs);

        var batch = await provider.GetLatestRatesAsync(Currencies);

        Assert.Equal("USD", batch.BaseCurrency);
        Assert.Equal(Currencies, batch.Rates.Keys.Order().ToArray());
        Assert.All(batch.Rates.Values, rate => Assert.True(rate > 0));
        Assert.Equal(1m, batch.Rates["USD"]);
        Assert.True(batch.RateDate >= DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2));
        Assert.Contains(logs.Lines, l => l.Contains("Fetched 5 exchange rates"));
    }

    [Fact]
    public async Task ValidAnswer_ReturnsOnlyTheAskedCurrencies_WithTheDate()
    {
        var provider = Provider(Answer(Rates(("EUR", "0.9136"), ("GBP", "0.7631"), ("IDR", "18323.3896"),
            ("RUB", "82.1425"), ("USD", "1"), ("JPY", "155.2"))));

        var batch = await provider.GetLatestRatesAsync(Currencies);

        Assert.Equal(new DateOnly(2026, 11, 29), batch.RateDate);
        Assert.Equal(Currencies, batch.Rates.Keys.Order().ToArray());
        Assert.Equal(18323.3896m, batch.Rates["IDR"]);
        Assert.Equal(1m, batch.Rates["USD"]);
    }

    // --- Check 2: answer without RUB -------------------------------------------

    [Fact]
    public async Task AnswerWithoutRub_RefusesTheBatch_NamingRub()
    {
        var provider = Provider(Answer(Rates(("EUR", "0.9"), ("GBP", "0.8"), ("IDR", "18000"), ("USD", "1"))));

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal("There is no rate for RUB.", Assert.Single(ex.Problems));
        Assert.Contains("RUB", ex.Message);
    }

    [Fact]
    public async Task SeveralMissing_AreAllNamed()
    {
        var provider = Provider(Answer(Rates(("EUR", "0.9"), ("USD", "1"))));

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal(new[] { "There is no rate for GBP.", "There is no rate for IDR.", "There is no rate for RUB." }, ex.Problems);
    }

    // --- Check 3: rate 0 and rate "abc" ------------------------------------------

    [Theory]
    [InlineData("0", "The rate for RUB must be above 0: 0.")]
    [InlineData("0.0", "The rate for RUB must be above 0: 0.0.")]
    [InlineData("-82.1", "The rate for RUB must be above 0: -82.1.")]
    [InlineData("0.000000001", "The rate for RUB must be above 0: 0.000000001.")]
    [InlineData("\"abc\"", "The rate for RUB is not a number: \"abc\".")]
    [InlineData("\"82.14\"", "The rate for RUB is not a number: \"82.14\".")]
    [InlineData("null", "The rate for RUB is not a number: null.")]
    [InlineData("true", "The rate for RUB is not a number: true.")]
    [InlineData("12345678901", "The rate for RUB is too large: 12345678901.")]
    [InlineData("1e40", "The rate for RUB is too large: 1e40.")]
    public async Task BadRate_RefusesTheBatch(string rubRate, string problem)
    {
        var provider = Provider(Answer(Rates(("EUR", "0.9"), ("GBP", "0.8"), ("IDR", "18000"), ("RUB", rubRate), ("USD", "1"))));

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal(problem, Assert.Single(ex.Problems));
    }

    [Fact]
    public async Task ZeroAndAbcInTheSameAnswer_AreBothNamed()
    {
        var provider = Provider(Answer(Rates(("EUR", "0"), ("GBP", "\"abc\""), ("IDR", "18000"), ("RUB", "82"), ("USD", "1"))));

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal(new[] { "The rate for EUR must be above 0: 0.", "The rate for GBP is not a number: \"abc\"." }, ex.Problems);
    }

    [Fact]
    public async Task RateWithMoreThan8Decimals_IsRoundedTo8()
    {
        var provider = Provider(Answer(Rates(("EUR", "0.913612345678"), ("GBP", "0.8"), ("IDR", "18000"), ("RUB", "82"), ("USD", "1"))));

        var batch = await provider.GetLatestRatesAsync(Currencies);

        Assert.Equal(0.91361235m, batch.Rates["EUR"]);
    }

    // --- Check 4: the key is only in the configuration -----------------------------

    [Fact]
    public async Task Key_IsSentInTheHeader_NotTheUrl_AndNeverLogged()
    {
        HttpRequestMessage? sent = null;
        var logs = new ListLogger();
        var provider = Provider(Answer(Rates(("EUR", "0.9"), ("GBP", "0.8"), ("IDR", "18000"), ("RUB", "82"), ("USD", "1"))),
            logs, onRequest: r => sent = r);

        await provider.GetLatestRatesAsync(Currencies);

        Assert.NotNull(sent);
        Assert.Equal("https://rates.test/v6/latest/USD", sent.RequestUri!.ToString());
        Assert.Equal("Bearer", sent.Headers.Authorization!.Scheme);
        Assert.Equal(FakeKey, sent.Headers.Authorization.Parameter);
        Assert.NotEmpty(logs.Lines);
        Assert.DoesNotContain(logs.Lines, l => l.Contains(FakeKey));
    }

    [Fact]
    public async Task KeyRefusedByTheApi_ErrorAndLogsDoNotContainTheKey()
    {
        var logs = new ListLogger();
        var provider = Provider(
            Respond(HttpStatusCode.Forbidden, """{ "result": "error", "error-type": "invalid-key" }"""), logs);

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal("The rate provider answered with an error: invalid-key.", Assert.Single(ex.Problems));
        Assert.DoesNotContain(FakeKey, ex.Message);
        Assert.DoesNotContain(logs.Lines, l => l.Contains(FakeKey));
    }

    [Fact]
    public async Task NoKeyInTheConfiguration_IsRefused_WithoutCallingTheApi()
    {
        var called = false;
        var provider = Provider(Answer(Rates(("USD", "1"))), apiKey: "", onRequest: _ => called = true);

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal("RateProvider:ApiKey is not set in the configuration.", Assert.Single(ex.Problems));
        Assert.False(called);
    }

    [Fact]
    public void Defaults_HaveNoKey_AndA10SecondTimeout()
    {
        var o = new RateProviderOptions();

        Assert.Equal("", o.ApiKey);
        Assert.Equal(10, o.TimeoutSeconds);
    }

    [Fact]
    public void AppSettings_HaveNoKey()
    {
        var settings = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        Assert.Equal("https://v6.exchangerate-api.com/v6/", settings["RateProvider:BaseUrl"]);
        Assert.Equal("10", settings["RateProvider:TimeoutSeconds"]);
        Assert.Null(settings["RateProvider:ApiKey"]);
    }

    // --- Check 5: API slower than the timeout ----------------------------------------

    [Fact]
    public async Task SlowApi_StopsWithATimeoutError()
    {
        var provider = Provider(async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return Respond(HttpStatusCode.OK, Answer(Rates(("USD", "1"))));
        }, timeoutSeconds: 1);

        var started = DateTime.UtcNow;
        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal("Timeout: the rate provider did not answer within 1 seconds.", Assert.Single(ex.Problems));
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task SlowApi_WithTheDefault10Seconds_StopsAfter10Seconds()
    {
        var provider = Provider(async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(11), ct);
            return Respond(HttpStatusCode.OK, Answer(Rates(("USD", "1"))));
        }, timeoutSeconds: new RateProviderOptions().TimeoutSeconds);

        var started = DateTime.UtcNow;
        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));
        var waited = DateTime.UtcNow - started;

        Assert.StartsWith("Timeout:", Assert.Single(ex.Problems));
        Assert.InRange(waited.TotalSeconds, 9.5, 10.9);
    }

    [Fact]
    public async Task CallerCancelling_IsNotReportedAsATimeout()
    {
        var provider = Provider(async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return Respond(HttpStatusCode.OK, "{}");
        });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetLatestRatesAsync(Currencies, cts.Token));
    }

    // --- Other broken answers ---------------------------------------------------------

    [Theory]
    [InlineData("not json", "The rate provider's answer is not JSON (HTTP 200).")]
    [InlineData("[]", "The rate provider's answer is not a JSON object.")]
    [InlineData("""{ "result": "success", "base_code": "EUR", "time_last_update_unix": 1795910401, "conversion_rates": {} }""",
        "The rate provider sent rates for base EUR instead of USD.")]
    [InlineData("""{ "result": "success", "base_code": "USD", "conversion_rates": {} }""",
        "The rate provider's answer has no valid time_last_update_unix.")]
    [InlineData("""{ "result": "success", "base_code": "USD", "time_last_update_unix": 1795910401 }""",
        "The rate provider's answer has no conversion_rates.")]
    [InlineData("""{ "base_code": "USD" }""", "The rate provider's answer does not say \"result\": \"success\".")]
    public async Task BrokenAnswer_IsRefused(string body, string problem)
    {
        var provider = Provider(body);

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal(problem, Assert.Single(ex.Problems));
    }

    [Fact]
    public async Task ServerError_IsRefused()
    {
        var provider = Provider(Respond(HttpStatusCode.BadGateway, "{}"));

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal("The rate provider answered with HTTP 502.", Assert.Single(ex.Problems));
    }

    [Fact]
    public async Task Unreachable_IsRefused()
    {
        var provider = Provider(_ => throw new HttpRequestException("Connection refused (rates.test:443)"));

        var ex = await Assert.ThrowsAsync<RateProviderException>(() => provider.GetLatestRatesAsync(Currencies));

        Assert.Equal("Could not reach the rate provider: Connection refused (rates.test:443)", Assert.Single(ex.Problems));
    }

    // --- Helpers -------------------------------------------------------------------------

    private static string Rates(params (string Code, string Json)[] rates) =>
        "{ " + string.Join(", ", rates.Select(r => $"\"{r.Code}\": {r.Json}")) + " }";

    /// <summary>Same shape as the real answer from exchangerate-api.com (29 Nov 2026).</summary>
    private static string Answer(string conversionRates) => $$"""
        {
          "result": "success",
          "time_last_update_unix": 1795910401,
          "time_last_update_utc": "Sun, 29 Nov 2026 00:00:01 +0000",
          "base_code": "USD",
          "conversion_rates": {{conversionRates}}
        }
        """;

    private static HttpResponseMessage Respond(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static ExchangeRateApiProvider Provider(string body, ListLogger? logs = null,
        string apiKey = FakeKey, Action<HttpRequestMessage>? onRequest = null) =>
        Provider(Respond(HttpStatusCode.OK, body), logs, apiKey, onRequest);

    private static ExchangeRateApiProvider Provider(HttpResponseMessage response, ListLogger? logs = null,
        string apiKey = FakeKey, Action<HttpRequestMessage>? onRequest = null) =>
        Provider(_ => Task.FromResult(response), logs: logs, apiKey: apiKey, onRequest: onRequest);

    private static ExchangeRateApiProvider Provider(Func<CancellationToken, Task<HttpResponseMessage>> respond,
        int timeoutSeconds = 10, ListLogger? logs = null, string apiKey = FakeKey,
        Action<HttpRequestMessage>? onRequest = null)
    {
        var options = new RateProviderOptions
        {
            BaseUrl = "https://rates.test/v6",
            ApiKey = apiKey,
            TimeoutSeconds = timeoutSeconds,
        };
        var handler = new FakeHandler((request, ct) =>
        {
            onRequest?.Invoke(request);
            return respond(ct);
        });
        return new ExchangeRateApiProvider(new HttpClient(handler), Options.Create(options), logs ?? new ListLogger());
    }

    private class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            respond(request, ct);
    }

    /// <summary>Keeps every log line, so the tests can check what was written.</summary>
    private class ListLogger : ILogger<ExchangeRateApiProvider>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception) + (exception is null ? "" : " " + exception));
    }
}

/// <summary>Skipped unless RateProvider:ApiKey is set (user secrets of the API project or environment).</summary>
public sealed class RealRateApiFact : FactAttribute
{
    public RealRateApiFact()
    {
        if (string.IsNullOrWhiteSpace(LoadOptions().ApiKey))
            Skip = "Set RateProvider:ApiKey (user secrets or RateProvider__ApiKey) to call the real rate API.";
    }

    public static RateProviderOptions LoadOptions()
    {
        var options = new RateProviderOptions();
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build()
            .GetSection(RateProviderOptions.Section)
            .Bind(options);
        return options;
    }
}

/// <summary>The adapter is registered in the real app and gets its settings from the configuration.</summary>
[Collection(ApiCollection.Name)]
public class RateProviderRegistrationTests(ApiFactory api)
{
    [Fact]
    public void App_ResolvesTheAdapter_WithSettingsFromAppSettings()
    {
        using var scope = api.Services.CreateScope();

        Assert.IsType<ExchangeRateApiProvider>(scope.ServiceProvider.GetRequiredService<IRateProvider>());
        var options = scope.ServiceProvider.GetRequiredService<IOptions<RateProviderOptions>>().Value;
        Assert.Equal("https://v6.exchangerate-api.com/v6/", options.BaseUrl);
        Assert.Equal("USD", options.BaseCurrency);
        Assert.Equal(10, options.TimeoutSeconds);
    }
}
