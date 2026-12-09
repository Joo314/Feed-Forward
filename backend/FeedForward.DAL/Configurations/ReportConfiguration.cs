using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("Reports");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Order).WithOne().HasForeignKey<Report>(x => x.OrderId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Donor).WithMany().HasForeignKey(x => x.DonorId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne(x => x.ReviewedByAdmin).WithMany().HasForeignKey(x => x.ReviewedByAdminId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.AdminNote).HasMaxLength(500);
        builder.HasIndex(x => x.OrderId).IsUnique().HasDatabaseName("UX_Reports_OrderId");
    }
}
