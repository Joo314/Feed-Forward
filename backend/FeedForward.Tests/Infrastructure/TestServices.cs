using FeedForward.API.Auth;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Services;
using FeedForward.DAL;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace FeedForward.Tests.Infrastructure;

// Builds the real services over a context, the way DI does for one request.
public class TestServices
{
    public static readonly JwtSettings Jwt = new() { Key = "test-signing-key-that-is-long-enough-1234567890" };
    public static readonly AuthSettings Auth = new();

    private readonly TestDatabase _database;

    public TestServices(TestDatabase database) => _database = database;

    public FakeEmailSender Email { get; } = new();

    public PasswordHasher<User> Hasher { get; } = new();

    public AppDbContext NewContext() => _database.NewContext();

    public AuthService AuthService(AppDbContext context) => new(
        new UserRepository(context),
        new RefreshTokenRepository(context),
        Otp(context),
        Hasher,
        new JwtAccessTokenFactory(Jwt),
        new AdminRegistrationSettings { Code = TestData.AdminCode },
        Auth);

    public AuthService AuthService() => AuthService(NewContext());

    public OtpService Otp(AppDbContext context) => new(new EmailOtpRepository(context), Email, Auth);

    public AccountReviewService AccountReview()
    {
        var context = NewContext();
        return new AccountReviewService(new UserRepository(context), new RefreshTokenRepository(context), new NotificationService(new NotificationRepository(context), new DeviceTokenRepository(context), new FeedForward.BLL.Helpers.NotificationOutbox()));
    }

    public RestaurantService Restaurants() => new(new RestaurantRepository(NewContext()));

    public DeliveryProviderService Providers() => new(new DeliveryProviderRepository(NewContext()));

    public SeedService Seed(AppDbContext context, SeedAdminSettings admin) => new(
        new UserRepository(context),
        new GenericRepository<FeeSetting>(context),
        new GenericRepository<RecommendationSetting>(context),
        new GenericRepository<Area>(context),
        new GenericRepository<ModelVersion>(context),
        new SeedRepository(context),
        Hasher,
        admin,
        NullLogger<SeedService>.Instance);

    // Registers, verifies the phone and returns the new user id.
    public async Task<int> RegisterVerifiedAsync(RegisterUserRequest request)
    {
        var registered = await AuthService().RegisterAsync(request);
        if (!registered.Succeeded)
            throw new InvalidOperationException(registered.ErrorCode);

        var verified = await AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = Email.LastCodeFor(request.Email) });
        if (!verified.Succeeded)
            throw new InvalidOperationException(verified.ErrorCode);

        return registered.Data!.UserId;
    }
}
