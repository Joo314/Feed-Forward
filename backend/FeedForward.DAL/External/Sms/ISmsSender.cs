namespace FeedForward.DAL.External.Sms;

// Sends an SMS. Development: LogSmsSender writes it to the log only (cost rule: no paid SMS).
public interface ISmsSender
{
    Task SendAsync(string phone, string message);
}
