using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value to be outside the configured set of forbidden values.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
///
/// <param name="values">The forbidden values, converted to the property type using the invariant culture.</param>
///
/// <remarks>
/// <see cref="DateTime"/> values match by UTC instant: local values are converted to UTC and unspecified values count as UTC.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotInAttribute(params object?[] values) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new SetMembershipValidationRule<TRequest, TProperty>(
            ValidationRuleArguments.ConvertValues<TProperty>(values, nameof(values)),
            false
        );
}
