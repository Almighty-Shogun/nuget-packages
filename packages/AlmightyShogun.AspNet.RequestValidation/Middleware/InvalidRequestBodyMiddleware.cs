using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Converts supported bad-request exceptions into standardized validation error responses.
/// </summary>
/// <param name="next">The next delegate in the request pipeline.</param>
/// <param name="responseWriter">The validation error response writer.</param>
/// <remarks>
/// Handles HTTP 400, 413 and 415 exceptions without modifying normally returned responses.
/// </remarks>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class InvalidRequestBodyMiddleware(RequestDelegate next, ValidationResponseWriter responseWriter)
{
    /// <summary>
    /// The default validation error status code.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private const int _statusCode = ValidationErrorResponseFactory.StatusCode;

    /// <summary>
    /// Executes the request pipeline and handles supported bad-request exceptions.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>A task representing the middleware operation.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BadHttpRequestException exception) when (IsUnreadableBody(context, exception))
        {
            await WriteInvalidBodyResponseAsync(context, exception.StatusCode);
        }
    }

    /// <summary>
    /// Determines whether a bad-request exception can be handled by the middleware.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="exception">The bad-request exception.</param>
    /// <returns>
    /// <c>true</c> if the status code is supported and the response has not started;
    /// otherwise, <c>false</c>.
    /// </returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUnreadableBody(HttpContext context, BadHttpRequestException exception)
    {
        if (context.Response.HasStarted)
            return false;

        return exception.StatusCode is StatusCodes.Status400BadRequest or StatusCodes.Status413PayloadTooLarge
            or StatusCodes.Status415UnsupportedMediaType;
    }

    /// <summary>
    /// Writes a standardized error response using the specified HTTP status code.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="statusCode">The HTTP status code to return.</param>
    /// <returns>A task representing the asynchronous response write.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private Task WriteInvalidBodyResponseAsync(HttpContext context, int statusCode = _statusCode) => responseWriter.WriteAsync(
        context,
        statusCode,
        statusCode == _statusCode ? "validation.invalid-body" : $"http-error.{statusCode}",
        context.RequestAborted);
}
