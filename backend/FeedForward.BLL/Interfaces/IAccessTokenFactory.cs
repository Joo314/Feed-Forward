using FeedForward.BLL.DTOs.Auth;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Interfaces;

// Signs the JWT access token (15 min, user id + role claims). Implemented in the API (JwtAccessTokenFactory).
public interface IAccessTokenFactory
{
    AccessToken Create(User user);
}
