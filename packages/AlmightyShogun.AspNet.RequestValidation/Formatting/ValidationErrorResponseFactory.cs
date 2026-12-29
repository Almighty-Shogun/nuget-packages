using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates standardized validation error response bodies.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationErrorResponseFactory
{
    /// <summary>
    /// The machine-readable error identifier of a <c>422</c> validation response.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal const string ErrorCode = "validation_error";

    /// <summary>
    /// The default HTTP status code for validation failures (422).
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal const int StatusCode = StatusCodes.Status422UnprocessableEntity;

    /// <summary>
    /// Resolves the machine-readable error identifier for a response status.
    /// </summary>
    ///
    /// <param name="statusCode">The response status code.</param>
    ///
    /// <returns>
    /// The name Core writes for <c>400</c>, <c>413</c> and <c>415</c> (<c>bad_request</c>, <c>payload_too_large</c>,
    /// <c>unsupported_media_type</c>), or <see cref="ErrorCode"/> for any other status.
    /// </returns>
    ///
    /// <remarks>
    /// Keep the names equal to Core's <c>HttpErrorCodes.FromStatusCode</c>, which is internal to Core.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string ToErrorCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "bad_request",
        StatusCodes.Status413PayloadTooLarge => "payload_too_large",
        StatusCodes.Status415UnsupportedMediaType => "unsupported_media_type",
        _ => ErrorCode
    };

    /// <summary>
    /// Creates a validation error response containing localized field errors.
    /// </summary>
    ///
    /// <param name="messageResolver">The resolver used to localize error messages.</param>
    /// <param name="errors">The collected validation errors.</param>
    ///
    /// <returns>A validation error response with one error per failed field.</returns>
    ///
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
    ///
    /// <param name="messageResolver">The resolver used to localize the error message.</param>
    /// <param name="messageKey">The validation message key.</param>
    /// <param name="statusCode">The status code included in the response body.</param>
    ///
    /// <returns>
    /// A validation error response with an empty errors dictionary, whose <c>error</c> is Core's name for a <c>400</c>, <c>413</c>
    /// or <c>415</c> status and <see cref="ErrorCode"/> otherwise.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static ValidationErrorResponse Create(IMessageResolver messageResolver, string messageKey, int statusCode = StatusCode)
        => new()
        {
            Code = statusCode,
            Error = ToErrorCode(statusCode),
            ErrorDescription = messageResolver.Resolve(messageKey),
            Errors = new Dictionary<string, ValidationRuleError>()
        };

    /// <summary>
    /// Creates the validation error response for a request body that could not be read.
    /// </summary>
    ///
    /// <param name="messageResolver">The resolver used to localize the error message.</param>
    /// <param name="statusCode">The status the body was rejected with.</param>
    ///
    /// <returns>
    /// A <c>413</c> or <c>415</c> response keyed <c>http-error.{status}</c>, or a <c>422</c> response keyed <c>validation.invalid-body</c>
    /// for any other status.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static ValidationErrorResponse CreateInvalidBody(
        IMessageResolver messageResolver,
        int statusCode = StatusCodes.Status400BadRequest
    ) => statusCode is StatusCodes.Status413PayloadTooLarge or StatusCodes.Status415UnsupportedMediaType
        ? Create(messageResolver, $"http-error.{statusCode}", statusCode)
        : Create(messageResolver, "validation.invalid-body");

    /// <summary>
    /// Creates a validation error response for a single field.
    /// </summary>
    ///
    /// <param name="messageResolver">The resolver used to localize error messages.</param>
    /// <param name="field">The client-facing field name.</param>
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    ///
    /// <returns>A validation error response containing the specified field error.</returns>
    ///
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
