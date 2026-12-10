using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Services;
using FeedForward.DAL;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace FeedForward.Tests.Infrastructure;

// Cycle 2 services over one context, wired the way DI does for one request.
public class FlowServices
{
    public FlowServices(AppDbContext context, FakePaymentGateway gateway, FakeFileStorage storage)
    {
        Context = context;
        var meals = new MealRepository(context);
        var orders = new OrderRepository(context);
        var payments = new PaymentRepository(context);
        var deliveries = new DeliveryRepository(context);
        var proofs = new HandoverProofRepository(context);
        var settings = new SettingsRepository(context);
        var providers = new DeliveryProviderRepository(context);
        var restaurants = new RestaurantRepository(context);

        Notifications = new NotificationService(new NotificationRepository(context));
        Meals = new MealService(meals, restaurants, settings, storage, new MealSettings(), NullLogger<MealService>.Instance);
        Offers = new OfferService(providers, deliveries, new DeliveryRiskRepository(context), orders, Notifications, new OfferSettings());
        Orders = new OrderService(orders, meals, restaurants, settings, proofs, Offers);
        Payments = new PaymentService(payments, orders, settings, Orders, Notifications, gateway, NullLogger<PaymentService>.Instance);
        Proofs = new ProofReviewService(proofs, orders, Orders, Payments, Notifications, storage, new ProofSettings(), NullLogger<ProofReviewService>.Instance);
        Deliveries = new DeliveryService(providers, deliveries, orders, proofs, Offers, Orders, Proofs, Notifications, storage, new ProofSettings(),
            NullLogger<DeliveryService>.Instance);
        Timers = new OrderTimerService(orders, meals, providers, settings, Orders, Offers, Payments, Notifications, NullLogger<OrderTimerService>.Instance);
    }

    public AppDbContext Context { get; }
    public NotificationService Notifications { get; }
    public MealService Meals { get; }
    public OfferService Offers { get; }
    public OrderService Orders { get; }
    public PaymentService Payments { get; }
    public ProofReviewService Proofs { get; }
    public DeliveryService Deliveries { get; }
    public OrderTimerService Timers { get; }
}
