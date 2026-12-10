using FeedForward.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// FR-10.2: Paymob transaction callback. Anonymous; the HMAC is checked first. Any handled callback answers 200 so
// Paymob does not resend it; only a bad signature gets 401.
[Route("api/v1/payments")]
public class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(IPaymentService paymentService, ILogger<PaymentsController> logger)
    {
        _paymentService = paymentService;
        _logger = logger;
    }

    [HttpPost("paymob/webhook")]
    [AllowAnonymous]
    [Consumes("application/json")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> PaymobWebhook([FromQuery] string? hmac)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();

        var result = await _paymentService.HandleWebhookAsync(body, hmac);
        if (!result.Succeeded)
            return Failure(result);

        _logger.LogInformation("Paymob webhook handled: {Outcome}.", result.Data);
        return Ok();
    }
}
