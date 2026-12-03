using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a valid UUID string. Non-string values, including <c>Guid</c> values, fail validation unless absent or empty.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class UuidAttribute : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new FormatValidationRule<TRequest, TProperty>(FormatMode.Uuid);
}
