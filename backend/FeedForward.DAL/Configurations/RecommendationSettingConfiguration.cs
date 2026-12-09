using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class RecommendationSettingConfiguration : IEntityTypeConfiguration<RecommendationSetting>
{
    public void Configure(EntityTypeBuilder<RecommendationSetting> builder)
    {
        builder.ToTable("RecommendationSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SwingCost).HasPrecision(4, 3);
        builder.Property(x => x.SwingArea).HasPrecision(4, 3);
        builder.Property(x => x.SwingUrgency).HasPrecision(4, 3);
        builder.Property(x => x.SavingsRange).HasPrecision(4, 3);
        builder.Property(x => x.AreaRadiusKm).HasPrecision(5, 2);
        builder.Property(x => x.TieEpsilon).HasPrecision(4, 3);
        builder.HasOne(x => x.CreatedByAdmin).WithMany().HasForeignKey(x => x.CreatedByAdminId).OnDelete(DeleteBehavior.Restrict);
    }
}
