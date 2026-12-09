using System.Text;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FeedForward.API.Auth;

// FR-01.3: access token, 15 minutes, with the user id and role claims (HMAC-SHA256).
public class JwtAccessTokenFactory : IAccessTokenFactory
{
    private readonly JwtSettings _settings;
    private readonly JsonWebTokenHandler _handler = new();

    public JwtAccessTokenFactory(JwtSettings settings) => _settings = settings;

    public AccessToken Create(User user)
    {
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddMinutes(_settings.AccessTokenMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key));

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [AppClaims.UserId] = user.Id.ToString(),
                [AppClaims.Role] = user.Role.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N")
            }
        });

        return new AccessToken(token, expiresAt);
    }
}
