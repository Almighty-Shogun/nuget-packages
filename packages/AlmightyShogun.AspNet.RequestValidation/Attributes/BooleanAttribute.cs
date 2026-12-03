using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a boolean value or text that parses as one.
/// <c>null</c>, empty strings, and empty collections pass validation.
/// Numeric values and zero-length uploads fail.
/// Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class BooleanAttribute : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new TypeValidationRule<TRequest, TProperty>(TypeMode.Boolean);
}
