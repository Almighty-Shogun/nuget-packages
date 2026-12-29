namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates the digit count of strings and integral values.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <param name="mode">The digit count comparison mode.</param>
/// <param name="value">The required digit count or lower range bound.</param>
/// <param name="maxValue">
/// The upper range bound used by <see cref="DigitMode.Between"/>.
/// A null upper bound causes range validation to fail for non-empty values.
/// </param>
///
/// <remarks>
/// Only ASCII digits are accepted. Signs and numeric separators are rejected.
/// Leading zeros in strings count toward the digit count.
/// Null and empty values pass validation.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class DigitCountValidationRule<TRequest, TProperty>(
    DigitMode mode,
    int value,
    int? maxValue = null
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? propertyValue,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidationValue.IsEmpty(propertyValue))
            return ValueTask.FromResult(ValidationRuleResult.Success());

        if (!ValidationValue.TryGetDigitText(propertyValue, out string text))
            return ValueTask.FromResult(ValidationRuleResult.Failure(GetMessageKey(), GetMessageParameters()));

        bool isValid = mode switch
        {
            DigitMode.Exact => text.Length == value,
            DigitMode.Between => text.Length >= value && text.Length <= maxValue,
            DigitMode.Min => text.Length >= value,
            DigitMode.Max => text.Length <= value,
            _ => throw new InvalidOperationException($"Unsupported DigitMode value '{mode}'.")
        };

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), GetMessageParameters()));
    }

    /// <summary>
    /// Gets the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <exception cref="InvalidOperationException">The configured mode is unsupported.</exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => mode switch
    {
        DigitMode.Exact => "validation.digits",
        DigitMode.Between => "validation.digits.between",
        DigitMode.Min => "validation.min.digits",
        DigitMode.Max => "validation.max.digits",
        _ => throw new InvalidOperationException($"Unsupported DigitMode value '{mode}'.")
    };

    /// <summary>
    /// Gets the configured digit count bounds for the validation message.
    /// </summary>
    ///
    /// <returns>The validation message parameters.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private object?[] GetMessageParameters() => mode is DigitMode.Between ? [value, maxValue] : [value];
}
