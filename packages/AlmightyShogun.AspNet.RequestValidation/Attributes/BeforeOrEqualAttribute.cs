using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a date to be before or equal to a literal date or another request field.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="target">The comparison date or request field name. Dates without an offset are interpreted as UTC.</param>
/// <param name="targetType">Whether the target is a literal value or a request field.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class BeforeOrEqualAttribute(string target, ComparisonTarget targetType = ComparisonTarget.Value) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => targetType is ComparisonTarget.Field
            ? new DateValidationRule<TRequest, TProperty>(DateMode.BeforeOrEqual, target)
            : new DateValidationRule<TRequest, TProperty>(DateMode.BeforeOrEqual, ValidationDate.ParseTargetDate(target));
}
