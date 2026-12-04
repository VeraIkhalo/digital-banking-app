using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DigitalBanking.Api.Filters;

/// <summary>
/// Runs before every controller action. For each action argument, if a FluentValidation
/// IValidator&lt;T&gt; is registered for its type, validate it and short-circuit with a
/// 400 ValidationProblemDetails on failure. Controllers and services therefore always
/// receive input that has already passed validation.
/// </summary>
public class FluentValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (services.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(
                new ValidationContext<object>(argument), context.HttpContext.RequestAborted);

            if (!result.IsValid)
            {
                foreach (var error in result.Errors)
                    context.ModelState.AddModelError(error.PropertyName, error.ErrorMessage);

                // Same shape ASP.NET uses for its own model-binding errors -> one consistent format.
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "One or more validation errors occurred."
                };
                context.Result = new BadRequestObjectResult(problem);
                return;
            }
        }

        await next();
    }
}
