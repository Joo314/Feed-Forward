using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("ChatMessages");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Session).WithMany(x => x.Messages).HasForeignKey(x => x.SessionId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.Sender).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Text).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Intent).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Feedback).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => new { x.SessionId, x.CreatedAt }).HasDatabaseName("IX_ChatMessages_SessionId_CreatedAt");
    }
}
