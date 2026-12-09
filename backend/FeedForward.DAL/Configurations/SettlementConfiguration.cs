using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class SettlementConfiguration : IEntityTypeConfiguration<Settlement>
{
    public void Configure(EntityTypeBuilder<Settlement> builder)
    {
        builder.ToTable("Settlements");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Admin).WithMany().HasForeignKey(x => x.AdminId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.PayeeType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Amount).HasPrecision(10, 2);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.ToTable(t => t.HasCheckConstraint("CK_Settlements_PayeeMatchesType",
            "([PayeeType] = 'Restaurant' AND [RestaurantId] IS NOT NULL AND [ProviderId] IS NULL) OR ([PayeeType] = 'DeliveryProvider' AND [ProviderId] IS NOT NULL AND [RestaurantId] IS NULL)"));
    }
}
