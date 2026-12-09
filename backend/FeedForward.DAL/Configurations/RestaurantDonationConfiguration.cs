using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RestaurantDonationConfiguration : IEntityTypeConfiguration<RestaurantDonation>
{
    public void Configure(EntityTypeBuilder<RestaurantDonation> builder)
    {
        builder.ToTable("RestaurantDonations");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Donor).WithMany().HasForeignKey(x => x.DonorId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Amount).HasPrecision(10, 2);
        builder.Property(x => x.DeliveryAmount).HasPrecision(10, 2);
        builder.Property(x => x.PlatformAmount).HasPrecision(10, 2);
        builder.Property(x => x.GatewayFee).HasPrecision(10, 2);
        builder.Property(x => x.MealsAmount).HasPrecision(10, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
    }
}
