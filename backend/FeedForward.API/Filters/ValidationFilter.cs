using FeedForward.API.Middleware;
using FeedForward.BLL.Errors;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FeedForward.API.Filters;

// Runs the FluentValidation validator of every request DTO before the action (NFR-08).
// A failure returns 400 VALIDATION_FAILED with "errors": { field: [ERROR_KEY] }.
public class ValidationFilter : IAsyncActionFilter
{
    private readonly IServiceProvider _services;

    public ValidationFilter(IServiceProvider services) => _services = services;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, List<string>>();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument == null)
                continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (_services.GetService(validatorType) is not IValidator validator)
                continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument));
            foreach (var failure in result.Errors)
            {
                var key = CamelCasePath(failure.PropertyName);
                if (!errors.TryGetValue(key, out var codes))
                    errors[key] = codes = new List<string>();
                if (!codes.Contains(failure.ErrorCode))
                    codes.Add(failure.ErrorCode);
            }
        }

        if (errors.Count > 0)
        {
            var problem = ApiProblem.Create(context.HttpContext, StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed,
                errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            context.Result = ApiProblem.ToResult(problem);
            return;
        }

        await next();
    }

    // "Items[0].Quantity" → "items[0].quantity" (JSON is camelCase).
    private static string CamelCasePath(string path) =>
        string.Join('.', path.Split('.').Select(part => part.Length == 0 ? part : char.ToLowerInvariant(part[0]) + part[1..]));
}
