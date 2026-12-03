using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a numeric value to have exactly the specified number of decimal places.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="places">The required number of decimal places.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DecimalAttribute(int places) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new NumberValidationRule<TRequest, TProperty>(NumberMode.DecimalPlaces, places);
}
