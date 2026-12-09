using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RecommendationRequestConfiguration : IEntityTypeConfiguration<RecommendationRequest>
{
    public void Configure(EntityTypeBuilder<RecommendationRequest> builder)
    {
        builder.ToTable("RecommendationRequests");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Donor).WithMany().HasForeignKey(x => x.DonorId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ModelVersion).WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Budget).HasPrecision(10, 2);
    }
}
