namespace FeedForward.DAL.External.Ai;

public record AiRecommendationSettings(
    decimal SwingCost,
    decimal SwingArea,
    decimal SwingUrgency,
    decimal SavingsRange,
    decimal AreaRadiusKm,
    int MinLeadMinutes,
    int MinOverlapMinutes,
    int UrgencyHorizonMinutes,
    decimal TieEpsilon,
    int TopK);
