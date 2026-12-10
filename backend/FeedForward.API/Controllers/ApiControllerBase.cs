using FeedForward.API.Auth;
using FeedForward.API.Middleware;
using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    // The user id always comes from the token, never from the body or the route (no IDOR).
    protected int CurrentUserId => int.Parse(User.FindFirst(AppClaims.UserId)!.Value);

    protected UserRole CurrentRole => Enum.Parse<UserRole>(User.FindFirst(AppClaims.Role)!.Value);

    protected ObjectResult Failure(ServiceResult result) => ApiProblem.FromServiceResult(HttpContext, result);

    protected IActionResult OkOrFailure<T>(ServiceResult<T> result) => result.Succeeded ? Ok(result.Data) : Failure(result);

    protected IActionResult NoContentOrFailure(ServiceResult result) => result.Succeeded ? NoContent() : Failure(result);

    // The BLL never sees IFormFile.
    protected static FileUpload? ToUpload(IFormFile? file) =>
        file == null ? null : new FileUpload(file.OpenReadStream(), file.FileName, file.Length);
}
