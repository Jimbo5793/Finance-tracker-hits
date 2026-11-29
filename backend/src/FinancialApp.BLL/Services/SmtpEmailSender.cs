using System.Net;
using System.Net.Mail;
using FinancialApp.BLL.Models;
using Microsoft.Extensions.Options;

namespace FinancialApp.BLL.Services;

public class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var o = options.Value;
        using var client = new SmtpClient(o.Host, o.Port)
        {
            EnableSsl = o.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrEmpty(o.Username))
            client.Credentials = new NetworkCredential(o.Username, o.Password);

        using var message = new MailMessage(o.From, to, subject, body);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));

        try
        {
            await client.SendMailAsync(message, timeout.Token);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new EmailSendException($"The mail server did not answer within {o.TimeoutSeconds} seconds.", ex);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            throw new EmailSendException(
                ex.InnerException is null ? ex.Message : $"{ex.Message} {ex.InnerException.Message}", ex);
        }
    }
}
