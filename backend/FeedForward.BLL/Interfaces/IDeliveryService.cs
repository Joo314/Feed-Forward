using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Proofs;

namespace FeedForward.BLL.Interfaces;

public interface IDeliveryService
{
    Task<ServiceResult<List<OfferedOrderResponse>>> GetOffersAsync(int userId);
    Task<ServiceResult<DeliveryResponse>> AcceptAsync(int userId, int orderId, AcceptOrderRequest request);
    Task<ServiceResult<DeliveryResponse>> PickUpAsync(int userId, int deliveryId);
    Task<ServiceResult<CaptureTokenResponse>> IssueCaptureTokenAsync(int userId, int deliveryId);
    Task<ServiceResult<ProofResponse>> UploadProofAsync(int userId, int deliveryId, UploadProofRequest request, FileUpload? photo);
    Task<ServiceResult<PagedResult<DeliveryResponse>>> ListMineAsync(int userId, ListDeliveriesRequest request);
}
