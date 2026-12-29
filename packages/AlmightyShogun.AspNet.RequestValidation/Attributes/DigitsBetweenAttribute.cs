using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value's digit count to be within the inclusive range.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
///
/// <param name="min">The inclusive minimum number of digits.</param>
/// <param name="max">The inclusive maximum number of digits.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DigitsBetweenAttribute(int min, int max) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);

        return new DigitCountValidationRule<TRequest, TProperty>(DigitMode.Between, min, max);
    }
}
