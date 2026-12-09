using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RestaurantDailyStatConfiguration : IEntityTypeConfiguration<RestaurantDailyStat>
{
    public void Configure(EntityTypeBuilder<RestaurantDailyStat> builder)
    {
        builder.ToTable("RestaurantDailyStats");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.TemperatureC).HasPrecision(4, 1);
        builder.HasIndex(x => new { x.RestaurantId, x.BusinessDate, x.CutoffAt }).IsUnique().HasDatabaseName("UX_RestaurantDailyStats_RestaurantId_BusinessDate_CutoffAt");
    }
}
