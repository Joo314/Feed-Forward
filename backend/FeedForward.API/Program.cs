using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FeedForward.API.Auth;
using FeedForward.API.Filters;
using FeedForward.API.Middleware;
using FeedForward.API.Workers;
using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Devices;
using FeedForward.BLL.DTOs.Funds;
using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.DTOs.Reports;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Donations;
using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Services;
using FeedForward.BLL.Validators;
using FeedForward.DAL;
using FeedForward.DAL.Entities;
using FeedForward.DAL.External.Ai;
using FeedForward.DAL.External.Email;
using FeedForward.DAL.External.Payments;
using FeedForward.DAL.External.Payouts;
using FeedForward.DAL.External.Push;
using FeedForward.DAL.External.Storage;
using FeedForward.DAL.Repositories;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Database: SQL Server (LocalDB in development), "DefaultConnection" in appsettings.json ----------
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(config.GetConnectionString("DefaultConnection")));

// ---------- Settings (Singleton). Secrets only in User Secrets: Jwt:Key, AdminRegistration:Code, SeedAdmin:* ----------
var jwtSettings = config.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
if (string.IsNullOrWhiteSpace(jwtSettings.Key) || jwtSettings.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 characters. Set it with: dotnet user-secrets set \"Jwt:Key\" \"<random 64 characters>\"");

builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton(config.GetSection("Auth").Get<AuthSettings>() ?? new AuthSettings());
builder.Services.AddSingleton(config.GetSection("AdminRegistration").Get<AdminRegistrationSettings>() ?? new AdminRegistrationSettings());
builder.Services.AddSingleton(config.GetSection("SeedAdmin").Get<SeedAdminSettings>() ?? new SeedAdminSettings());
builder.Services.AddSingleton(config.GetSection("Offers").Get<OfferSettings>() ?? new OfferSettings());
builder.Services.AddSingleton(config.GetSection("Proofs").Get<ProofSettings>() ?? new ProofSettings());
builder.Services.AddSingleton(config.GetSection("Meals").Get<MealSettings>() ?? new MealSettings());

// ---------- Repositories (DAL): data access only, Scoped like the DbContext they share. No Unit of Work. ----------
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRestaurantRepository, RestaurantRepository>();
builder.Services.AddScoped<IDeliveryProviderRepository, DeliveryProviderRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IEmailOtpRepository, EmailOtpRepository>();
builder.Services.AddScoped<ISeedRepository, SeedRepository>();
builder.Services.AddScoped<IHealthRepository, HealthRepository>();
builder.Services.AddScoped<IMealRepository, MealRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IDeliveryRepository, DeliveryRepository>();
builder.Services.AddScoped<IHandoverProofRepository, HandoverProofRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IDeliveryRiskRepository, DeliveryRiskRepository>();
builder.Services.AddScoped<ISettingsRepository, SettingsRepository>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddScoped<IDeviceTokenRepository, DeviceTokenRepository>();
builder.Services.AddScoped<ILedgerRepository, LedgerRepository>();
builder.Services.AddScoped<IAreaRepository, AreaRepository>();
builder.Services.AddScoped<IPayoutRepository, PayoutRepository>();
builder.Services.AddScoped<IModelVersionRepository, ModelVersionRepository>();

// ---------- External services (DAL/External). OTP codes by email: Gmail SMTP (free). ----------
var smtpSettings = config.GetSection("Smtp").Get<SmtpSettings>() ?? new SmtpSettings();
builder.Services.AddSingleton(smtpSettings);
if (smtpSettings.IsConfigured)
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
else if (builder.Environment.IsDevelopment())
    builder.Services.AddScoped<IEmailSender, LogEmailSender>();
else
    throw new InvalidOperationException("Smtp:Username and Smtp:Password are required outside Development.");

// Paymob (test mode) and Cloudinary (free plan). Without keys the app still starts: payment / upload answer 503
// SERVICE_UNAVAILABLE until the keys are set in User Secrets (see README).
var paymobSettings = config.GetSection("Paymob").Get<PaymobSettings>() ?? new PaymobSettings();
builder.Services.AddSingleton(paymobSettings);
builder.Services.AddHttpClient<IPaymentGateway, PaymobGateway>(client => client.Timeout = TimeSpan.FromSeconds(20));
var cloudinarySettings = config.GetSection("Cloudinary").Get<CloudinarySettings>() ?? new CloudinarySettings();
builder.Services.AddSingleton(cloudinarySettings);
builder.Services.AddSingleton<IFileStorage, CloudinaryStorage>();
// Paymob Payouts (BR-21): credentials come from Paymob after they enable the service; until then payouts wait as Pending.
var payoutSettings = config.GetSection("PaymobPayouts").Get<PaymobPayoutSettings>() ?? new PaymobPayoutSettings();
builder.Services.AddSingleton(payoutSettings);
builder.Services.AddHttpClient<IPayoutGateway, PaymobPayoutGateway>(client => client.Timeout = TimeSpan.FromSeconds(30));
// Firebase Cloud Messaging (FR-20.1): Fcm:CredentialsPath = the service-account JSON outside the repo.
builder.Services.AddSingleton(config.GetSection("Fcm").Get<FcmSettings>() ?? new FcmSettings());
builder.Services.AddSingleton<IPushSender, FcmPushSender>();

// AI service (ai_service/, FastAPI). Without AI_BASE_URL and AI_API_KEY every AI part uses its fallback (BR-19).
var aiSettings = new AiSettings { BaseUrl = config["AI_BASE_URL"] ?? string.Empty, ApiKey = config["AI_API_KEY"] ?? string.Empty };
builder.Services.AddSingleton(aiSettings);
builder.Services.AddHttpClient<IAiProofClient, AiProofClient>(client => client.Timeout = TimeSpan.FromSeconds(aiSettings.ProofTimeoutSeconds));
builder.Services.AddHttpClient<IAiRecommendationClient, AiRecommendationClient>(client => client.Timeout = TimeSpan.FromSeconds(aiSettings.TimeoutSeconds));
builder.Services.AddHttpClient<IAiOptimizationClient, AiOptimizationClient>(client => client.Timeout = TimeSpan.FromSeconds(aiSettings.TimeoutSeconds));
builder.Services.AddHttpClient<IAiModelClient, AiModelClient>(client => client.Timeout = TimeSpan.FromSeconds(aiSettings.TimeoutSeconds));

// ---------- Business services (BLL) ----------
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IAccountReviewService, AccountReviewService>();
builder.Services.AddScoped<IRestaurantService, RestaurantService>();
builder.Services.AddScoped<IDeliveryProviderService, DeliveryProviderService>();
builder.Services.AddScoped<IHealthService, HealthService>();
builder.Services.AddScoped<ISeedService, SeedService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IMealService, MealService>();
builder.Services.AddScoped<IOfferService, OfferService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IDonationService, DonationService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IModelVersionService, ModelVersionService>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddScoped<IProofReviewService, ProofReviewService>();
builder.Services.AddScoped<IDeliveryService, DeliveryService>();
builder.Services.AddScoped<IOrderTimerService, OrderTimerService>();
builder.Services.AddHostedService<OrderTimerWorker>();
builder.Services.AddSingleton<NotificationOutbox>();
builder.Services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
builder.Services.AddHostedService<NotificationDispatchWorker>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<IAdminMonitoringService, AdminMonitoringService>();
builder.Services.AddScoped<ILedgerService, LedgerService>();
builder.Services.AddScoped<IRestaurantDonationService, RestaurantDonationService>();
builder.Services.AddScoped<IPayoutService, PayoutService>();
builder.Services.AddHostedService<PayoutWorker>();

// ---------- Validators (FluentValidation, one per request DTO; run by ValidationFilter) ----------
builder.Services.AddSingleton<IValidator<RegisterUserRequest>, RegisterUserRequestValidator>();
builder.Services.AddSingleton<IValidator<SettlePayeeRequest>, SettlePayeeRequestValidator>();
builder.Services.AddSingleton<IValidator<ResendOtpRequest>, ResendOtpRequestValidator>();
builder.Services.AddSingleton<IValidator<VerifyEmailRequest>, VerifyEmailRequestValidator>();
builder.Services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();
builder.Services.AddSingleton<IValidator<ForgotPasswordRequest>, ForgotPasswordRequestValidator>();
builder.Services.AddSingleton<IValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();
builder.Services.AddSingleton<IValidator<ChangePasswordRequest>, ChangePasswordRequestValidator>();
builder.Services.AddSingleton<IValidator<ListAccountsRequest>, ListAccountsRequestValidator>();
builder.Services.AddSingleton<IValidator<UpdateAccountStatusRequest>, UpdateAccountStatusRequestValidator>();
builder.Services.AddSingleton<IValidator<UpdateRestaurantRequest>, UpdateRestaurantRequestValidator>();
builder.Services.AddSingleton<IValidator<UpdateDeliveryProviderRequest>, UpdateDeliveryProviderRequestValidator>();
builder.Services.AddSingleton<IValidator<PageRequest>, PageRequestValidator>();
builder.Services.AddSingleton<IValidator<CreateMealRequest>, CreateMealRequestValidator>();
builder.Services.AddSingleton<IValidator<UpdateMealRequest>, UpdateMealRequestValidator>();
builder.Services.AddSingleton<IValidator<ListMealsRequest>, ListMealsRequestValidator>();
builder.Services.AddSingleton<IValidator<ListMyMealsRequest>, ListMyMealsRequestValidator>();
builder.Services.AddSingleton<IValidator<PlaceOrderRequest>, PlaceOrderRequestValidator>();
builder.Services.AddSingleton<IValidator<ListOrdersRequest>, ListOrdersRequestValidator>();
builder.Services.AddSingleton<IValidator<AcceptOrderRequest>, AcceptOrderRequestValidator>();
builder.Services.AddSingleton<IValidator<ListDeliveriesRequest>, ListDeliveriesRequestValidator>();
builder.Services.AddSingleton<IValidator<UploadProofRequest>, UploadProofRequestValidator>();
builder.Services.AddSingleton<IValidator<ListProofsRequest>, ListProofsRequestValidator>();
builder.Services.AddSingleton<IValidator<ReviewProofRequest>, ReviewProofRequestValidator>();
builder.Services.AddSingleton<IValidator<RegisterDeviceRequest>, RegisterDeviceRequestValidator>();
builder.Services.AddSingleton<IValidator<CreateReportRequest>, CreateReportRequestValidator>();
builder.Services.AddSingleton<IValidator<ListReportsRequest>, ListReportsRequestValidator>();
builder.Services.AddSingleton<IValidator<DecideReportRequest>, DecideReportRequestValidator>();
builder.Services.AddSingleton<IValidator<FeeSettingsRequest>, FeeSettingsRequestValidator>();
builder.Services.AddSingleton<IValidator<RecommendationSettingsRequest>, RecommendationSettingsRequestValidator>();
builder.Services.AddSingleton<IValidator<ListAdminOrdersRequest>, ListAdminOrdersRequestValidator>();
builder.Services.AddSingleton<IValidator<UpdateProviderFlagRequest>, UpdateProviderFlagRequestValidator>();
builder.Services.AddSingleton<IValidator<AreaRequest>, AreaRequestValidator>();
builder.Services.AddSingleton<IValidator<ListAreasRequest>, ListAreasRequestValidator>();
builder.Services.AddSingleton<IValidator<ListRestaurantsRequest>, ListRestaurantsRequestValidator>();
builder.Services.AddSingleton<IValidator<CreateRestaurantDonationRequest>, CreateRestaurantDonationRequestValidator>();
builder.Services.AddSingleton<IValidator<ListLedgerRequest>, ListLedgerRequestValidator>();
builder.Services.AddSingleton<IValidator<PlaceRestaurantOrderRequest>, PlaceRestaurantOrderRequestValidator>();
builder.Services.AddSingleton<IValidator<UpdatePayoutWalletRequest>, UpdatePayoutWalletRequestValidator>();
builder.Services.AddSingleton<IValidator<ListPayoutsRequest>, ListPayoutsRequestValidator>();
builder.Services.AddSingleton<IValidator<GetRecommendationsRequest>, GetRecommendationsRequestValidator>();
builder.Services.AddSingleton<IValidator<PlaceDonationRequest>, PlaceDonationRequestValidator>();

// ---------- Controllers: camelCase JSON, enums as PascalCase strings, every error as ProblemDetails ----------
builder.Services.AddScoped<ValidationFilter>();
builder.Services.AddControllers(options => options.Filters.AddService<ValidationFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
    {
        // Model binding errors (bad JSON, unknown enum value) use the same shape as validator errors.
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(e => e.Value?.Errors.Count > 0)
                .ToDictionary(
                    e => string.IsNullOrEmpty(e.Key) ? "body" : char.ToLowerInvariant(e.Key.TrimStart('$', '.')[0]) + e.Key.TrimStart('$', '.')[1..],
                    _ => new[] { ErrorCodes.InvalidValue });
            return ApiProblem.ToResult(ApiProblem.Create(context.HttpContext, StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, errors));
        };
    });

// ---------- Authentication: JWT bearer (access token 15 min). 401 / 403 as ProblemDetails. ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AppClaims.UserId,
            RoleClaimType = AppClaims.Role
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                await ApiProblem.WriteAsync(context.HttpContext,
                    ApiProblem.Create(context.HttpContext, StatusCodes.Status401Unauthorized, ErrorCodes.Unauthenticated));
            },
            OnForbidden = context => ApiProblem.WriteAsync(context.HttpContext,
                ApiProblem.Create(context.HttpContext, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden))
        };
    });
builder.Services.AddAuthorization();

// ---------- Rate limit on /auth (429 RATE_LIMITED with Retry-After) ----------
var authPermitPerMinute = config.GetValue("RateLimiting:AuthPermitPerMinute", 10);
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(RateLimitPolicies.Auth, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await ApiProblem.WriteAsync(context.HttpContext,
            ApiProblem.Create(context.HttpContext, StatusCodes.Status429TooManyRequests, ErrorCodes.RateLimited));
    };
});

// ---------- CORS: the React app (cookies allowed for the refresh token) ----------
var allowedOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// ---------- Swagger with the "Authorize" button for the bearer token ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Feed Forward API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the accessToken from /api/v1/auth/login."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ---------- S2 seed: base data, safe on every start ----------
using (var scope = app.Services.CreateScope())
{
    try
    {
        await scope.ServiceProvider.GetRequiredService<ISeedService>().SeedAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Seed failed. Is the database created? Run: dotnet ef database update --project FeedForward.DAL --startup-project FeedForward.API");
    }
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

// Unknown routes and wrong methods get the same ProblemDetails shape.
app.UseStatusCodePages(async context =>
{
    var http = context.HttpContext;
    var code = http.Response.StatusCode == StatusCodes.Status404NotFound ? ErrorCodes.NotFound : ErrorCodes.InvalidState;
    await ApiProblem.WriteAsync(http, ApiProblem.Create(http, http.Response.StatusCode, code));
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// In Development the web app calls http://localhost:5031. A redirect to https breaks its CORS preflight.
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Lets the test project reference the API assembly entry point.
public partial class Program { }
