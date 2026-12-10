using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class PayoutConfiguration : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> builder)
    {
        builder.ToTable("Payouts", t =>
        {
            t.HasCheckConstraint("CK_Payouts_PayeeMatchesType",
                "([PayeeType] = 'Restaurant' AND [RestaurantId] IS NOT NULL AND [ProviderId] IS NULL) OR ([PayeeType] = 'DeliveryProvider' AND [ProviderId] IS NOT NULL AND [RestaurantId] IS NULL)");
            t.HasCheckConstraint("CK_Payouts_AmountPositive", "[Amount] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PayeeType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Delivery).WithMany().HasForeignKey(x => x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Amount).HasPrecision(10, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.WalletNumber).HasMaxLength(11);
        builder.Property(x => x.GatewayRef).HasMaxLength(100);
        builder.Property(x => x.LastError).HasMaxLength(200);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique().HasDatabaseName("UX_Payouts_IdempotencyKey");
        builder.HasIndex(x => new { x.Status, x.DueAt }).HasDatabaseName("IX_Payouts_Status_DueAt");
    }
}
