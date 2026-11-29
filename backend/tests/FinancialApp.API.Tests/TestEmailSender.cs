using FinancialApp.BLL.Services;

namespace FinancialApp.API.Tests;

/// <summary>Replaces the mail server in the API tests: keeps every email instead of sending it.</summary>
public class TestEmailSender : IEmailSender
{
    private readonly List<(string To, string Subject, string Body)> _sent = [];
    private readonly HashSet<string> _unreachable = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Sending to this address fails as if the mail server were down.</summary>
    public void MakeUnreachable(string address)
    {
        lock (_sent) _unreachable.Add(address);
    }

    public IReadOnlyList<(string To, string Subject, string Body)> SentTo(string address)
    {
        lock (_sent) return _sent.Where(m => string.Equals(m.To, address, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        lock (_sent)
        {
            if (_unreachable.Contains(to))
                throw new EmailSendException("Failure sending mail. Connection refused");
            _sent.Add((to, subject, body));
        }
        return Task.CompletedTask;
    }
}
