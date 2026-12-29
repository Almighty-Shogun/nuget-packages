using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Collects validation errors by field.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationBag
{
    /// <summary>
    /// Indicates whether any validation errors have been recorded.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>
    /// The collected errors keyed by case-insensitive field names.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Dictionary<string, List<ValidationError>> _errors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Checks whether the specified field has any errors.
    /// </summary>
    ///
    /// <param name="field">The field name.</param>
    ///
    /// <returns><c>true</c> if the field has errors; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool HasError(string field) => _errors.ContainsKey(field);

    /// <summary>
    /// Records a validation error for a field.
    /// </summary>
    ///
    /// <param name="field">The field name.</param>
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public void Add(string field, string key, params object?[] parameters)
    {
        if (!_errors.TryGetValue(field, out List<ValidationError>? fieldErrors))
        {
            fieldErrors = [];

            _errors[field] = fieldErrors;
        }

        fieldErrors.Add(ValidationError.From(key, parameters));
    }

    /// <summary>
    /// Converts the first error for each field into a localized validation error.
    /// </summary>
    ///
    /// <param name="messageResolver">The resolver used to localize error messages.</param>
    ///
    /// <returns>A case-insensitive dictionary containing one error per field.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public IReadOnlyDictionary<string, ValidationRuleError> ToErrorDictionary(IMessageResolver messageResolver) => _errors.ToDictionary(
        error => error.Key,
        error => ToRuleError(error.Value[0], messageResolver),
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Converts an internal validation error into a localized public error model.
    /// </summary>
    ///
    /// <param name="validationError">The internal validation error.</param>
    /// <param name="messageResolver">The resolver used to localize the error message.</param>
    ///
    /// <returns>The public validation rule error.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static ValidationRuleError ToRuleError(ValidationError validationError, IMessageResolver messageResolver) => new()
    {
        Code = validationError.Code,
        Error = validationError.Error,
        ErrorDescription = messageResolver.Resolve(validationError.Key, validationError.Parameters)
    };
}
