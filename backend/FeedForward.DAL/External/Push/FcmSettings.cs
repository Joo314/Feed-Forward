namespace FeedForward.DAL.External.Push;

// Firebase Cloud Messaging (free). CredentialsPath = the service-account JSON file, kept outside git (User Secrets "Fcm:CredentialsPath").
public class FcmSettings
{
    public string CredentialsPath { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(CredentialsPath) && File.Exists(CredentialsPath);
}
