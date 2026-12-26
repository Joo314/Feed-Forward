using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Services;
using FeedForward.DAL;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace FeedForward.Tests.Infrastructure;

// Cycle 2 services over one context, wired the way DI does for one request.
public class FlowServices
{
    public FlowServices(AppDbContext context, FakePaymentGateway gateway, FakeFileStorage storage, FakePayoutGateway? payoutGateway = null, FakeAi? ai = null, ProofSettings? proofSettings = null)
    {
        ai ??= new FakeAi();
        proofSettings ??= new ProofSettings();
        var models = new ModelVersionService(new ModelVersionRepository(context), ai);
        PayoutGateway = payoutGateway ?? new FakePayoutGateway();
        Context = context;
        var meals = new MealRepository(context);
        var orders = new OrderRepository(context);
        var payments = new PaymentRepository(context);
        var deliveries = new DeliveryRepository(context);
        var proofs = new HandoverProofRepository(context);
        var settings = new SettingsRepository(context);
        var providers = new DeliveryProviderRepository(context);
        var restaurants = new RestaurantRepository(context);

        Notifications = new NotificationService(new NotificationRepository(context), new DeviceTokenRepository(context), new FeedForward.BLL.Helpers.NotificationOutbox());
        Meals = new MealService(meals, restaurants, settings, storage, new MealSettings(), NullLogger<MealService>.Instance);
        Offers = new OfferService(providers, deliveries, new DeliveryRiskRepository(context), orders, Notifications, new OfferSettings());
        Ledger = new LedgerService(new LedgerRepository(context), restaurants);
        Orders = new OrderService(orders, meals, restaurants, settings, proofs, Offers, new LedgerRepository(context), Ledger, new AreaRepository(context));
        SplitDonations = new DonationService(orders, meals, new AreaRepository(context), settings, Orders);
        Payouts = new PayoutService(new PayoutRepository(context), restaurants, providers, new LedgerRepository(context), PayoutGateway, Notifications,
            NullLogger<PayoutService>.Instance);
        Payments = new PaymentService(payments, orders, settings, Orders, Notifications, Ledger, Payouts, gateway, NullLogger<PaymentService>.Instance);
        Proofs = new ProofReviewService(proofs, orders, Orders, Payments, Payouts, Notifications, models, storage, proofSettings, NullLogger<ProofReviewService>.Instance);
        Deliveries = new DeliveryService(providers, deliveries, orders, proofs, Offers, Orders, Proofs, Payouts, Notifications, ai, storage, proofSettings,
            NullLogger<DeliveryService>.Instance);
        Recommendations = new RecommendationService(meals, orders, new AreaRepository(context), settings,
            new GenericRepository<FeedForward.DAL.Entities.RecommendationRequest>(context), models, ai, ai, NullLogger<RecommendationService>.Instance);
        Reports = new ReportService(new ReportRepository(context), orders, proofs, Orders, Payments, Payouts,
            new AccountReviewService(new UserRepository(context), new RefreshTokenRepository(context), Notifications), Notifications,
            NullLogger<ReportService>.Instance);
        Settings = new SettingsService(settings, new GenericRepository<FeedForward.DAL.Entities.FeeSetting>(context),
            new GenericRepository<FeedForward.DAL.Entities.RecommendationSetting>(context));
        Donations = new RestaurantDonationService(payments, restaurants, new UserRepository(context), settings, gateway,
            NullLogger<RestaurantDonationService>.Instance);
        Monitoring = new AdminMonitoringService(orders, providers, new AreaRepository(context), restaurants);
        Timers = new OrderTimerService(orders, meals, providers, settings, Orders, Offers, SplitDonations, Payments, Payouts, Notifications, NullLogger<OrderTimerService>.Instance);
    }

    public AppDbContext Context { get; }
    public NotificationService Notifications { get; }
    public MealService Meals { get; }
    public OfferService Offers { get; }
    public OrderService Orders { get; }
    public LedgerService Ledger { get; }
    public PaymentService Payments { get; }
    public FakePayoutGateway PayoutGateway { get; }
    public PayoutService Payouts { get; }
    public ProofReviewService Proofs { get; }
    public DeliveryService Deliveries { get; }
    public OrderTimerService Timers { get; }
    public DonationService SplitDonations { get; }
    public RecommendationService Recommendations { get; }
    public ReportService Reports { get; }
    public SettingsService Settings { get; }
    public RestaurantDonationService Donations { get; }
    public AdminMonitoringService Monitoring { get; }
}
