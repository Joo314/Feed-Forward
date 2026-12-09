using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class FaqEntryConfiguration : IEntityTypeConfiguration<FaqEntry>
{
    public void Configure(EntityTypeBuilder<FaqEntry> builder)
    {
        builder.ToTable("FaqEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QuestionAr).HasMaxLength(300).IsRequired();
        builder.Property(x => x.AnswerAr).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.QuestionEn).HasMaxLength(300).IsRequired();
        builder.Property(x => x.AnswerEn).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(50).IsRequired();
        builder.HasOne(x => x.UpdatedByAdmin).WithMany().HasForeignKey(x => x.UpdatedByAdminId).IsRequired().OnDelete(DeleteBehavior.Restrict);
    }
}
