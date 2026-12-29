using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires the field when any specified field is missing or empty.
/// Empty or whitespace-only text, empty collections, and zero-length uploads count as empty values.
/// </summary>
///
/// <param name="fields">The request fields to check for missing or empty values.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredWithoutAttribute(params string[] fields) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new NamedMultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Required,
            MultiFieldPresenceTriggerMode.WithoutAny,
            fields
        );
}
