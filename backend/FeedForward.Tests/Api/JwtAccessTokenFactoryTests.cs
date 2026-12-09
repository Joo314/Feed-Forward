using FeedForward.API.Auth;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FeedForward.Tests.Api;

// FR-01.3: the access token carries the user id and the role, and lives 15 minutes.
public class JwtAccessTokenFactoryTests
{
    [Fact]
    public void Token_ContainsUserIdAndRole_AndExpiresIn15Minutes()
    {
        var factory = new JwtAccessTokenFactory(TestServices.Jwt);

        var token = factory.Create(new User { Id = 42, Role = UserRole.Restaurant });

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.Token);
        Assert.Equal("42", jwt.GetClaim(AppClaims.UserId).Value);
        Assert.Equal("Restaurant", jwt.GetClaim(AppClaims.Role).Value);
        Assert.InRange((token.ExpiresAt - DateTimeOffset.UtcNow).TotalMinutes, 14, 15.1);
    }
}
