using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<DeliveryProvider> DeliveryProviders => Set<DeliveryProvider>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PhoneOtp> PhoneOtps => Set<PhoneOtp>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<FeeSetting> FeeSettings => Set<FeeSetting>();
    public DbSet<RecommendationSetting> RecommendationSettings => Set<RecommendationSetting>();
    public DbSet<Meal> Meals => Set<Meal>();
    public DbSet<Donation> Donations => Set<Donation>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<RestaurantDonation> RestaurantDonations => Set<RestaurantDonation>();
    public DbSet<RestaurantLedgerEntry> RestaurantLedgerEntries => Set<RestaurantLedgerEntry>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<HandoverProof> HandoverProofs => Set<HandoverProof>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<ModelVersion> ModelVersions => Set<ModelVersion>();
    public DbSet<RecommendationRequest> RecommendationRequests => Set<RecommendationRequest>();
    public DbSet<RecommendationEvent> RecommendationEvents => Set<RecommendationEvent>();
    public DbSet<RestaurantDailyStat> RestaurantDailyStats => Set<RestaurantDailyStat>();
    public DbSet<Forecast> Forecasts => Set<Forecast>();
    public DbSet<DeliveryRiskAssessment> DeliveryRiskAssessments => Set<DeliveryRiskAssessment>();
    public DbSet<ProofCheck> ProofChecks => Set<ProofCheck>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<FaqEntry> FaqEntries => Set<FaqEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Every entity is configured in its own IEntityTypeConfiguration<T> class (Configurations folder).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
