using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedForward.DAL.Configurations;

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Order).WithMany(x => x.OrderItems).HasForeignKey(x => x.OrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Meal).WithMany().HasForeignKey(x => x.MealId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.UnitPrice).HasPrecision(10, 2);
        builder.HasIndex(x => new { x.OrderId, x.MealId }).IsUnique().HasDatabaseName("UX_OrderItems_OrderId_MealId");
    }
}
