using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RestaurantLedgerEntryConfiguration : IEntityTypeConfiguration<RestaurantLedgerEntry>
{
    public void Configure(EntityTypeBuilder<RestaurantLedgerEntry> builder)
    {
        builder.ToTable("RestaurantLedgerEntries");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Account).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(10, 2);
        builder.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        builder.HasOne(x => x.RestaurantDonation).WithMany().HasForeignKey(x => x.RestaurantDonationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Delivery).WithMany().HasForeignKey(x => x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
    }
}
