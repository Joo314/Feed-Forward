using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class ModelVersionConfiguration : IEntityTypeConfiguration<ModelVersion>
{
    public void Configure(EntityTypeBuilder<ModelVersion> builder)
    {
        builder.ToTable("ModelVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ModelType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Version).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ArtifactUri).HasMaxLength(500).IsRequired();
        builder.Property(x => x.TrainingPeriod).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Metrics).HasColumnType("nvarchar(max)").IsRequired();
    }
}
