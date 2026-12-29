using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates minimal API endpoint arguments before invoking the handler.
/// </summary>
///
/// <param name="requestValidator">The request validator.</param>
/// <param name="responseWriter">The validation error response writer.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class EndpointValidationFilter(
    RequestValidator requestValidator,
    ValidationResponseWriter responseWriter
) : IEndpointFilter
{
    /// <summary>
    /// Validates endpoint arguments and short-circuits on the first invalid argument.
    /// </summary>
    ///
    /// <param name="context">The endpoint invocation context.</param>
    /// <param name="next">The next delegate in the endpoint pipeline.</param>
    ///
    /// <returns>The downstream result or a standardized validation error response.</returns>
    ///
    /// <remarks>
    /// All arguments are eligible for validation, with rule applicability determined by the request validator.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (object? argument in context.Arguments)
        {
            ValidationBag errors = await requestValidator.ValidateAsync(argument, context.HttpContext.RequestAborted);

            if (!errors.HasErrors) continue;

            return Results.Json(
                responseWriter.CreateResponse(errors),
                statusCode: ValidationErrorResponseFactory.StatusCode
            );
        }

        return await next(context);
    }
}
