using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// BR-06: an order that becomes ReadyForPickup / Reassigned is offered first to the FirstWaveSize providers with the
// lowest delivery risk (at least one "new" provider among them when there is one), then, after FirstWaveMinutes,
// to every eligible provider. The first accept wins. Each assessment is stored (DeliveryRiskAssessments, ModelVersionId
// null = rules, BR-19); a risk value only orders the offer, it never blocks a provider.
public class OfferService : IOfferService
{
    public const string NewProvider = "NEW_PROVIDER";
    public const string HighWorkload = "HIGH_WORKLOAD";
    public const string LowTimeLeft = "LOW_TIME_LEFT";
    public const string PastFailures = "PAST_FAILURES";

    private readonly IDeliveryProviderRepository _providerRepository;
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly IDeliveryRiskRepository _riskRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly INotificationService _notificationService;
    private readonly OfferSettings _settings;

    public OfferService(
        IDeliveryProviderRepository providerRepository,
        IDeliveryRepository deliveryRepository,
        IDeliveryRiskRepository riskRepository,
        IOrderRepository orderRepository,
        INotificationService notificationService,
        OfferSettings settings)
    {
        _providerRepository = providerRepository;
        _deliveryRepository = deliveryRepository;
        _riskRepository = riskRepository;
        _orderRepository = orderRepository;
        _notificationService = notificationService;
        _settings = settings;
    }

    public async Task StartRoundAsync(Order order, DateTimeOffset now)
    {
        var providers = await _providerRepository.GetEligibleAsync();
        if (providers.Count == 0)
            return;

        var stats = await _deliveryRepository.GetStatsAsync(providers.Select(p => p.Id).ToList(), now);
        var minutesLeft = (order.PickupUntil() - now).TotalMinutes;

        var assessments = providers.Select(p => Assess(order.Id, p.Id, stats.GetValueOrDefault(p.Id), minutesLeft, now)).ToList();
        foreach (var assessment in assessments)
            _riskRepository.Add(assessment);

        var userIds = providers.ToDictionary(p => p.Id, p => p.UserId);
        foreach (var providerId in FirstWave(assessments))
            _notificationService.Add(userIds[providerId], NotificationType.OrderReady, order.Id);
    }

    public async Task<List<OfferedOrderResponse>> GetOffersForAsync(int providerId, DateTimeOffset now)
    {
        var orders = await _orderRepository.GetOfferedAsync();
        if (orders.Count == 0)
            return new List<OfferedOrderResponse>();

        var rounds = (await _riskRepository.GetRoundsAsync(orders.Select(o => o.Id).ToList()))
            .GroupBy(a => a.OrderId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return orders
            .Where(o => IsVisible(o, providerId, now, rounds.GetValueOrDefault(o.Id)))
            .Select(o => o.ToOfferedResponse())
            .ToList();
    }

    public async Task<bool> IsOfferedToAsync(Order order, int providerId, DateTimeOffset now)
    {
        if (order.Status is not (OrderStatus.ReadyForPickup or OrderStatus.Reassigned))
            return false;
        if (now >= order.StatusChangedAt.AddMinutes(_settings.FirstWaveMinutes))
            return true;

        var round = await _riskRepository.GetRoundsAsync(new[] { order.Id });
        return IsVisible(order, providerId, now, round);
    }

    private bool IsVisible(Order order, int providerId, DateTimeOffset now, List<DeliveryRiskAssessment>? round) =>
        now >= order.StatusChangedAt.AddMinutes(_settings.FirstWaveMinutes)
        || (round != null && FirstWave(round).Contains(providerId));

    // Lowest risk first (ties by provider id); if no new provider made it, the best new provider takes the last place.
    private List<int> FirstWave(List<DeliveryRiskAssessment> round)
    {
        var ordered = round.OrderBy(a => a.FailureProbability).ThenBy(a => a.ProviderId).ToList();
        var wave = ordered.Take(_settings.FirstWaveSize).ToList();

        if (wave.Count > 0 && !wave.Any(IsNew))
        {
            var bestNew = ordered.Skip(wave.Count).FirstOrDefault(IsNew);
            if (bestNew != null)
                wave[^1] = bestNew;
        }

        return wave.Select(a => a.ProviderId).ToList();
    }

    private static bool IsNew(DeliveryRiskAssessment a) => a.ReasonCodes?.Split(',').Contains(NewProvider) == true;

    // BR-19 rules (deadline and workload): history up to the decision time only.
    private DeliveryRiskAssessment Assess(int orderId, int providerId, ProviderDeliveryStats? stats, double minutesLeft, DateTimeOffset now)
    {
        stats ??= new ProviderDeliveryStats(0, 0, 0, 0);
        var reasons = new List<string>();
        var risk = 0.10m;

        risk += 0.15m * Math.Min(stats.Active, 4);
        if (stats.Active >= 2)
            reasons.Add(HighWorkload);

        if (minutesLeft < 30)
        {
            risk += 0.20m;
            reasons.Add(LowTimeLeft);
        }

        var finished = stats.Completed + stats.Failed + stats.Expired;
        if (finished > 0)
        {
            var failureRate = (decimal)(stats.Failed + stats.Expired) / finished;
            risk += 0.40m * failureRate;
            if (failureRate > 0.2m)
                reasons.Add(PastFailures);
        }

        if (stats.Completed < _settings.NewProviderMaxDeliveries)
            reasons.Add(NewProvider);

        return new DeliveryRiskAssessment
        {
            OrderId = orderId,
            ProviderId = providerId,
            ModelVersionId = null,
            FailureProbability = Math.Round(Math.Min(risk, 0.95m), 4, MidpointRounding.AwayFromZero),
            ReasonCodes = reasons.Count == 0 ? null : string.Join(',', reasons),
            AssessedAt = now
        };
    }
}
