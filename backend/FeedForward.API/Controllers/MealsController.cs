using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-05, FR-06 (restaurant), FR-08 (donor browsing).
[Route("api/v1/meals")]
public class MealsController : ApiControllerBase
{
    private readonly IMealService _mealService;

    public MealsController(IMealService mealService) => _mealService = mealService;

    [HttpGet]
    [Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Admin)}")]
    [ProducesResponseType(typeof(PagedResult<MealResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] ListMealsRequest request) => Ok(await _mealService.SearchAvailableAsync(request));

    [HttpGet("{mealId:int}")]
    [Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Admin)}")]
    [ProducesResponseType(typeof(MealResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int mealId) => OkOrFailure(await _mealService.GetAsync(mealId));

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType(typeof(MealResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromForm] CreateMealRequest request, IFormFile? image)
    {
        var result = await _mealService.CreateAsync(CurrentUserId, request, ToUpload(image));
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { mealId = result.Data!.Id }, result.Data) : Failure(result);
    }

    [HttpPut("{mealId:int}")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType(typeof(MealResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int mealId, [FromForm] UpdateMealRequest request, IFormFile? image) =>
        OkOrFailure(await _mealService.UpdateAsync(CurrentUserId, mealId, request, ToUpload(image)));

    [HttpDelete("{mealId:int}")]
    [Authorize(Roles = nameof(UserRole.Restaurant))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Withdraw(int mealId) => NoContentOrFailure(await _mealService.WithdrawAsync(CurrentUserId, mealId));
}
