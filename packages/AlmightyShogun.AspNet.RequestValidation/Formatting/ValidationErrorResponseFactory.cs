using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates standardized validation error response bodies.
/// </summary>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationErrorResponseFactory
{
    /// <summary>
    /// The default HTTP status code for validation failures (422).
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal const int StatusCode = StatusCodes.Status422UnprocessableEntity;

    /// <summary>
    /// The shared machine-readable validation error identifier.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal const string ErrorCode = "validation_error";

    /// <summary>
    /// Creates a validation error response containing localized field errors.
    /// </summary>
    /// <param name="messageResolver">The resolver used to localize error messages.</param>
    /// <param name="errors">The collected validation errors.</param>
    /// <returns>A validation error response with one error per failed field.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static ValidationErrorResponse Create(IMessageResolver messageResolver, ValidationBag errors) => new()
    {
        Code = StatusCode,
        Error = ErrorCode,
        ErrorDescription = messageResolver.Resolve($"http-error.{StatusCode}"),
        Errors = errors.ToErrorDictionary(messageResolver)
    };

    /// <summary>
    /// Creates a validation error response without field-level errors.
    /// </summary>
    /// <param name="messageResolver">The resolver used to localize the error message.</param>
    /// <param name="messageKey">The validation message key.</param>
    /// <param name="statusCode">The status code included in the response body.</param>
    /// <returns>A validation error response with an empty errors dictionary.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static ValidationErrorResponse Create(
        IMessageResolver messageResolver,
        string messageKey,
        int statusCode = StatusCode
    ) => new()
    {
        Code = statusCode,
        Error = ErrorCode,
        ErrorDescription = messageResolver.Resolve(messageKey),
        Errors = new Dictionary<string, ValidationRuleError>()
    };

    /// <summary>
    /// Creates a validation error response for a single field.
    /// </summary>
    /// <param name="messageResolver">The resolver used to localize error messages.</param>
    /// <param name="field">The client-facing field name.</param>
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    /// <returns>A validation error response containing the specified field error.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static ValidationErrorResponse Create(
        IMessageResolver messageResolver,
        string field,
        string key,
        object?[] parameters
    )
    {
        ValidationBag errors = new();
        errors.Add(field, key, parameters);

        return Create(messageResolver, errors);
    }
}
