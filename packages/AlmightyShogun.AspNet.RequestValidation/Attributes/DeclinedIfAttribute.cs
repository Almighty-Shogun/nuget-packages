using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a declined value when another field matches any configured value.
/// Null and empty values fail when the condition is met.
/// </summary>
///
/// <param name="field">The controlling field name.</param>
/// <param name="values">The values compared against the controlling field; <c>null</c> matches a null field.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DeclinedIfAttribute(string field, params object?[]? values) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new NamedConditionalValidationRule<TRequest, TProperty>(ConditionalTargetMode.Declined, ConditionMode.If, field, values);
}
