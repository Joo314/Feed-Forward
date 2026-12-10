namespace FeedForward.BLL.DTOs.Devices;

// POST /devices: the FCM registration token of this device (FR-20.3).
public class RegisterDeviceRequest
{
    public string? Token { get; set; }
}
