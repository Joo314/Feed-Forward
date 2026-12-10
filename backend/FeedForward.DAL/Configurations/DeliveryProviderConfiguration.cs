using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class DeliveryProviderConfiguration : IEntityTypeConfiguration<DeliveryProvider>
{
    public void Configure(EntityTypeBuilder<DeliveryProvider> builder)
    {
        builder.ToTable("DeliveryProviders");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.User).WithOne(x => x.DeliveryProvider).HasForeignKey<DeliveryProvider>(x => x.UserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.VehicleType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ReviewNote).HasMaxLength(500);
        builder.Property(x => x.FlagReason).HasMaxLength(255);
        builder.Property(x => x.PayoutWallet).HasMaxLength(11);
        builder.Property(x => x.PayoutIssuer).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UX_DeliveryProviders_UserId");
    }
}
