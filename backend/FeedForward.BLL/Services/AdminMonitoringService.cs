using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

public class AdminMonitoringService : IAdminMonitoringService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IDeliveryProviderRepository _providerRepository;
    private readonly IAreaRepository _areaRepository;
    private readonly IRestaurantRepository _restaurantRepository;

    public AdminMonitoringService(
        IOrderRepository orderRepository,
        IDeliveryProviderRepository providerRepository,
        IAreaRepository areaRepository,
        IRestaurantRepository restaurantRepository)
    {
        _orderRepository = orderRepository;
        _providerRepository = providerRepository;
        _areaRepository = areaRepository;
        _restaurantRepository = restaurantRepository;
    }

    public async Task<PagedResult<OrderResponse>> ListOrdersAsync(ListAdminOrdersRequest request)
    {
        var page = await _orderRepository.GetAdminPageAsync(request.Status, request.RestaurantId, request.From, request.To, request.Page, request.PageSize);
        return PagedResult<OrderResponse>.From(page, request.PageSize, o => o.ToResponse());
    }

    public async Task<ServiceResult<AdminOrderDetailsResponse>> GetOrderAsync(int orderId)
    {
        var order = await _orderRepository.GetAdminDetailsAsync(orderId);
        if (order == null)
            return ServiceResult<AdminOrderDetailsResponse>.NotFound();

        var response = OrderMapping.Fill(new AdminOrderDetailsResponse(), order);
        response.DonorName = order.Donor?.Name;
        response.Refunds = order.Refunds.OrderBy(r => r.Id).Select(r => new AdminRefundResponse
        {
            Id = r.Id,
            Amount = r.Amount,
            Status = r.Status,
            Attempts = r.Attempts,
            NextAttemptAt = r.NextAttemptAt,
            CreatedAt = r.CreatedAt
        }).ToList();
        response.Deliveries = order.Deliveries.OrderBy(d => d.AttemptNo).Select(d => new AdminDeliveryResponse
        {
            Id = d.Id,
            AttemptNo = d.AttemptNo,
            ProviderId = d.ProviderId,
            ProviderName = d.Provider.User.Name,
            ProviderPhone = d.Provider.User.Phone,
            Status = d.Status,
            AssignedAt = d.AssignedAt,
            PickedUpAt = d.PickedUpAt,
            DeliveredAt = d.DeliveredAt,
            FailureReason = d.FailureReason,
            Proofs = d.HandoverProofs.OrderBy(p => p.AttemptNo).Select(p => new AdminProofResponse
            {
                Id = p.Id,
                OrderId = order.Id,
                DeliveryId = d.Id,
                ProviderName = d.Provider.User.Name,
                AttemptNo = p.AttemptNo,
                Status = p.Status,
                TakenAt = p.TakenAt,
                ReviewedAt = p.ReviewedAt
            }).ToList()
        }).ToList();

        return ServiceResult<AdminOrderDetailsResponse>.Success(response);
    }

    public async Task<PlatformFundResponse> GetPlatformFundAsync()
    {
        var (orders, amount) = await _orderRepository.GetPlatformFundAsync();
        return new PlatformFundResponse { Orders = orders, Amount = amount };
    }

    public async Task<PagedResult<FlaggedProviderResponse>> ListFlaggedProvidersAsync(PageRequest request)
    {
        var page = await _providerRepository.GetFlaggedPageAsync(request.Page, request.PageSize);
        return PagedResult<FlaggedProviderResponse>.From(page, request.PageSize, ToResponse);
    }

    public async Task<ServiceResult<FlaggedProviderResponse>> UpdateProviderFlagAsync(int providerId, UpdateProviderFlagRequest request)
    {
        var provider = await _providerRepository.GetWithUserAsync(providerId);
        if (provider == null)
            return ServiceResult<FlaggedProviderResponse>.NotFound();

        provider.IsFlagged = request.IsFlagged!.Value;
        provider.FlagReason = provider.IsFlagged ? (string.IsNullOrWhiteSpace(request.Reason) ? provider.FlagReason : request.Reason.Trim()) : null;
        await _providerRepository.SaveChangesAsync();
        return ServiceResult<FlaggedProviderResponse>.Success(ToResponse(provider));
    }

    public async Task<PagedResult<AreaResponse>> ListAreasAsync(ListAreasRequest request)
    {
        var page = await _areaRepository.GetPageAsync(request.IsActive, request.Page, request.PageSize);
        return PagedResult<AreaResponse>.From(page, request.PageSize, ToResponse);
    }

    public async Task<ServiceResult<AreaResponse>> AddAreaAsync(AreaRequest request)
    {
        if (await _areaRepository.NameTakenAsync(request.NameAr!.Trim(), request.NameEn!.Trim(), 0))
            return ServiceResult<AreaResponse>.Conflict(ErrorCodes.AreaNameTaken);

        var area = new Area();
        Apply(area, request);
        _areaRepository.Add(area);
        await _areaRepository.SaveChangesAsync();
        return ServiceResult<AreaResponse>.Success(ToResponse(area));
    }

    public async Task<ServiceResult<AreaResponse>> UpdateAreaAsync(int areaId, AreaRequest request)
    {
        var area = await _areaRepository.GetByIdAsync(areaId);
        if (area == null)
            return ServiceResult<AreaResponse>.NotFound();

        if (await _areaRepository.NameTakenAsync(request.NameAr!.Trim(), request.NameEn!.Trim(), areaId))
            return ServiceResult<AreaResponse>.Conflict(ErrorCodes.AreaNameTaken);

        Apply(area, request);
        await _areaRepository.SaveChangesAsync();
        return ServiceResult<AreaResponse>.Success(ToResponse(area));
    }

    public async Task<PagedResult<RestaurantSummaryResponse>> ListRestaurantsAsync(ListRestaurantsRequest request)
    {
        var page = await _restaurantRepository.GetApprovedPageAsync(request.Search, request.Page, request.PageSize);
        return PagedResult<RestaurantSummaryResponse>.From(page, request.PageSize, r => new RestaurantSummaryResponse
        {
            Id = r.Id,
            Name = r.Name,
            Address = r.Address,
            Latitude = r.Latitude,
            Longitude = r.Longitude
        });
    }

    private static void Apply(Area area, AreaRequest request)
    {
        area.NameAr = request.NameAr!.Trim();
        area.NameEn = request.NameEn!.Trim();
        area.Latitude = request.Latitude!.Value;
        area.Longitude = request.Longitude!.Value;
        area.IsActive = request.IsActive;
    }

    private static AreaResponse ToResponse(Area a) => new()
    {
        Id = a.Id, NameAr = a.NameAr, NameEn = a.NameEn, Latitude = a.Latitude, Longitude = a.Longitude, IsActive = a.IsActive
    };

    private static FlaggedProviderResponse ToResponse(DeliveryProvider p) => new()
    {
        ProviderId = p.Id,
        UserId = p.UserId,
        Name = p.User.Name,
        Phone = p.User.Phone,
        ApprovalStatus = p.ApprovalStatus,
        IsFlagged = p.IsFlagged,
        FlagReason = p.FlagReason
    };
}
