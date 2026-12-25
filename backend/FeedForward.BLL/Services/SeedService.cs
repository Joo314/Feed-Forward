using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace FeedForward.BLL.Services;

// S2 seed: first admin (from User Secrets), first FeeSetting and RecommendationSetting, the Areas list and one
// rule-based ModelVersion per AI part. Adds only what is missing, so it is safe on every start.
public class SeedService : ISeedService
{
    private readonly IUserRepository _userRepository;
    private readonly IGenericRepository<FeeSetting> _feeSettingRepository;
    private readonly IGenericRepository<RecommendationSetting> _recommendationSettingRepository;
    private readonly IGenericRepository<Area> _areaRepository;
    private readonly IGenericRepository<ModelVersion> _modelVersionRepository;
    private readonly ISeedRepository _seedRepository;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly SeedAdminSettings _adminSettings;
    private readonly ILogger<SeedService> _logger;

    public SeedService(
        IUserRepository userRepository,
        IGenericRepository<FeeSetting> feeSettingRepository,
        IGenericRepository<RecommendationSetting> recommendationSettingRepository,
        IGenericRepository<Area> areaRepository,
        IGenericRepository<ModelVersion> modelVersionRepository,
        ISeedRepository seedRepository,
        IPasswordHasher<User> passwordHasher,
        SeedAdminSettings adminSettings,
        ILogger<SeedService> logger)
    {
        _userRepository = userRepository;
        _feeSettingRepository = feeSettingRepository;
        _recommendationSettingRepository = recommendationSettingRepository;
        _areaRepository = areaRepository;
        _modelVersionRepository = modelVersionRepository;
        _seedRepository = seedRepository;
        _passwordHasher = passwordHasher;
        _adminSettings = adminSettings;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        var now = DateTimeOffset.UtcNow;

        await SeedAdminAsync(now);

        // BR-04 seed: 10 / 0 (the platform takes nothing) / 2.75 / 3.00 / 3 / 10 / 15 / 30 / 60.
        if (!await _seedRepository.AnyFeeSettingAsync())
        {
            _feeSettingRepository.Add(new FeeSetting
            {
                DeliveryPercent = 10.00m,
                PlatformPercent = 0m,
                GatewayPercent = 2.7500m,
                GatewayFixed = 3.00m,
                // Delivery by distance: 15 points + 5 per road km, between 20 and 80 points, 1 point = 1 EGP.
                DeliveryBasePoints = 15,
                DeliveryPointsPerKm = 5.00m,
                DeliveryMinPoints = 20,
                DeliveryMaxPoints = 80,
                PointValue = 1.00m,
                MaxReassignAttempts = 3,
                PaymentTimeoutMin = 10,
                AcceptTimeoutMin = 15,
                PickupTimeoutMin = 30,
                DeliveryTimeoutMin = 60,
                EffectiveFrom = now
            });
        }

        // BR-13 seed: 0.5 / 0.3 / 0.2 / 0.30 / 10 / 45 / 15 / 240 / 0.02 / 5 / 3 / 2000.
        if (!await _seedRepository.AnyRecommendationSettingAsync())
        {
            _recommendationSettingRepository.Add(new RecommendationSetting
            {
                SwingCost = 0.500m,
                SwingArea = 0.300m,
                SwingUrgency = 0.200m,
                SavingsRange = 0.300m,
                AreaRadiusKm = 10.00m,
                MinLeadMinutes = 45,
                MinOverlapMinutes = 15,
                UrgencyHorizonMinutes = 240,
                TieEpsilon = 0.020m,
                TopK = 5,
                MaxRestaurantsPerDonation = 3,
                OptimizerTimeLimitMs = 2000,
                EffectiveFrom = now
            });
        }

        if (!await _seedRepository.AnyAreaAsync())
        {
            foreach (var area in CairoGizaAreas())
                _areaRepository.Add(area);
        }

        // One rule-based version per AI part (FR-31): every AI output can point to a version from day one.
        foreach (var type in Enum.GetValues<ModelType>())
        {
            if (await _seedRepository.AnyModelVersionAsync(type))
                continue;

            _modelVersionRepository.Add(new ModelVersion
            {
                ModelType = type,
                Version = "0.1.0-rules",
                ArtifactUri = "rules://baseline",
                TrainingPeriod = "none",
                Metrics = "{}",
                ActivatedAt = now
            });
        }

        await _userRepository.SaveChangesAsync();
    }

    private async Task SeedAdminAsync(DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(_adminSettings.Email))
        {
            _logger.LogInformation("Seed: no SeedAdmin:Email in User Secrets, no administrator seeded.");
            return;
        }

        var email = _adminSettings.Email.Trim().ToLowerInvariant();
        if (await _userRepository.EmailExistsAsync(email))
            return;

        var phone = _adminSettings.Phone.Trim();
        if (!Regex.IsMatch(phone, InputRules.PhonePattern) || !Regex.IsMatch(_adminSettings.Password, InputRules.PasswordPattern))
        {
            _logger.LogWarning("Seed: SeedAdmin phone or password does not follow BR-12, no administrator seeded.");
            return;
        }

        if (await _userRepository.PhoneExistsAsync(phone))
        {
            _logger.LogWarning("Seed: SeedAdmin phone is already used, no administrator seeded.");
            return;
        }

        var admin = new User
        {
            Name = _adminSettings.Name.Trim(),
            Email = email,
            Phone = phone,
            Role = UserRole.Admin,
            IsEmailVerified = true,
            IsActive = true,
            CreatedAt = now
        };
        admin.PasswordHash = _passwordHasher.HashPassword(admin, _adminSettings.Password);
        _userRepository.Add(admin);
    }

    // Areas a donor may prefer (FR-22.4): Cairo and Giza, centre coordinates.
    private static IEnumerable<Area> CairoGizaAreas() => new[]
    {
        NewArea("المعادي", "Maadi", 29.960200m, 31.256900m),
        NewArea("مدينة نصر", "Nasr City", 30.056600m, 31.330100m),
        NewArea("مصر الجديدة", "Heliopolis", 30.091100m, 31.322500m),
        NewArea("وسط البلد", "Downtown", 30.044400m, 31.235700m),
        NewArea("الزمالك", "Zamalek", 30.060900m, 31.219400m),
        NewArea("الدقي", "Dokki", 30.038400m, 31.212000m),
        NewArea("المهندسين", "Mohandessin", 30.056100m, 31.200100m),
        NewArea("العجوزة", "Agouza", 30.053000m, 31.211000m),
        NewArea("الهرم", "Haram", 29.992800m, 31.155000m),
        NewArea("فيصل", "Faisal", 30.007000m, 31.172000m),
        NewArea("السادس من أكتوبر", "6th of October", 29.950000m, 30.925000m),
        NewArea("الشيخ زايد", "Sheikh Zayed", 30.039400m, 30.983700m),
        NewArea("التجمع الخامس", "Fifth Settlement", 30.007400m, 31.491300m),
        NewArea("شبرا", "Shubra", 30.092800m, 31.244200m),
        NewArea("حلوان", "Helwan", 29.841400m, 31.300800m),
        NewArea("المقطم", "Mokattam", 30.018900m, 31.299600m)
    };

    private static Area NewArea(string nameAr, string nameEn, decimal latitude, decimal longitude) =>
        new() { NameAr = nameAr, NameEn = nameEn, Latitude = latitude, Longitude = longitude, IsActive = true };
}
