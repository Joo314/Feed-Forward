namespace FeedForward.BLL.DTOs.Settings;

// Secret code an Admin sends to register (FR-01.1). Only in User Secrets: "AdminRegistration:Code".
public class AdminRegistrationSettings
{
    public string Code { get; set; } = string.Empty;
}
