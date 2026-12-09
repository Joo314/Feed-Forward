using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Interfaces;

public interface IOtpService
{
    Task<ServiceResult> SendAsync(User user, OtpPurpose purpose);

    // On success the code is marked used but not saved: the caller saves it with its own change.
    Task<ServiceResult> VerifyAsync(User user, OtpPurpose purpose, string code);
}
