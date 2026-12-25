using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

public class SettingsService : ISettingsService
{
    private readonly ISettingsRepository _settingsRepository;
    private readonly IGenericRepository<FeeSetting> _feeRepository;
    private readonly IGenericRepository<RecommendationSetting> _recommendationRepository;

    public SettingsService(
        ISettingsRepository settingsRepository,
        IGenericRepository<FeeSetting> feeRepository,
        IGenericRepository<RecommendationSetting> recommendationRepository)
    {
        _settingsRepository = settingsRepository;
        _feeRepository = feeRepository;
        _recommendationRepository = recommendationRepository;
    }

    public async Task<FeeSettingsResponse> GetFeesAsync() => ToResponse(await _settingsRepository.GetCurrentFeesAsync(DateTimeOffset.UtcNow));

    public async Task<FeeSettingsResponse> SaveFeesAsync(int adminId, FeeSettingsRequest request)
    {
        var current = await _settingsRepository.GetCurrentFeesAsync(DateTimeOffset.UtcNow);
        var minPoints = request.DeliveryMinPoints ?? current.DeliveryMinPoints;
        var row = new FeeSetting
        {
            DeliveryBasePoints = request.DeliveryBasePoints ?? current.DeliveryBasePoints,
            DeliveryPointsPerKm = request.DeliveryPointsPerKm ?? current.DeliveryPointsPerKm,
            DeliveryMinPoints = minPoints,
            DeliveryMaxPoints = Math.Max(minPoints, request.DeliveryMaxPoints ?? current.DeliveryMaxPoints),
            PointValue = request.PointValue ?? current.PointValue,
            DeliveryPercent = request.DeliveryPercent!.Value,
            // Owner decision 2026-12-25: the platform takes nothing from donations.
            PlatformPercent = 0m,
            GatewayPercent = request.GatewayPercent!.Value,
            GatewayFixed = request.GatewayFixed!.Value,
            MaxReassignAttempts = request.MaxReassignAttempts!.Value,
            PaymentTimeoutMin = request.PaymentTimeoutMin!.Value,
            AcceptTimeoutMin = request.AcceptTimeoutMin!.Value,
            PickupTimeoutMin = request.PickupTimeoutMin!.Value,
            DeliveryTimeoutMin = request.DeliveryTimeoutMin!.Value,
            EffectiveFrom = DateTimeOffset.UtcNow,
            CreatedByAdminId = adminId
        };
        _feeRepository.Add(row);
        await _feeRepository.SaveChangesAsync();
        return ToResponse(row);
    }

    public async Task<RecommendationSettingsResponse> GetRecommendationAsync() =>
        ToResponse(await _settingsRepository.GetCurrentRecommendationAsync(DateTimeOffset.UtcNow));

    public async Task<RecommendationSettingsResponse> SaveRecommendationAsync(int adminId, RecommendationSettingsRequest request)
    {
        var row = new RecommendationSetting
        {
            SwingCost = request.SwingCost!.Value,
            SwingArea = request.SwingArea!.Value,
            SwingUrgency = request.SwingUrgency!.Value,
            SavingsRange = request.SavingsRange!.Value,
            AreaRadiusKm = request.AreaRadiusKm!.Value,
            MinLeadMinutes = request.MinLeadMinutes!.Value,
            MinOverlapMinutes = request.MinOverlapMinutes!.Value,
            UrgencyHorizonMinutes = request.UrgencyHorizonMinutes!.Value,
            TieEpsilon = request.TieEpsilon!.Value,
            TopK = request.TopK!.Value,
            MaxRestaurantsPerDonation = request.MaxRestaurantsPerDonation!.Value,
            OptimizerTimeLimitMs = request.OptimizerTimeLimitMs!.Value,
            EffectiveFrom = DateTimeOffset.UtcNow,
            CreatedByAdminId = adminId
        };
        _recommendationRepository.Add(row);
        await _recommendationRepository.SaveChangesAsync();
        return ToResponse(row);
    }

    private static FeeSettingsResponse ToResponse(FeeSetting f) => new()
    {
        Id = f.Id,
        DeliveryPercent = f.DeliveryPercent,
        GatewayPercent = f.GatewayPercent,
        GatewayFixed = f.GatewayFixed,
        DeliveryBasePoints = f.DeliveryBasePoints,
        DeliveryPointsPerKm = f.DeliveryPointsPerKm,
        DeliveryMinPoints = f.DeliveryMinPoints,
        DeliveryMaxPoints = f.DeliveryMaxPoints,
        PointValue = f.PointValue,
        MaxReassignAttempts = f.MaxReassignAttempts,
        PaymentTimeoutMin = f.PaymentTimeoutMin,
        AcceptTimeoutMin = f.AcceptTimeoutMin,
        PickupTimeoutMin = f.PickupTimeoutMin,
        DeliveryTimeoutMin = f.DeliveryTimeoutMin,
        EffectiveFrom = f.EffectiveFrom
    };

    private static RecommendationSettingsResponse ToResponse(RecommendationSetting r) => new()
    {
        Id = r.Id,
        SwingCost = r.SwingCost,
        SwingArea = r.SwingArea,
        SwingUrgency = r.SwingUrgency,
        SavingsRange = r.SavingsRange,
        AreaRadiusKm = r.AreaRadiusKm,
        MinLeadMinutes = r.MinLeadMinutes,
        MinOverlapMinutes = r.MinOverlapMinutes,
        UrgencyHorizonMinutes = r.UrgencyHorizonMinutes,
        TieEpsilon = r.TieEpsilon,
        TopK = r.TopK,
        MaxRestaurantsPerDonation = r.MaxRestaurantsPerDonation,
        OptimizerTimeLimitMs = r.OptimizerTimeLimitMs,
        EffectiveFrom = r.EffectiveFrom
    };
}
