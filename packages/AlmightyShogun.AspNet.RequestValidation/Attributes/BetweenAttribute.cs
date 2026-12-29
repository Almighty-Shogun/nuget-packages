using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value's measured size to be within the inclusive range.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
///
/// <param name="min">The inclusive minimum value.</param>
/// <param name="max">The inclusive maximum value.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class BetweenAttribute(double min, double max) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
    {
        decimal minimum = ValidationRuleArguments.ToDecimal(min);
        decimal maximum = ValidationRuleArguments.ToDecimal(max);

        ArgumentOutOfRangeException.ThrowIfGreaterThan(minimum, maximum, nameof(min));

        return new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.Between, minimum, maximum);
    }
}
