namespace FeedForward.DAL.Entities;

/// <summary>Failure probability of an order / provider pair before assignment. Insert only. Table: DeliveryRiskAssessments.</summary>
public class DeliveryRiskAssessment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProviderId { get; set; }
    public int? ModelVersionId { get; set; }
    public decimal FailureProbability { get; set; }
    public string? ReasonCodes { get; set; }
    public DateTimeOffset AssessedAt { get; set; }

    // Navigation properties
    public Order Order { get; set; } = null!;
    public DeliveryProvider Provider { get; set; } = null!;
    public ModelVersion? ModelVersion { get; set; }
}
