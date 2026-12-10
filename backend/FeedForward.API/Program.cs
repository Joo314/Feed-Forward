using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FeedForward.API.Auth;
using FeedForward.API.Filters;
using FeedForward.API.Middleware;
using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Services;
using FeedForward.BLL.Validators;
using FeedForward.DAL;
using FeedForward.DAL.Entities;
using FeedForward.DAL.External.Email;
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

// ---------- Repositories (DAL): data access only, Scoped like the DbContext they share. No Unit of Work. ----------
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRestaurantRepository, RestaurantRepository>();
builder.Services.AddScoped<IDeliveryProviderRepository, DeliveryProviderRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IEmailOtpRepository, EmailOtpRepository>();
builder.Services.AddScoped<ISeedRepository, SeedRepository>();
builder.Services.AddScoped<IHealthRepository, HealthRepository>();

// ---------- External services (DAL/External). OTP codes by email: Gmail SMTP (free). ----------
var smtpSettings = config.GetSection("Smtp").Get<SmtpSettings>() ?? new SmtpSettings();
builder.Services.AddSingleton(smtpSettings);
if (smtpSettings.IsConfigured)
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
else if (builder.Environment.IsDevelopment())
    builder.Services.AddScoped<IEmailSender, LogEmailSender>();
else
    throw new InvalidOperationException("Smtp:Username and Smtp:Password are required outside Development.");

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

// ---------- Validators (FluentValidation, one per request DTO; run by ValidationFilter) ----------
builder.Services.AddSingleton<IValidator<RegisterUserRequest>, RegisterUserRequestValidator>();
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

app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Lets the test project reference the API assembly entry point.
public partial class Program { }
