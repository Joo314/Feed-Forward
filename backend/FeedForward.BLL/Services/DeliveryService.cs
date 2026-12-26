using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;
using FeedForward.DAL.External.Storage;
using FeedForward.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// FR-15 to FR-17.1, BR-06, BR-11. Only an approved, active provider works; a provider sees and changes only its own deliveries.
public class DeliveryService : IDeliveryService
{
    // Fingerprints sent with a photo: accepted photos of the last 30 days, at most what the AI takes (FR-27.1).
    private const int AcceptedHashDays = 30;
    private const int MaxPriorHashes = 5000;

    private readonly IDeliveryProviderRepository _providerRepository;
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IHandoverProofRepository _proofRepository;
    private readonly IOfferService _offerService;
    private readonly IOrderService _orderService;
    private readonly IProofReviewService _proofReviewService;
    private readonly IPayoutService _payoutService;
    private readonly INotificationService _notificationService;
    private readonly IAiProofClient _proofClient;
    private readonly IFileStorage _fileStorage;
    private readonly ProofSettings _settings;
    private readonly ILogger<DeliveryService> _logger;

    public DeliveryService(
        IDeliveryProviderRepository providerRepository,
        IDeliveryRepository deliveryRepository,
        IOrderRepository orderRepository,
        IHandoverProofRepository proofRepository,
        IOfferService offerService,
        IOrderService orderService,
        IProofReviewService proofReviewService,
        IPayoutService payoutService,
        INotificationService notificationService,
        IAiProofClient proofClient,
        IFileStorage fileStorage,
        ProofSettings settings,
        ILogger<DeliveryService> logger)
    {
        _providerRepository = providerRepository;
        _deliveryRepository = deliveryRepository;
        _orderRepository = orderRepository;
        _proofRepository = proofRepository;
        _offerService = offerService;
        _orderService = orderService;
        _proofReviewService = proofReviewService;
        _payoutService = payoutService;
        _notificationService = notificationService;
        _proofClient = proofClient;
        _fileStorage = fileStorage;
        _settings = settings;
        _logger = logger;
    }

    // FR-15.1: the orders offered to me now (pickup info only).
    public async Task<ServiceResult<List<OfferedOrderResponse>>> GetOffersAsync(int userId)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        if (provider == null)
            return ServiceResult<List<OfferedOrderResponse>>.NotFound();
        if (!IsWorking(provider))
            return ServiceResult<List<OfferedOrderResponse>>.Forbidden(ErrorCodes.AccountNotApproved);

        return ServiceResult<List<OfferedOrderResponse>>.Success(await _offerService.GetOffersForAsync(provider.Id, DateTimeOffset.UtcNow));
    }

    // FR-15.2 / T4, T7: first accept wins (Order.RowVersion + one active delivery per order).
    public async Task<ServiceResult<DeliveryResponse>> AcceptAsync(int userId, int orderId, AcceptOrderRequest request)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        if (provider == null)
            return ServiceResult<DeliveryResponse>.NotFound();
        if (!IsWorking(provider))
            return ServiceResult<DeliveryResponse>.Forbidden(ErrorCodes.AccountNotApproved);
        // A provider that owes the platform (failed delivery after pickup) pays it back before new orders.
        if (await _payoutService.GetProviderBalanceAsync(provider.Id) < 0)
            return ServiceResult<DeliveryResponse>.Forbidden(ErrorCodes.ProviderHasDebt);

        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null)
            return ServiceResult<DeliveryResponse>.NotFound();

        var now = DateTimeOffset.UtcNow;
        if (order.Status is OrderStatus.Assigned or OrderStatus.PickedUp or OrderStatus.Delivered)
            return ServiceResult<DeliveryResponse>.Conflict(ErrorCodes.OrderAlreadyTaken);
        if (!await _offerService.IsOfferedToAsync(order, provider.Id, now))
            return ServiceResult<DeliveryResponse>.NotFound();

        var changed = _orderService.ChangeStatus(order, OrderStatus.Assigned, now);
        if (!changed.Succeeded)
            return ServiceResult<DeliveryResponse>.From(changed);

        // The location is kept only with the provider's consent (BR-06).
        var keepLocation = provider.LocationConsent && request.Latitude.HasValue && request.Longitude.HasValue;
        var delivery = new Delivery
        {
            OrderId = order.Id,
            Order = order,
            ProviderId = provider.Id,
            Provider = provider,
            AttemptNo = order.Deliveries.Count == 0 ? 1 : order.Deliveries.Max(d => d.AttemptNo) + 1,
            Status = DeliveryStatus.Active,
            OfferLatitude = keepLocation ? request.Latitude : null,
            OfferLongitude = keepLocation ? request.Longitude : null,
            AssignedAt = now
        };
        order.Deliveries.Add(delivery);
        if (order.DonorId.HasValue && order.TrackDelivery)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderAssigned, order.Id);

        try
        {
            await _deliveryRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Another provider accepted first (RowVersion or UX_Deliveries_OrderId_Active).
            return ServiceResult<DeliveryResponse>.Conflict(ErrorCodes.OrderAlreadyTaken);
        }

        return ServiceResult<DeliveryResponse>.Success(delivery.ToResponse());
    }

    // FR-16 / T10 (owner decision 2026-12-16): the restaurant confirms it handed the order to the assigned provider.
    // This makes its held money payable; the donor then follows the provider.
    public async Task<ServiceResult<OrderResponse>> ConfirmHandoverAsync(int restaurantUserId, int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null || order.Restaurant.UserId != restaurantUserId)
            return ServiceResult<OrderResponse>.NotFound();
        var active = order.Deliveries.FirstOrDefault(d => d.Status == DeliveryStatus.Active);
        if (active == null)
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.InvalidState);
        var delivery = (await _deliveryRepository.GetWithOrderAsync(active.Id))!;

        var now = DateTimeOffset.UtcNow;
        var changed = _orderService.ChangeStatus(delivery.Order, OrderStatus.PickedUp, now);
        if (!changed.Succeeded)
            return ServiceResult<OrderResponse>.From(changed);

        delivery.PickedUpAt = now;
        // BR-21 stage 1: the restaurant's role ends at handover; its held money becomes payable now.
        await _payoutService.AddRestaurantPayoutAsync(delivery.Order, now);
        if (delivery.Order.DonorId.HasValue && delivery.Order.TrackDelivery)
            _notificationService.Add(delivery.Order.DonorId.Value, NotificationType.OrderPickedUp, delivery.OrderId);
        _notificationService.Add(delivery.Provider.UserId, NotificationType.OrderPickedUp, delivery.OrderId);
        await _deliveryRepository.SaveChangesAsync();
        return ServiceResult<OrderResponse>.Success(delivery.Order.ToResponse());
    }

    // BR-11: one-time, time-limited token for the in-app camera; a new token replaces the old one. Stored hashed.
    public async Task<ServiceResult<CaptureTokenResponse>> IssueCaptureTokenAsync(int userId, int deliveryId)
    {
        var (delivery, failure) = await LoadOwnActiveAsync(userId, deliveryId);
        if (delivery == null)
            return ServiceResult<CaptureTokenResponse>.From(failure!);
        if (delivery.Order.Status != OrderStatus.PickedUp)
            return ServiceResult<CaptureTokenResponse>.Conflict(ErrorCodes.InvalidState);
        if (await _deliveryRepository.CountPhotoAttemptsAsync(delivery.Id) >= _settings.MaxAttempts)
            return ServiceResult<CaptureTokenResponse>.Conflict(ErrorCodes.TooManyPhotoAttempts);

        var token = SecretGenerator.NewRefreshToken();
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_settings.CaptureTokenMinutes);
        delivery.CaptureTokenHash = SecretHasher.Hash(token);
        delivery.CaptureTokenExpiresAt = expiresAt;
        await _deliveryRepository.SaveChangesAsync();

        return ServiceResult<CaptureTokenResponse>.Success(new CaptureTokenResponse { CaptureToken = token, ExpiresAt = expiresAt });
    }

    // FR-17.1: every attempt is stored (AttemptNo); the photo check decides it (BR-14, through ProofReviewService).
    public async Task<ServiceResult<ProofResponse>> UploadProofAsync(int userId, int deliveryId, UploadProofRequest request, FileUpload? photo)
    {
        var (delivery, failure) = await LoadOwnActiveAsync(userId, deliveryId);
        if (delivery == null)
            return ServiceResult<ProofResponse>.From(failure!);
        if (delivery.Order.Status != OrderStatus.PickedUp)
            return ServiceResult<ProofResponse>.Conflict(ErrorCodes.InvalidState);

        var now = DateTimeOffset.UtcNow;
        if (delivery.CaptureTokenHash == null || !SecretHasher.Matches(request.CaptureToken!, delivery.CaptureTokenHash))
            return ServiceResult<ProofResponse>.Invalid(ErrorCodes.CaptureTokenInvalid);
        if (delivery.CaptureTokenExpiresAt <= now)
            return ServiceResult<ProofResponse>.Invalid(ErrorCodes.CaptureTokenExpired);

        var attempts = await _deliveryRepository.CountPhotoAttemptsAsync(delivery.Id);
        if (attempts >= _settings.MaxAttempts)
            return ServiceResult<ProofResponse>.Conflict(ErrorCodes.TooManyPhotoAttempts);

        var fileError = ImageFileRules.Check(photo, _settings.MaxPhotoBytes);
        if (fileError != null)
            return ServiceResult<ProofResponse>.Invalid(fileError);
        if (!_fileStorage.IsConfigured)
            return ServiceResult<ProofResponse>.Unavailable();

        // The photo is checked in memory before it is stored.
        using var buffer = new MemoryStream();
        await photo!.Content.CopyToAsync(buffer);
        var hashes = await _proofRepository.GetPriorHashesAsync(delivery.ProviderId, delivery.Id, now.AddDays(-AcceptedHashDays), MaxPriorHashes);
        var check = await _proofClient.VerifyAsync(buffer.ToArray(), hashes);

        // Team rule 8 (ai_service/contract): a photo sent back because a face may be visible is never stored, only its check is.
        // One that goes to the administrator is stored hidden, because a person has to see it.
        var keepPhoto = check?.ShowsFace != true || _proofReviewService.StatusFor(check, attempts + 1) != ProofStatus.Retake;
        var stored = new StoredFile(string.Empty, string.Empty);
        try
        {
            buffer.Position = 0;
            if (keepPhoto)
                stored = await _fileStorage.UploadPrivateImageAsync(buffer, photo.FileName, "handover-proofs");
        }
        catch (InvalidImageException)
        {
            return ServiceResult<ProofResponse>.Invalid(ErrorCodes.ImageInvalid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Handover photo upload failed for delivery {DeliveryId}.", delivery.Id);
            return ServiceResult<ProofResponse>.Unavailable();
        }

        // The token is used once.
        delivery.CaptureTokenHash = null;
        delivery.CaptureTokenExpiresAt = null;

        var proof = new HandoverProof
        {
            DeliveryId = delivery.Id,
            Delivery = delivery,
            AttemptNo = attempts + 1,
            ImageUrl = stored.Url,
            StoragePublicId = stored.PublicId,
            Status = ProofStatus.Pending,
            TakenAt = now
        };
        _proofRepository.Add(proof);
        await _proofReviewService.DecideAsync(proof, delivery, check, now);
        await _proofRepository.SaveChangesAsync();

        return ServiceResult<ProofResponse>.Success(new ProofResponse
        {
            Id = proof.Id,
            DeliveryId = delivery.Id,
            OrderId = delivery.OrderId,
            AttemptNo = proof.AttemptNo,
            Status = proof.Status,
            OrderStatus = delivery.Order.Status,
            TakenAt = proof.TakenAt,
            Reasons = proof.Status == ProofStatus.Retake ? check!.Reasons.ToList() : new List<string>(),
            AttemptsLeft = proof.Status == ProofStatus.Retake ? _settings.MaxAttempts - proof.AttemptNo : 0
        });
    }

    public async Task<ServiceResult<PagedResult<DeliveryResponse>>> ListMineAsync(int userId, ListDeliveriesRequest request)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        if (provider == null)
            return ServiceResult<PagedResult<DeliveryResponse>>.NotFound();

        var page = await _deliveryRepository.GetProviderPageAsync(provider.Id, request.Status, request.Page, request.PageSize);
        return ServiceResult<PagedResult<DeliveryResponse>>.Success(PagedResult<DeliveryResponse>.From(page, request.PageSize, d => d.ToResponse()));
    }

    private static bool IsWorking(DeliveryProvider provider) =>
        provider.ApprovalStatus == ApprovalStatus.Approved && provider.User.IsActive;

    // Another provider's delivery → 404 (no IDOR); an ended delivery → 409.
    private async Task<(Delivery? Delivery, ServiceResult? Failure)> LoadOwnActiveAsync(int userId, int deliveryId)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        if (provider == null)
            return (null, ServiceResult.NotFound());
        if (!IsWorking(provider))
            return (null, ServiceResult.Forbidden(ErrorCodes.AccountNotApproved));

        var delivery = await _deliveryRepository.GetWithOrderAsync(deliveryId);
        if (delivery == null || delivery.ProviderId != provider.Id)
            return (null, ServiceResult.NotFound());
        if (delivery.Status != DeliveryStatus.Active)
            return (null, ServiceResult.Conflict(ErrorCodes.InvalidState));

        return (delivery, null);
    }
}
