using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value to differ from another request field. Passes when both values are null.
/// </summary>
///
/// <param name="field">The request field to compare against.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DifferentAttribute(string field) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new FieldComparisonValidationRule<TRequest, TProperty, object?>(FieldComparisonMode.Different, field);
}
