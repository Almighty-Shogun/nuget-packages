using Microsoft.AspNetCore.Mvc.Filters;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates MVC action arguments before invoking the controller action.
/// </summary>
///
/// <param name="requestValidator">The request validator.</param>
/// <param name="responseWriter">The validation error response writer.</param>
///
/// <remarks>
/// Registered globally through the validation service registration.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class RequestValidationFilter(
    RequestValidator requestValidator,
    ValidationResponseWriter responseWriter
) : IAsyncActionFilter
{
    /// <summary>
    /// Validates action arguments and short-circuits on the first invalid argument.
    /// </summary>
    ///
    /// <param name="context">The action execution context.</param>
    /// <param name="next">The next delegate in the action filter pipeline.</param>
    ///
    /// <returns>A task representing the filter operation.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (object? argument in context.ActionArguments.Values)
        {
            ValidationBag errors = await requestValidator.ValidateAsync(argument, context.HttpContext.RequestAborted);

            if (!errors.HasErrors) continue;

            context.Result = responseWriter.CreateResult(errors);

            return;
        }

        await next();
    }
}
