using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Infrastructure;

// Builds approved accounts, meals and orders for the donation-flow tests (each step in a new context = a new request).
public class FlowWorld
{
    private readonly TestServices _services;
    private int? _adminId;

    public FlowWorld(TestDatabase database)
    {
        _services = new TestServices(database);
        using var context = _services.NewContext();
        _services.Seed(context, new SeedAdminSettings()).SeedAsync().GetAwaiter().GetResult();
    }

    public FakePaymentGateway Gateway { get; } = new();
    public FakeFileStorage Storage { get; } = new();
    public FakePayoutGateway Payouts { get; } = new();
    public FakeAi Ai { get; } = new();
    public ProofSettings ProofSettings { get; } = new();
    public TestServices Services => _services;

    public FlowServices Flow() => new(_services.NewContext(), Gateway, Storage, Payouts, Ai, ProofSettings);

    public async Task<int> AdminAsync()
    {
        if (_adminId.HasValue)
            return _adminId.Value;
        var request = TestData.Donor();
        request.Role = UserRole.Admin;
        request.AdminCode = TestData.AdminCode;
        _adminId = await _services.RegisterVerifiedAsync(request);
        return _adminId.Value;
    }

    public Task<int> DonorAsync() => _services.RegisterVerifiedAsync(TestData.Donor());

    public async Task<int> RestaurantUserAsync(bool approve = true)
    {
        var userId = await _services.RegisterVerifiedAsync(TestData.Restaurant());
        if (approve)
            await ApproveAsync(userId);
        return userId;
    }

    public async Task<int> ProviderUserAsync()
    {
        var userId = await _services.RegisterVerifiedAsync(TestData.Provider());
        await ApproveAsync(userId);
        return userId;
    }

    public async Task ApproveAsync(int userId)
    {
        var result = await _services.AccountReview().UpdateStatusAsync(await AdminAsync(), userId,
            new UpdateAccountStatusRequest { Status = ApprovalStatus.Approved });
        if (!result.Succeeded)
            throw new InvalidOperationException(result.ErrorCode);
    }

    public async Task<MealResponse> MealAsync(int restaurantUserId, decimal price = 100m, int quantity = 5, int hoursOpen = 4)
    {
        var now = DateTimeOffset.UtcNow;
        var result = await Flow().Meals.CreateAsync(restaurantUserId, new CreateMealRequest
        {
            Name = "كشري",
            OriginalPrice = price * 2,
            DiscountedPrice = price,
            Quantity = quantity,
            PickupFrom = now.AddMinutes(-30),
            PickupUntil = now.AddHours(hoursOpen)
        }, null);
        if (!result.Succeeded)
            throw new InvalidOperationException(result.ErrorCode);
        return result.Data!;
    }

    public async Task<OrderResponse> OrderAsync(int donorId, MealResponse meal, int quantity = 1)
    {
        var result = await Flow().Orders.PlaceAsync(donorId, new PlaceOrderRequest
        {
            RestaurantId = meal.RestaurantId,
            Items = { new OrderItemRequest { MealId = meal.Id, Quantity = quantity } }
        });
        if (!result.Succeeded)
            throw new InvalidOperationException(result.ErrorCode);
        return result.Data!;
    }

    // Starts the payment and delivers a successful webhook.
    public async Task<string> PayAsync(int donorId, int orderId)
    {
        var start = await Flow().Payments.StartAsync(donorId, orderId);
        if (!start.Succeeded)
            throw new InvalidOperationException(start.ErrorCode);

        var gatewayOrderId = start.Data!.PaymentUrl.Split('/').Last();
        var order = await Flow().Context.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId);
        var body = Gateway.QueueWebhook(gatewayOrderId, order.TotalAmount);
        var result = await Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);
        if (!result.Succeeded)
            throw new InvalidOperationException(result.ErrorCode);
        return gatewayOrderId;
    }

    // Donor + restaurant + meal + paid order, marked ready and open to every provider.
    public async Task<(int DonorId, int RestaurantUserId, int OrderId)> ReadyOrderAsync()
    {
        var donorId = await DonorAsync();
        var restaurantUserId = await RestaurantUserAsync();
        var meal = await MealAsync(restaurantUserId);
        var order = await OrderAsync(donorId, meal);
        await PayAsync(donorId, order.Id);
        var ready = await Flow().Orders.MarkReadyAsync(restaurantUserId, order.Id);
        if (!ready.Succeeded)
            throw new InvalidOperationException(ready.ErrorCode);
        await ShiftOrderAsync(order.Id, TimeSpan.FromMinutes(-4));
        return (donorId, restaurantUserId, order.Id);
    }

    // Provider accepts and picks up; returns the delivery id.
    public async Task<int> PickedUpAsync(int providerUserId, int orderId)
    {
        var accepted = await Flow().Deliveries.AcceptAsync(providerUserId, orderId, new AcceptOrderRequest());
        if (!accepted.Succeeded)
            throw new InvalidOperationException(accepted.ErrorCode);
        var restaurantUserId = (await LoadOrderAsync(orderId)).Restaurant.UserId;
        var picked = await Flow().Deliveries.ConfirmHandoverAsync(restaurantUserId, orderId);
        if (!picked.Succeeded)
            throw new InvalidOperationException(picked.ErrorCode);
        return accepted.Data.Id;
    }

    // Picks up, uploads the photo (hidden, NeedsReview) and returns the proof id.
    public async Task<int> DeliveredAsync(int providerUserId, int orderId)
    {
        var deliveryId = await PickedUpAsync(providerUserId, orderId);
        var token = await Flow().Deliveries.IssueCaptureTokenAsync(providerUserId, deliveryId);
        var uploaded = await Flow().Deliveries.UploadProofAsync(providerUserId, deliveryId,
            new UploadProofRequest { CaptureToken = token.Data!.CaptureToken }, FakeFileStorage.Jpeg());
        if (!uploaded.Succeeded)
            throw new InvalidOperationException(uploaded.ErrorCode);
        return uploaded.Data!.Id;
    }

    // Delivered and the photo approved by the admin (visible to the donor).
    public async Task<int> ApprovedAsync(int providerUserId, int orderId)
    {
        var proofId = await DeliveredAsync(providerUserId, orderId);
        var reviewed = await Flow().Proofs.ReviewAsync(await AdminAsync(), proofId,
            new FeedForward.BLL.DTOs.Proofs.ReviewProofRequest { Status = ProofStatus.ApprovedByAdmin });
        if (!reviewed.Succeeded)
            throw new InvalidOperationException(reviewed.ErrorCode);
        return proofId;
    }

    // Moves the order's StatusChangedAt (and its delivery times) back in time, to test timers and offer waves.
    public async Task ShiftOrderAsync(int orderId, TimeSpan by)
    {
        using var context = _services.NewContext();
        var order = await context.Orders.Include(o => o.Deliveries).SingleAsync(o => o.Id == orderId);
        order.StatusChangedAt += by;
        foreach (var delivery in order.Deliveries)
        {
            delivery.AssignedAt += by;
            if (delivery.PickedUpAt.HasValue)
                delivery.PickedUpAt += by;
        }
        await context.SaveChangesAsync();
    }

    public async Task<FeedForward.DAL.Entities.Order> LoadOrderAsync(int orderId)
    {
        using var context = _services.NewContext();
        return await context.Orders.AsNoTracking()
            .Include(o => o.Restaurant)
            .Include(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(o => o.Deliveries)
            .SingleAsync(o => o.Id == orderId);
    }

    public async Task<int> LoadMealQuantityAsync(int mealId)
    {
        using var context = _services.NewContext();
        return (await context.Meals.AsNoTracking().SingleAsync(m => m.Id == mealId)).QuantityAvailable;
    }
}
