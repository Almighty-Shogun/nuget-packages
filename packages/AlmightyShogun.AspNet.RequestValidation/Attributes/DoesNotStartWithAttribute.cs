using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires text to start with none of the configured prefixes.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="values">The prefixes to match against.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DoesNotStartWithAttribute(params string[] values) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new DoesNotValidationRule<TRequest, TProperty>(StringMatchMode.StartWith, values);
}
