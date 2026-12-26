namespace FeedForward.DAL.External.Ai;

// The Python AI service (ai_service/). AI_BASE_URL and AI_API_KEY in User Secrets / environment; the key is the
// service's FEEDFORWARD_API_KEY. Without them every AI part uses its fallback (BR-19).
public class AiSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 3;
    public int ProofTimeoutSeconds { get; set; } = 5;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(ApiKey);
}
