using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires the field to be present unless another field matches any configured value.
/// </summary>
///
/// <param name="field">The controlling field name.</param>
/// <param name="values">The values compared against the controlling field; <c>null</c> matches a null field.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PresentUnlessAttribute(string field, params object?[]? values) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new NamedConditionalValidationRule<TRequest, TProperty>(ConditionalTargetMode.Present, ConditionMode.Unless, field, values);
}
