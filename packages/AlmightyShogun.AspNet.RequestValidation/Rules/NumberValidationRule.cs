namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates numeric values, integers, decimal place counts, or multiples.
/// Null and empty values pass validation.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, evaluated as an object.</typeparam>
/// <param name="mode">The numeric validation mode.</param>
/// <param name="value">
/// The required decimal place count for <see cref="NumberMode.DecimalPlaces"/> or the divisor for
/// <see cref="NumberMode.MultipleOf"/>. Ignored by other modes.
/// </param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class NumberValidationRule<TRequest, TProperty>(
    NumberMode mode,
    decimal value = 0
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

        ValidationRuleResult result = mode switch
        {
            NumberMode.Numeric => ValidationValue.IsNumeric(propertyValue)
                ? ValidationRuleResult.Success()
                : ValidationRuleResult.Failure("validation.numeric"),
            NumberMode.Integer => ValidationValue.IsInteger(propertyValue)
                ? ValidationRuleResult.Success()
                : ValidationRuleResult.Failure("validation.integer"),
            NumberMode.DecimalPlaces => ValidateDecimalPlaces(propertyValue),
            NumberMode.MultipleOf => ValidateMultipleOf(propertyValue),
            _ => throw new InvalidOperationException($"Unsupported NumberMode value '{mode}'.")
        };

        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// Validates that a numeric value has the configured decimal place count.
    /// </summary>
    /// 
    /// <param name="propertyValue">The property value.</param>
    /// 
    /// <returns>
    /// The validation result. Values with an incorrect or unreadable decimal scale fail validation.
    /// </returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private ValidationRuleResult ValidateDecimalPlaces(TProperty? propertyValue)
    {
        if (!ValidationValue.TryGetDecimalPlaces(propertyValue, out int actualPlaces))
            return ValidationRuleResult.Failure("validation.decimal", (int)value);

        return actualPlaces == (int)value
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure("validation.decimal", (int)value);
    }

    /// <summary>
    /// Validates that a numeric value is a multiple of the configured divisor.
    /// </summary>
    /// 
    /// <param name="propertyValue">The property value.</param>
    /// 
    /// <returns>
    /// The validation result. Values that cannot be converted to decimal and zero divisors cause validation to fail.
    /// </returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private ValidationRuleResult ValidateMultipleOf(TProperty? propertyValue)
    {
        if (!ValidationValue.TryGetNumber(propertyValue, out decimal number))
            return ValidationRuleResult.Failure("validation.multiple-of", value);

        return value != 0 && number % value == 0
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure("validation.multiple-of", value);
    }
}
