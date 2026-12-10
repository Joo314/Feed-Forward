namespace FeedForward.DAL.External.Email;

// Sends an email (OTP codes now; notifications later). Real sending: SmtpEmailSender (Gmail SMTP, free).
public interface IEmailSender
{
    Task SendAsync(string toEmail, string toName, string subject, string textBody, CancellationToken cancellationToken = default);
}
