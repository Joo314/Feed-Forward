namespace FeedForward.DAL.External.Email;

// Gmail SMTP (free). Secrets only in User Secrets: Smtp:Username (the Gmail address) and Smtp:Password (a Gmail App Password).
public class SmtpSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "Feed Forward";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}
