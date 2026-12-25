using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Storage;
using FeedForward.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// BR-14, FR-13, FR-17.2, FR-27.2. Hidden attempts are seen by the admin only; the donor sees a photo only when it is
// Accepted or ApprovedByAdmin, through a temporary URL.
public class ProofReviewService : IProofReviewService
{
    private readonly IHandoverProofRepository _proofRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IOrderService _orderService;
    private readonly IPaymentService _paymentService;
    private readonly IPayoutService _payoutService;
    private readonly INotificationService _notificationService;
    private readonly IFileStorage _fileStorage;
    private readonly ProofSettings _settings;
    private readonly ILogger<ProofReviewService> _logger;

    public ProofReviewService(
        IHandoverProofRepository proofRepository,
        IOrderRepository orderRepository,
        IOrderService orderService,
        IPaymentService paymentService,
        IPayoutService payoutService,
        INotificationService notificationService,
        IFileStorage fileStorage,
        ProofSettings settings,
        ILogger<ProofReviewService> logger)
    {
        _proofRepository = proofRepository;
        _orderRepository = orderRepository;
        _orderService = orderService;
        _paymentService = paymentService;
        _payoutService = payoutService;
        _notificationService = notificationService;
        _fileStorage = fileStorage;
        _settings = settings;
        _logger = logger;
    }

    public async Task DecideAsync(HandoverProof proof, Delivery delivery, DateTimeOffset now)
    {
        // No AI photo check yet (cycle 4): fallback = hidden, waiting for the admin; the order is Delivered.
        proof.Status = ProofStatus.NeedsReview;

        var order = delivery.Order;
        _orderService.ChangeStatus(order, OrderStatus.Delivered, now);
        delivery.Status = DeliveryStatus.Completed;
        delivery.DeliveredAt = now;
        delivery.CaptureTokenHash = null;
        delivery.CaptureTokenExpiresAt = null;

        if (order.DonorId.HasValue)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderDelivered, order.Id);
        await _notificationService.AddForAdminsAsync(NotificationType.PhotoNeedsReview, order.Id);
        if (proof.Status == ProofStatus.Accepted)
            await _payoutService.AddProviderPayoutAsync(order, delivery, now);
    }

    public async Task<PagedResult<AdminProofResponse>> ListAsync(ListProofsRequest request)
    {
        var page = await _proofRepository.GetPageAsync(request.Status, request.Page, request.PageSize);
        return PagedResult<AdminProofResponse>.From(page, request.PageSize, p => ToAdminResponse(p));
    }

    public async Task<ServiceResult<AdminProofResponse>> GetForAdminAsync(int proofId)
    {
        var proof = await _proofRepository.GetWithDeliveryAsync(proofId);
        if (proof == null)
            return ServiceResult<AdminProofResponse>.NotFound();

        var response = ToAdminResponse(proof);
        if (_fileStorage.IsConfigured)
        {
            var lifetime = TimeSpan.FromMinutes(_settings.TemporaryUrlMinutes);
            response.ImageUrl = _fileStorage.GetTemporaryUrl(proof.StoragePublicId, lifetime);
            response.ImageUrlExpiresAt = DateTimeOffset.UtcNow.Add(lifetime);
        }

        return ServiceResult<AdminProofResponse>.Success(response);
    }

    public async Task<ServiceResult<AdminProofResponse>> ReviewAsync(int adminId, int proofId, ReviewProofRequest request)
    {
        var proof = await _proofRepository.GetWithDeliveryAsync(proofId);
        if (proof == null)
            return ServiceResult<AdminProofResponse>.NotFound();
        if (proof.Status != ProofStatus.NeedsReview)
            return ServiceResult<AdminProofResponse>.Conflict(ErrorCodes.InvalidState);

        var now = DateTimeOffset.UtcNow;
        var order = (await _orderRepository.GetWithDetailsAsync(proof.Delivery.OrderId))!;
        proof.ReviewedByAdminId = adminId;
        proof.ReviewedAt = now;

        if (request.Status == ProofStatus.ApprovedByAdmin)
        {
            proof.Status = ProofStatus.ApprovedByAdmin;
            // BR-21 stage 2: the provider is paid once the photo is accepted.
            await _payoutService.AddProviderPayoutAsync(order, proof.Delivery, now);
            if (order.DonorId.HasValue)
                _notificationService.Add(order.DonorId.Value, NotificationType.OrderDelivered, order.Id);
            try
            {
                await _proofRepository.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Filtered unique index: one visible photo per delivery.
                return ServiceResult<AdminProofResponse>.Conflict(ErrorCodes.ProofAlreadyAccepted);
            }

            return ServiceResult<AdminProofResponse>.Success(ToAdminResponse(proof));
        }

        var changed = _orderService.ChangeStatus(order, OrderStatus.Failed, now);
        if (!changed.Succeeded)
            return ServiceResult<AdminProofResponse>.From(changed);

        proof.Status = ProofStatus.RejectedByAdmin;
        proof.Delivery.Status = DeliveryStatus.Failed;
        proof.Delivery.FailureReason = "Handover photo rejected by the administrator";
        // Owner decision 2026-12-16: the donor is refunded, the restaurant keeps its money, and the provider owes the
        // meals' value (it can appeal; see OverturnRejectionAsync).
        await _payoutService.AddProviderPenaltyAsync(order, proof.Delivery, now);
        if (order.DonorId.HasValue && order.TrackDelivery)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderFailed, order.Id);
        await _proofRepository.SaveChangesAsync();

        // BR-08: refund now; if the gateway is down the timer retries.
        var refund = await _paymentService.RefundOrderAsync(order.Id);
        if (!refund.Succeeded)
            _logger.LogWarning("Refund of order {OrderId} will be retried by the timer.", order.Id);

        return ServiceResult<AdminProofResponse>.Success(ToAdminResponse(proof));
    }

    // Owner decision 2026-12-16: the provider appealed and the admin found the rejected photo genuine. The photo
    // becomes approved, the provider's debt is cancelled (or given back) and it earns the delivery. The donor's refund
    // stays: the platform carries it.
    public async Task<ServiceResult<AdminProofResponse>> OverturnRejectionAsync(int adminId, int proofId)
    {
        var proof = await _proofRepository.GetWithDeliveryAsync(proofId);
        if (proof == null)
            return ServiceResult<AdminProofResponse>.NotFound();
        if (proof.Status != ProofStatus.RejectedByAdmin)
            return ServiceResult<AdminProofResponse>.Conflict(ErrorCodes.InvalidState);

        var now = DateTimeOffset.UtcNow;
        var order = (await _orderRepository.GetWithDetailsAsync(proof.Delivery.OrderId))!;
        proof.Status = ProofStatus.ApprovedByAdmin;
        proof.ReviewedByAdminId = adminId;
        proof.ReviewedAt = now;
        proof.Delivery.Status = DeliveryStatus.Completed;
        proof.Delivery.FailureReason = null;
        await _payoutService.ReverseProviderPenaltyAsync(proof.Delivery.Id, now);
        await _payoutService.AddProviderPayoutAsync(order, proof.Delivery, now);
        try
        {
            await _proofRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ServiceResult<AdminProofResponse>.Conflict(ErrorCodes.ProofAlreadyAccepted);
        }
        return ServiceResult<AdminProofResponse>.Success(ToAdminResponse(proof));
    }

    public async Task<ServiceResult<ProofImageResponse>> GetVisibleImageAsync(int userId, UserRole role, int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        var allowed = order != null && role switch
        {
            UserRole.Donor => order.DonorId == userId,
            // BR-18: the restaurant follows the meals it sent itself.
            UserRole.Restaurant => order.Source != OrderSource.DonorPurchase && order.Restaurant.UserId == userId,
            UserRole.Admin => true,
            _ => false
        };
        if (!allowed)
            return ServiceResult<ProofImageResponse>.NotFound();

        var proof = await _proofRepository.GetVisibleForOrderAsync(orderId);
        if (proof == null)
            return ServiceResult<ProofImageResponse>.NotFound();
        if (!_fileStorage.IsConfigured)
            return ServiceResult<ProofImageResponse>.Unavailable();

        var lifetime = TimeSpan.FromMinutes(_settings.TemporaryUrlMinutes);
        return ServiceResult<ProofImageResponse>.Success(new ProofImageResponse
        {
            ImageUrl = _fileStorage.GetTemporaryUrl(proof.StoragePublicId, lifetime),
            ExpiresAt = DateTimeOffset.UtcNow.Add(lifetime)
        });
    }

    private static AdminProofResponse ToAdminResponse(HandoverProof proof) => new()
    {
        Id = proof.Id,
        OrderId = proof.Delivery.OrderId,
        DeliveryId = proof.DeliveryId,
        ProviderName = proof.Delivery.Provider?.User?.Name ?? string.Empty,
        AttemptNo = proof.AttemptNo,
        Status = proof.Status,
        TakenAt = proof.TakenAt,
        ReviewedAt = proof.ReviewedAt
    };
}
