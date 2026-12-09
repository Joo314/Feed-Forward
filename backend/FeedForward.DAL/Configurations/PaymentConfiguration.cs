using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Donation).WithMany().HasForeignKey(x => x.DonationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RestaurantDonation).WithMany().HasForeignKey(x => x.RestaurantDonationId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Amount).HasPrecision(10, 2);
        builder.Property(x => x.GatewayFee).HasPrecision(10, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.GatewayOrderId).HasMaxLength(50).IsRequired();
        builder.Property(x => x.TransactionRef).HasMaxLength(100);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.TransactionRef).IsUnique().HasFilter("[TransactionRef] IS NOT NULL").HasDatabaseName("UX_Payments_TransactionRef");
        builder.HasIndex(x => x.IdempotencyKey).IsUnique().HasDatabaseName("UX_Payments_IdempotencyKey");
        builder.ToTable(t => t.HasCheckConstraint("CK_Payments_OneOwner",
            "(CASE WHEN [OrderId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [DonationId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [RestaurantDonationId] IS NULL THEN 0 ELSE 1 END) = 1"));
    }
}
