using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Prohibits the specified fields from containing non-empty values when this field has a value.
/// Intended for mutually exclusive request options.
/// </summary>
/// 
/// <param name="fields">The request fields to prohibit.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ProhibitsAttribute(params string[] fields) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new NamedMultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Prohibits,
            MultiFieldPresenceTriggerMode.Prohibits,
            fields
        );
}
