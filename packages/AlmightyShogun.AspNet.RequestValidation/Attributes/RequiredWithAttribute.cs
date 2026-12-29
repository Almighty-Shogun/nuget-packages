using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires the field when any specified field contains a non-empty value.
/// Empty or whitespace-only text, empty collections, and zero-length uploads do not satisfy the condition.
/// </summary>
///
/// <param name="fields">The request fields to check for non-empty values.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredWithAttribute(params string[] fields) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new NamedMultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Required,
            MultiFieldPresenceTriggerMode.WithAny,
            fields
        );
}
