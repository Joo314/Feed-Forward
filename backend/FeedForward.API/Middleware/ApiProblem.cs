using System.Diagnostics;
using System.Text.Json;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Errors;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Middleware;

// Builds every error response: RFC 7807 ProblemDetails with "code" and "traceId" (joo-api-error-standard).
public static class ApiProblem
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static ProblemDetails Create(HttpContext context, int status, string code, IDictionary<string, string[]>? errors = null, string? detail = null)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.io/{status}",
            Title = TitleFor(status),
            Status = status,
            Detail = detail ?? DetailFor(status),
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;
        if (errors != null)
            problem.Extensions["errors"] = errors;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        return problem;
    }

    // A failed ServiceResult → ProblemDetails with the matching status.
    public static ObjectResult FromServiceResult(HttpContext context, ServiceResult result)
    {
        var status = result.ErrorType switch
        {
            ServiceErrorType.Validation => StatusCodes.Status400BadRequest,
            ServiceErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ServiceErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ServiceErrorType.NotFound => StatusCodes.Status404NotFound,
            ServiceErrorType.Conflict => StatusCodes.Status409Conflict,
            ServiceErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ServiceErrorType.ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        if (result.RetryAfterSeconds.HasValue)
            context.Response.Headers.RetryAfter = result.RetryAfterSeconds.Value.ToString();

        var problem = Create(context, status, result.ErrorCode ?? ErrorCodes.InternalError);
        if (result.Extensions != null)
            foreach (var (key, value) in result.Extensions)
                problem.Extensions[key] = value;

        return ToResult(problem);
    }

    public static ObjectResult ToResult(ProblemDetails problem)
    {
        var result = new ObjectResult(problem) { StatusCode = problem.Status };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    public static async Task WriteAsync(HttpContext context, ProblemDetails problem)
    {
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(problem, JsonOptions, "application/problem+json");
    }

    private static string TitleFor(int status) => status switch
    {
        400 => "Validation failed",
        401 => "Unauthenticated",
        403 => "Forbidden",
        404 => "Not found",
        405 => "Method not allowed",
        409 => "Conflict",
        429 => "Too many requests",
        503 => "Service unavailable",
        _ => "Server error"
    };

    // Generic sentences only: the user sees an Arabic message picked by "code" in the UI.
    private static string DetailFor(int status) => status switch
    {
        400 => "One or more fields are invalid.",
        401 => "Sign in is required.",
        403 => "This action is not allowed.",
        404 => "The resource was not found.",
        409 => "The request conflicts with the current state.",
        429 => "Too many requests. Try again later.",
        503 => "A required service is not available right now. Try again later.",
        _ => "An unexpected error occurred."
    };
}
