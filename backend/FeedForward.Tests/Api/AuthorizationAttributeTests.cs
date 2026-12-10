using System.Reflection;
using FeedForward.API.Controllers;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace FeedForward.Tests.Api;

// FR-03 / NFR-02: every action is either [Authorize] (with roles where the endpoint belongs to one role)
// or explicitly [AllowAnonymous]; nothing is open by accident.
public class AuthorizationAttributeTests
{
    private static readonly string[] AnonymousAllowed =
    {
        "Register", "ResendOtp", "VerifyEmail", "Login", "Refresh", "Logout", "ForgotPassword", "ResetPassword", "Get", "PaymobWebhook"
    };

    public static IEnumerable<object[]> Actions() =>
        typeof(ApiControllerBase).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ControllerBase)) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
                .Select(m => new object[] { t.Name, m.Name }));

    [Theory]
    [MemberData(nameof(Actions))]
    public void Every_action_is_protected_or_explicitly_anonymous(string controllerName, string actionName)
    {
        var controller = typeof(ApiControllerBase).Assembly.GetTypes().Single(t => t.Name == controllerName);
        var action = controller.GetMethod(actionName)!;

        var anonymous = action.GetCustomAttribute<AllowAnonymousAttribute>() != null;
        var authorized = action.GetCustomAttribute<AuthorizeAttribute>() != null || controller.GetCustomAttribute<AuthorizeAttribute>() != null;

        Assert.True(anonymous || authorized, $"{controllerName}.{actionName} has no [Authorize] or [AllowAnonymous].");
        if (anonymous)
            Assert.Contains(actionName, AnonymousAllowed);
    }

    [Fact]
    public void Admin_endpoints_need_the_Admin_role()
    {
        var attribute = typeof(AdminAccountsController).GetCustomAttribute<AuthorizeAttribute>()!;
        Assert.Equal(nameof(UserRole.Admin), attribute.Roles);
    }

    [Theory]
    [InlineData(typeof(RestaurantsController), nameof(UserRole.Restaurant))]
    [InlineData(typeof(ProvidersController), nameof(UserRole.DeliveryProvider))]
    public void Profile_endpoints_need_their_own_role(Type controller, string role)
    {
        // Every "me/..." action belongs to the profile's own role; the others (restaurant list, donate) are for donors.
        foreach (var action in controller.GetMethods().Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any()))
        {
            var template = action.GetCustomAttribute<HttpMethodAttribute>()!.Template ?? string.Empty;
            var expected = template.StartsWith("me") ? role : nameof(UserRole.Donor);
            Assert.Equal(expected, action.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        }
    }
}
