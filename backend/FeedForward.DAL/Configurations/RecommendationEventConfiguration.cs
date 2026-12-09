using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RecommendationEventConfiguration : IEntityTypeConfiguration<RecommendationEvent>
{
    public void Configure(EntityTypeBuilder<RecommendationEvent> builder)
    {
        builder.ToTable("RecommendationEvents");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Request).WithMany(x => x.Events).HasForeignKey(x => x.RequestId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ModelVersion).WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Score).HasPrecision(8, 5);
        builder.Property(x => x.FeatureSnapshot).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.EventType).HasConversion<string>().HasMaxLength(30).IsRequired();
    }
}
