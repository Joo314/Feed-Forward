using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Donor).WithMany().HasForeignKey(x => x.DonorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Donation).WithMany(x => x.Orders).HasForeignKey(x => x.DonationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Source).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.MealsTotal).HasPrecision(10, 2);
        builder.Property(x => x.DeliveryPercent).HasPrecision(5, 2);
        builder.Property(x => x.PlatformPercent).HasPrecision(5, 2);
        builder.Property(x => x.GatewayPercent).HasPrecision(6, 4);
        builder.Property(x => x.GatewayFixed).HasPrecision(10, 2);
        builder.Property(x => x.DeliveryShare).HasPrecision(10, 2);
        builder.HasOne(x => x.DropoffArea).WithMany().HasForeignKey(x => x.DropoffAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.DistanceKm).HasPrecision(6, 2);
        builder.Property(x => x.PointValue).HasPrecision(10, 2);
        builder.Property(x => x.PlatformShare).HasPrecision(10, 2);
        builder.Property(x => x.GatewayFee).HasPrecision(10, 2);
        builder.Property(x => x.TotalAmount).HasPrecision(10, 2);
        // Orders placed before the choice existed keep their refund.
        builder.Property(x => x.TrackDelivery).HasDefaultValue(true).HasSentinel(true);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.RestaurantId, x.CreatedAt }).HasDatabaseName("IX_Orders_RestaurantId_CreatedAt");
        builder.HasIndex(x => new { x.Status, x.StatusChangedAt }).HasDatabaseName("IX_Orders_Status_StatusChangedAt");
        builder.ToTable(t => t.HasCheckConstraint("CK_Orders_DonorRequiredForPurchase", "[Source] <> 'DonorPurchase' OR [DonorId] IS NOT NULL"));
    }
}
