using System.Text.Json;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates and writes standardized validation error responses.
/// </summary>
///
/// <param name="messageResolver">The resolver used to localize error messages.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationResponseWriter(IMessageResolver messageResolver)
{
    /// <summary>
    /// Writes a validation error response with its own status code.
    /// </summary>
    ///
    /// <param name="context">The HTTP context.</param>
    /// <param name="response">The response to write.</param>
    /// <param name="cancellationToken">The cancellation token for the response write.</param>
    ///
    /// <returns>A task representing the asynchronous write operation.</returns>
    ///
    /// <remarks>
    /// Does nothing if the response has already started.
    /// Uses the application's HTTP JSON serialization options.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task WriteResponseAsync(HttpContext context, ValidationErrorResponse response, CancellationToken cancellationToken)
    {
        if (context.Response.HasStarted) return;

        context.Response.ContentLength = null;
        context.Response.StatusCode = response.Code;

        await context.Response.WriteAsJsonAsync(
            response,
            (JsonSerializerOptions?)null,
            "application/json; charset=utf-8",
            cancellationToken
        );
    }

    /// <summary>
    /// Creates a validation error response with localized field errors.
    /// </summary>
    ///
    /// <param name="errors">The collected validation errors.</param>
    ///
    /// <returns>The validation error response.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal ValidationErrorResponse CreateResponse(ValidationBag errors) => ValidationErrorResponseFactory.Create(messageResolver, errors);

    /// <summary>
    /// Creates an HTTP error result containing the validation response.
    /// </summary>
    ///
    /// <param name="errors">The collected validation errors.</param>
    ///
    /// <returns>The validation error result.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal HttpErrorResult CreateResult(ValidationBag errors) => new(CreateResponse(errors));

    /// <summary>
    /// Writes the localized validation error response for a request body that could not be read.
    /// </summary>
    ///
    /// <param name="context">The HTTP context.</param>
    /// <param name="statusCode">The status the body was rejected with.</param>
    /// <param name="cancellationToken">The cancellation token for the response write.</param>
    ///
    /// <returns>A task representing the asynchronous write operation.</returns>
    ///
    /// <remarks>
    /// Does nothing if the response has already started.
    /// Uses the application's HTTP JSON serialization options.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal Task WriteAsync(HttpContext context, int statusCode, CancellationToken cancellationToken)
        => WriteResponseAsync(context, ValidationErrorResponseFactory.CreateInvalidBody(messageResolver, statusCode), cancellationToken);

    /// <summary>
    /// Writes the localized <c>422</c> validation error response with field errors.
    /// </summary>
    ///
    /// <param name="context">The HTTP context.</param>
    /// <param name="errors">The collected validation errors.</param>
    /// <param name="cancellationToken">The cancellation token for the response write.</param>
    ///
    /// <returns>A task representing the asynchronous write operation.</returns>
    ///
    /// <remarks>
    /// Does nothing if the response has already started.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal Task WriteAsync(HttpContext context, ValidationBag errors, CancellationToken cancellationToken)
        => WriteResponseAsync(context, CreateResponse(errors), cancellationToken);

    /// <summary>
    /// Writes the localized <c>400</c> error response for a request that failed binding outside the request body.
    /// </summary>
    ///
    /// <param name="context">The HTTP context.</param>
    /// <param name="cancellationToken">The cancellation token for the response write.</param>
    ///
    /// <returns>A task representing the asynchronous write operation.</returns>
    ///
    /// <remarks>
    /// Does nothing if the response has already started.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal Task WriteBadRequestAsync(HttpContext context, CancellationToken cancellationToken) => WriteResponseAsync(
        context,
        ValidationErrorResponseFactory.Create(messageResolver, "http-error.400", StatusCodes.Status400BadRequest),
        cancellationToken
    );
}
