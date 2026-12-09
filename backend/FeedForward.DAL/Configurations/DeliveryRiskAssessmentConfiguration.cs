using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class DeliveryRiskAssessmentConfiguration : IEntityTypeConfiguration<DeliveryRiskAssessment>
{
    public void Configure(EntityTypeBuilder<DeliveryRiskAssessment> builder)
    {
        builder.ToTable("DeliveryRiskAssessments");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ModelVersion).WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.FailureProbability).HasPrecision(5, 4);
        builder.Property(x => x.ReasonCodes).HasMaxLength(200);
    }
}
