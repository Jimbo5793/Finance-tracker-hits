using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FinancialApp.BLL.Models;
using FinancialApp.BLL.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FinancialApp.API.Tests;

/// <summary>
/// T3FIN-137 checks 1 and 2 with a real mail server: Mailpit (the same mail catcher as in docker-compose)
/// in a throwaway container. The app uses the real <see cref="SmtpEmailSender"/> here.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class MailpitTests(ApiFactory api) : IAsyncLifetime
{
    private const string Image = "axllent/mailpit:v1.27";
    private readonly IContainer _mailpit = NewMailpit();

    public Task InitializeAsync() => _mailpit.StartAsync();

    public Task DisposeAsync() => _mailpit.DisposeAsync().AsTask();

    [Fact]
    public async Task Signup_MailpitHasOneEmail_WithA6DigitCode_AndThe10MinutesText()
    {
        var email = $"{Guid.NewGuid():N}@mailpit.test";
        await using var app = AppWithSmtp(_mailpit.Hostname, _mailpit.GetMappedPublicPort(1025));

        var response = await app.CreateClient().PostAsync("/auth/signup", Json(email));

        Assert.True(response.StatusCode == HttpStatusCode.Accepted, $"{response.StatusCode}: " +
            string.Join(" | ", api.Logs.Lines.Where(l => l.Contains("Could not send the verification email"))));
        var messages = await MessagesToAsync(email);
        var message = Assert.Single(messages);
        Assert.Equal(SignupService.EmailSubject, message.Subject);
        Assert.Equal("no-reply@finance-tracker.local", message.From.Address);

        var text = await MessageTextAsync(message.ID);
        Assert.Matches(CodeLine(), text);
        Assert.Contains("10 minutes", text);
        Assert.NotNull(await api.QueryDbAsync(db => db.PendingSignups.SingleOrDefaultAsync(p => p.Email == email)));
    }

    [Fact]
    public async Task MailpitStopped_Signup_Returns503_AndNoPendingSignup()
    {
        var email = $"{Guid.NewGuid():N}@mailpit.test";
        var port = _mailpit.GetMappedPublicPort(1025);
        await using var app = AppWithSmtp(_mailpit.Hostname, port);
        await _mailpit.StopAsync();

        var response = await app.CreateClient().PostAsync("/auth/signup", Json(email));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Could not send the email. Try again.", await response.Content.ReadAsStringAsync());
        Assert.Null(await api.QueryDbAsync(db => db.PendingSignups.SingleOrDefaultAsync(p => p.Email == email)));
    }

    [Fact]
    public async Task SmtpSender_NoServerOnThePort_FailsWithEmailSendException()
    {
        var sender = Sender("127.0.0.1", FreePort(), timeoutSeconds: 10);

        var ex = await Assert.ThrowsAsync<EmailSendException>(() => sender.SendAsync("a@b.test", "Hi", "Body"));

        Assert.StartsWith("Failure sending mail.", ex.Message);
    }

    [Fact]
    public async Task SmtpSender_ServerThatNeverAnswers_StopsAfterTheTimeout()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var port = ((IPEndPoint)silent.LocalEndpoint).Port;
        var sender = Sender("127.0.0.1", port, timeoutSeconds: 1);

        var started = DateTime.UtcNow;
        var ex = await Assert.ThrowsAsync<EmailSendException>(() => sender.SendAsync("a@b.test", "Hi", "Body"));

        Assert.Equal("The mail server did not answer within 1 seconds.", ex.Message);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(5));
    }

    // --- Helpers -------------------------------------------------------------------------------

    [GeneratedRegex(@"verification code for Finance Tracker is: [0-9]{6}\b")]
    private static partial Regex CodeLine();

    private static IContainer NewMailpit() => new ContainerBuilder(Image)
        .WithPortBinding(1025, true)
        .WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/livez")))
        .Build();

    /// <summary>The app with the real SMTP sender, pointed at the given mail server.</summary>
    private WebApplicationFactory<Program> AppWithSmtp(string host, int port) => api.WithWebHostBuilder(b =>
    {
        b.UseSetting("Smtp:Host", host);
        b.UseSetting("Smtp:Port", port.ToString());
        b.ConfigureTestServices(s => s.AddScoped<IEmailSender, SmtpEmailSender>());
    });

    private static SmtpEmailSender Sender(string host, int port, int timeoutSeconds) =>
        new(Options.Create(new SmtpOptions { Host = host, Port = port, TimeoutSeconds = timeoutSeconds }));

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static StringContent Json(string email) =>
        new($$"""{ "email": "{{email}}", "username": "u{{Guid.NewGuid().ToString("N")[..20]}}", "password": "correct horse 1" }""",
            Encoding.UTF8, "application/json");

    private HttpClient MailpitApi() =>
        new() { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}/") };

    private async Task<List<MailpitMessage>> MessagesToAsync(string address)
    {
        using var http = MailpitApi();
        var list = await http.GetFromJsonAsync<MailpitList>("api/v1/messages");
        return list!.Messages.Where(m => m.To.Any(t => t.Address == address)).ToList();
    }

    private async Task<string> MessageTextAsync(string id)
    {
        using var http = MailpitApi();
        return (await http.GetFromJsonAsync<MailpitMessageText>($"api/v1/message/{id}"))!.Text;
    }

    private sealed record MailpitList(List<MailpitMessage> Messages);
    private sealed record MailpitMessage(string ID, MailpitAddress From, List<MailpitAddress> To, string Subject);
    private sealed record MailpitAddress(string Address);
    private sealed record MailpitMessageText(string Text);
}
