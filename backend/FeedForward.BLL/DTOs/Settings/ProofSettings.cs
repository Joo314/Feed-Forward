namespace FeedForward.BLL.DTOs.Settings;

// BR-11 / BR-14: capture token 10 min, one use (owner decision 2026-12-09); up to 3 photo attempts; JPEG/PNG <= 10 MB.
public class ProofSettings
{
    public int CaptureTokenMinutes { get; set; } = 10;
    public int MaxAttempts { get; set; } = 3;
    public long MaxPhotoBytes { get; set; } = 10 * 1024 * 1024;
    public int TemporaryUrlMinutes { get; set; } = 10;

    // False (owner decision 2026-12-26): the photo check only gives its opinion; the administrator approves every photo
    // before the provider is paid. Turn it on only after the real-box photo test passes (ai_service/data_protocol).
    public bool AutoAccept { get; set; }
}
