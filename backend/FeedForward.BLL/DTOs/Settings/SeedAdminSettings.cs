namespace FeedForward.BLL.DTOs.Settings;

// First administrator created by the seed (S2). Only in User Secrets: "SeedAdmin:*". Nothing is seeded when Email is empty.
public class SeedAdminSettings
{
    public string Name { get; set; } = "Feed Forward Admin";
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
