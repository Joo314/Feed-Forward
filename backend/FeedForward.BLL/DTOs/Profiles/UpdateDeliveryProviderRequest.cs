using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Profiles;

// FR-04.2: PUT /providers/me
public class UpdateDeliveryProviderRequest
{
    public VehicleType? VehicleType { get; set; }
    public bool? LocationConsent { get; set; }
}
