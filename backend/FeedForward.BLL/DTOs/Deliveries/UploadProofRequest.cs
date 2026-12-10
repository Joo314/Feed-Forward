namespace FeedForward.BLL.DTOs.Deliveries;

// POST /deliveries/{id}/proof (multipart): "captureToken" + the file in "photo".
public class UploadProofRequest
{
    public string? CaptureToken { get; set; }
}
