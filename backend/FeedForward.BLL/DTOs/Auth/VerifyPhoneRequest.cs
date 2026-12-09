namespace FeedForward.BLL.DTOs.Auth;

public class VerifyPhoneRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}
