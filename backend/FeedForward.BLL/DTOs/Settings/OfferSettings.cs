namespace FeedForward.BLL.DTOs.Settings;

// BR-06 offer model (owner decisions 2026-12-09): the first wave sees the order alone for FirstWaveMinutes,
// then every eligible provider sees it. A provider with fewer than NewProviderMaxDeliveries completed deliveries is "new".
public class OfferSettings
{
    public int FirstWaveMinutes { get; set; } = 3;
    public int FirstWaveSize { get; set; } = 5;
    public int NewProviderMaxDeliveries { get; set; } = 5;
}
