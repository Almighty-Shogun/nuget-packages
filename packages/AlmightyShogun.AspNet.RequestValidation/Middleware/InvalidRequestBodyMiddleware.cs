using System.Text.Json;
using Microsoft.AspNetCore.Http;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Converts request body failures into standardized validation error responses.
/// </summary>
///
/// <param name="next">The next delegate in the request pipeline.</param>
///
/// <remarks>
/// Handles HTTP 400, 413 and 415 exceptions, the bare 415 routing sets for an unaccepted content type, and a bare 413 from an endpoint
/// that binds the request body when the declared content length exceeds the body size limit.
/// A bare 413 for a body without a declared content length is left as it is, and so is the bare 400 minimal API binding sets for
/// a multipart body that ends before its closing boundary.
/// Only a 400 from reading the request body or for a missing required body becomes a 422; any other 400 keeps its status.
/// A JSON failure at a property becomes a field error on that property, and any other body failure an invalid-body error.
/// Responses the application returns itself are not modified.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class InvalidRequestBodyMiddleware(RequestDelegate next)
{
    /// <summary>
    /// The display name of the endpoint routing selects when no endpoint accepts the request content type.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const string _unsupportedMediaTypeEndpointName = "415 HTTP Unsupported Media Type";

    /// <summary>
    /// Executes the request pipeline and handles request body failures.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    /// <param name="responseWriter">The validation error response writer of the request.</param>
    ///
    /// <returns>A task representing the middleware operation.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task InvokeAsync(HttpContext context, ValidationResponseWriter responseWriter)
    {
        try
        {
            await next(context);

            if (IsRejectedBodyStatus(context))
            {
                await responseWriter.WriteAsync(context, context.Response.StatusCode, context.RequestAborted);
            }
        }
        catch (BadHttpRequestException exception) when (IsUnreadableBody(context, exception))
        {
            if (TryGetFailedBodyField(exception, out string? field))
            {
                ValidationBag errors = new();

                errors.Add(field, "validation.invalid");

                await responseWriter.WriteAsync(context, errors, context.RequestAborted);
            }
            else if (exception.StatusCode is StatusCodes.Status400BadRequest && !IsBodyBindingFailure(context, exception))
            {
                await responseWriter.WriteBadRequestAsync(context, context.RequestAborted);
            }
            else
            {
                await responseWriter.WriteAsync(context, exception.StatusCode, context.RequestAborted);
            }
        }
    }

    /// <summary>
    /// Determines whether the endpoint binds the request body.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    ///
    /// <returns><c>true</c> if the endpoint declares accepted request content types; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasBoundBody(HttpContext context) => context.GetEndpoint()?.Metadata.GetMetadata<IAcceptsMetadata>() is not null;

    /// <summary>
    /// Determines whether a bad-request exception can be handled by the middleware.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    /// <param name="exception">The bad-request exception.</param>
    ///
    /// <returns>
    /// <c>true</c> if the status code is supported and the response has not started;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUnreadableBody(HttpContext context, BadHttpRequestException exception)
    {
        if (context.Response.HasStarted)
            return false;

        return exception.StatusCode is StatusCodes.Status400BadRequest
            or StatusCodes.Status413PayloadTooLarge
            or StatusCodes.Status415UnsupportedMediaType;
    }

    /// <summary>
    /// Determines whether a bad-request exception comes from reading the request body or from a missing required body.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    /// <param name="exception">The bad-request exception.</param>
    ///
    /// <returns>
    /// <c>true</c> if the body could not be parsed as JSON or read as a form, or the endpoint requires a body and the request has none;
    /// otherwise, <c>false</c>, including for a form field that does not convert to its parameter or property type.
    /// </returns>
    ///
    /// <remarks>
    /// Minimal API binding wraps a body read failure as the inner exception, while a query, route, header or form field conversion
    /// failure has none.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsBodyBindingFailure(HttpContext context, BadHttpRequestException exception)
    {
        if (exception.InnerException is JsonException or InvalidDataException)
            return true;

        var acceptsMetadata = context.GetEndpoint()?.Metadata.GetMetadata<IAcceptsMetadata>();

        return acceptsMetadata is { IsOptional: false }
            && context.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody is not true;
    }

    /// <summary>
    /// Attempts to resolve the property a JSON body failure points at.
    /// </summary>
    ///
    /// <param name="exception">The bad-request exception.</param>
    /// <param name="field">The field path, such as <c>items[0].name</c>, or <c>null</c> when this method returns <c>false</c>.</param>
    ///
    /// <returns>
    /// <c>true</c> if the exception is a 400 wrapping a <see cref="JsonException"/> whose path names a property or an index below the
    /// body root; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryGetFailedBodyField(BadHttpRequestException exception, [NotNullWhen(true)] out string? field)
    {
        field = null;

        return exception is { StatusCode: StatusCodes.Status400BadRequest, InnerException: JsonException jsonException }
            && ModelStateValidationExtractor.TryGetBodyField(jsonException.Path, out field);
    }

    /// <summary>
    /// Determines whether the pipeline rejected the request body with a bare status instead of an exception.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    ///
    /// <returns>
    /// <c>true</c> if the response has not started and is a 415 from the routing endpoint for an unsupported content type, or a 413 from an
    /// endpoint that binds the request body when the declared content length exceeds the body size limit; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Minimal API binding swallows the server's size-limit exception, and routing answers an unaccepted content type without throwing.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsRejectedBodyStatus(HttpContext context)
    {
        if (context.Response.HasStarted)
            return false;

        return context.Response.StatusCode switch
        {
            StatusCodes.Status415UnsupportedMediaType => context.GetEndpoint()?.DisplayName is _unsupportedMediaTypeEndpointName,
            StatusCodes.Status413PayloadTooLarge => HasBoundBody(context) && RequestBodySizeLimit.IsDeclaredLengthExceeded(context),
            _ => false
        };
    }
}
