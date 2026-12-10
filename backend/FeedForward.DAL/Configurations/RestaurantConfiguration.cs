using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.ToTable("Restaurants");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.User).WithOne(x => x.Restaurant).HasForeignKey<Restaurant>(x => x.UserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Address).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ReviewNote).HasMaxLength(500);
        builder.Property(x => x.PayoutWallet).HasMaxLength(11);
        builder.Property(x => x.PayoutIssuer).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UX_Restaurants_UserId");
    }
}
