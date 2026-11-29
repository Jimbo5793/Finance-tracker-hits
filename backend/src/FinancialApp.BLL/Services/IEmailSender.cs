namespace FinancialApp.BLL.Services;

public interface IEmailSender
{
    /// <summary>Sends a plain-text email. Throws <see cref="EmailSendException"/> when it could not be sent.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
}

/// <summary>The mail server could not be reached or refused the email. The message never contains the email body.</summary>
public class EmailSendException(string message, Exception? inner = null) : Exception(message, inner);
