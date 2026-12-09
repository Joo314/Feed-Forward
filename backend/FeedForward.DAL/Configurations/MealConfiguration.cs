using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class MealConfiguration : IEntityTypeConfiguration<Meal>
{
    public void Configure(EntityTypeBuilder<Meal> builder)
    {
        builder.ToTable("Meals");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Restaurant).WithMany(x => x.Meals).HasForeignKey(x => x.RestaurantId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.ImageUrl).HasMaxLength(255);
        builder.Property(x => x.OriginalPrice).HasPrecision(10, 2);
        builder.Property(x => x.DiscountedPrice).HasPrecision(10, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.Status, x.PickupUntil }).HasDatabaseName("IX_Meals_Status_PickupUntil");
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Meals_DiscountedPriceBelowOriginal", "[DiscountedPrice] > 0 AND [DiscountedPrice] < [OriginalPrice]");
            t.HasCheckConstraint("CK_Meals_QuantityAvailableNotNegative", "[QuantityAvailable] >= 0");
        });
    }
}
