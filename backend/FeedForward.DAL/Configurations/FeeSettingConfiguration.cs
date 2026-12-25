using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class FeeSettingConfiguration : IEntityTypeConfiguration<FeeSetting>
{
    public void Configure(EntityTypeBuilder<FeeSetting> builder)
    {
        builder.ToTable("FeeSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DeliveryPercent).HasPrecision(5, 2);
        builder.Property(x => x.PlatformPercent).HasPrecision(5, 2);
        builder.Property(x => x.GatewayPercent).HasPrecision(6, 4);
        builder.Property(x => x.GatewayFixed).HasPrecision(10, 2);
        builder.Property(x => x.DeliveryPointsPerKm).HasPrecision(6, 2);
        builder.Property(x => x.PointValue).HasPrecision(10, 2);
        builder.HasOne(x => x.CreatedByAdmin).WithMany().HasForeignKey(x => x.CreatedByAdminId).OnDelete(DeleteBehavior.Restrict);
    }
}
