using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates and writes standardized validation error responses.
/// </summary>
/// <param name="messageResolver">The resolver used to localize error messages.</param>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationResponseWriter(IMessageResolver messageResolver)
{
    /// <summary>
    /// Creates a validation error response with localized field errors.
    /// </summary>
    /// <param name="errors">The collected validation errors.</param>
    /// <returns>The validation error response.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal ValidationErrorResponse CreateResponse(ValidationBag errors) => ValidationErrorResponseFactory.Create(messageResolver, errors);

    /// <summary>
    /// Creates an HTTP error result containing the validation response.
    /// </summary>
    /// <param name="errors">The collected validation errors.</param>
    /// <returns>The validation error result.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal HttpErrorResult CreateResult(ValidationBag errors) => new(CreateResponse(errors));

    /// <summary>
    /// Writes a localized validation error response without field-specific errors.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="messageKey">The message key describing the failure.</param>
    /// <param name="cancellationToken">The cancellation token for the response write.</param>
    /// <returns>A task representing the asynchronous write operation.</returns>
    /// <remarks>
    /// Does nothing if the response has already started.
    /// Uses the application's HTTP JSON serialization options.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal async Task WriteAsync(HttpContext context, int statusCode, string messageKey, CancellationToken cancellationToken)
    {
        if (context.Response.HasStarted) return;

        ValidationErrorResponse response = ValidationErrorResponseFactory.Create(messageResolver, messageKey, statusCode);

        context.Response.ContentLength = null;
        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsJsonAsync(
            response,
            options: null,
            contentType: "application/json; charset=utf-8",
            cancellationToken);
    }
}
