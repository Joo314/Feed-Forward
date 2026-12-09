using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("Deliveries");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Order).WithMany(x => x.Deliveries).HasForeignKey(x => x.OrderId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.OfferLatitude).HasPrecision(9, 6);
        builder.Property(x => x.OfferLongitude).HasPrecision(9, 6);
        builder.Property(x => x.FailureReason).HasMaxLength(255);
        builder.Property(x => x.CaptureTokenHash).HasMaxLength(255);
        builder.HasIndex(x => new { x.OrderId, x.AttemptNo }).IsUnique().HasDatabaseName("UX_Deliveries_OrderId_AttemptNo");
        builder.HasIndex(x => x.OrderId, "UX_Deliveries_OrderId_Active").IsUnique().HasFilter("[Status] = 'Active'");
    }
}
