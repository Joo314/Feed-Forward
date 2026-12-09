using FeedForward.BLL.Errors;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.API.Middleware;

// Last safety net: any exception becomes ProblemDetails. Exception details only in Development;
// production users never see stack traces or messages from the database or external services.
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict on {Path}", context.Request.Path);
            if (!context.Response.HasStarted)
                await ApiProblem.WriteAsync(context, ApiProblem.Create(context, StatusCodes.Status409Conflict, ErrorCodes.ConcurrencyConflict));
        }
        catch (Exception ex)
        {
            var problem = ApiProblem.Create(context, StatusCodes.Status500InternalServerError, ErrorCodes.InternalError);
            _logger.LogError(ex, "Unhandled exception, traceId {TraceId}", problem.Extensions["traceId"]);

            if (context.Response.HasStarted)
                throw;

            if (_environment.IsDevelopment())
            {
                problem.Detail = ex.Message;
                problem.Extensions["exception"] = new { type = ex.GetType().FullName, message = ex.Message, stackTrace = ex.StackTrace };
            }

            await ApiProblem.WriteAsync(context, problem);
        }
    }
}
