using System.Globalization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates that a value is defined by the specified enum.
/// Null and empty values pass validation.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <param name="enumType">
/// The enum type to validate against. Non-enum types cause all non-empty values to fail validation.
/// </param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class EnumValidationRule<TRequest, TProperty>(
    Type enumType
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The enum type, unwrapped from <see cref="Nullable{T}"/> if applicable.
    /// </summary>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Type _enumType = Nullable.GetUnderlyingType(enumType) ?? enumType;

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidationValue.IsEmpty(value))
            return ValueTask.FromResult(ValidationRuleResult.Success());

        return ValueTask.FromResult(IsDefinedEnumValue(value)
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure("validation.enum", field));
    }

    /// <summary>
    /// Determines whether a value is defined by the configured enum.
    /// Supports enum values, case-sensitive strings, and integral numbers.
    /// </summary>
    /// 
    /// <param name="value">The property value.</param>
    /// 
    /// <returns><c>true</c> if the value is defined; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool IsDefinedEnumValue(object? value)
    {
        if (!_enumType.IsEnum || value is null)
            return false;

        if (value.GetType() == _enumType)
            return Enum.IsDefined(_enumType, value);

        if (value is string text)
            return Enum.TryParse(_enumType, text, false, out object? parsed) && Enum.IsDefined(_enumType, parsed);

        if (!IsIntegral(value))
            return false;

        try
        {
            Type underlyingType = Enum.GetUnderlyingType(_enumType);
            object convertedValue = Convert.ChangeType(value, underlyingType, CultureInfo.InvariantCulture);

            return Enum.IsDefined(_enumType, convertedValue);
        }
        catch (InvalidCastException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <summary>
    /// Determines whether a value is of a supported integral type.
    /// </summary>
    /// 
    /// <param name="value">The property value.</param>
    /// 
    /// <returns><c>true</c> if the value is integral; otherwise, <c>false</c>.</returns>
    /// 
    /// <remarks>
    /// Prevents <see cref="Convert.ChangeType(object, Type, IFormatProvider)"/> from converting
    /// <see cref="bool"/> values to <c>1</c> or <c>0</c>, or rounding fractional numbers.
    /// </remarks>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsIntegral(object value) => value is byte or sbyte or short or ushort or int or uint or long or ulong;
}
