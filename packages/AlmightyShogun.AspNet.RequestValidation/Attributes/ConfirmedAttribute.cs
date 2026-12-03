using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value to match a confirmation field.
/// If no field is specified, resolves the property name with a <c>Confirmation</c> suffix
/// or a <c>Confirm</c> prefix, in that order.
/// </summary>
/// 
/// <param name="field">The optional confirmation field name.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ConfirmedAttribute(string? field = null) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => field is null
            ? new FieldComparisonValidationRule<TRequest, TProperty, TProperty>(property.Name)
            : new FieldComparisonValidationRule<TRequest, TProperty, object?>(FieldComparisonMode.Confirmed, field);
}
