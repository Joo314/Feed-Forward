using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class ProofCheckConfiguration : IEntityTypeConfiguration<ProofCheck>
{
    public void Configure(EntityTypeBuilder<ProofCheck> builder)
    {
        builder.ToTable("ProofChecks");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Proof).WithMany(x => x.ProofChecks).HasForeignKey(x => x.ProofId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ModelVersion).WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.FaceScore).HasPrecision(5, 4);
        builder.Property(x => x.HandScore).HasPrecision(5, 4);
        builder.Property(x => x.PackageScore).HasPrecision(5, 4);
        builder.Property(x => x.Reasons).HasMaxLength(200);
        builder.Property(x => x.PerceptualHash).HasMaxLength(16).IsFixedLength().IsUnicode(false).IsRequired();
    }
}
