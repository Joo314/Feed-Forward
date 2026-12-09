using FeedForward.BLL.DTOs.Auth;
using FeedForward.DAL.Enums;

namespace FeedForward.Tests.Infrastructure;

// Unique emails and phones, so tests in one class can share the database.
public static class TestData
{
    private static int _counter = 1000;

    public const string Password = "pass1234";
    public const string AdminCode = "TEST-ADMIN-CODE";

    public static string NewPhone() => "015" + Interlocked.Increment(ref _counter).ToString("D8");

    public static string NewEmail() => $"user{Guid.NewGuid():N}@test.com";

    public static RegisterUserRequest Donor(string? phone = null, string? email = null) => new()
    {
        Name = "Test Donor",
        Email = email ?? NewEmail(),
        Password = Password,
        Phone = phone ?? NewPhone(),
        Role = UserRole.Donor
    };

    public static RegisterUserRequest Restaurant() => new()
    {
        Name = "Test Owner",
        Email = NewEmail(),
        Password = Password,
        Phone = NewPhone(),
        Role = UserRole.Restaurant,
        RestaurantName = "مطعم الاختبار",
        Address = "شارع 9 المعادي",
        Latitude = 29.96m,
        Longitude = 31.25m
    };

    public static RegisterUserRequest Provider() => new()
    {
        Name = "Test Provider",
        Email = NewEmail(),
        Password = Password,
        Phone = NewPhone(),
        Role = UserRole.DeliveryProvider,
        VehicleType = VehicleType.Motorcycle,
        LocationConsent = true
    };
}
