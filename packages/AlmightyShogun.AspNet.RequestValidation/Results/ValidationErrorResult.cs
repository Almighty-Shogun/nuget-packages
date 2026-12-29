using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates standardized validation error results for individual fields.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public static class ValidationErrorResult
{
    /// <summary>
    /// Creates a validation error result for a single field.
    /// </summary>
    ///
    /// <param name="messageResolver">The resolver used to localize error messages.</param>
    /// <param name="field">The client-facing field name, used without normalization.</param>
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    ///
    /// <returns>The HTTP error result containing the validation response.</returns>
    ///
    /// <remarks>
    /// Resolves the error message during result creation.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static HttpErrorResult Create(IMessageResolver messageResolver, string field, string key, params object?[] parameters)
        => new(ValidationErrorResponseFactory.Create(messageResolver, field, key, parameters));
}
