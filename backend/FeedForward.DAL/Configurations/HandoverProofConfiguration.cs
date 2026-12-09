using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class HandoverProofConfiguration : IEntityTypeConfiguration<HandoverProof>
{
    public void Configure(EntityTypeBuilder<HandoverProof> builder)
    {
        builder.ToTable("HandoverProofs");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Delivery).WithMany(x => x.HandoverProofs).HasForeignKey(x => x.DeliveryId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.ImageUrl).HasMaxLength(255).IsRequired();
        builder.Property(x => x.StoragePublicId).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne(x => x.ReviewedByAdmin).WithMany().HasForeignKey(x => x.ReviewedByAdminId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.DeliveryId, "UX_HandoverProofs_DeliveryId_Accepted").IsUnique().HasFilter("[Status] IN ('Accepted', 'ApprovedByAdmin')");
    }
}
