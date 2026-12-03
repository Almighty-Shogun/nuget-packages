using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value to be defined by the specified enum.
/// Defaults to the decorated property's type when no enum type is provided.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="enumType">The optional enum type to validate against.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class EnumAttribute(Type? enumType = null) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new EnumValidationRule<TRequest, TProperty>(enumType ?? property.PropertyType);
}

/// <summary>
/// Requires a value to be defined by the specified enum, with compile-time type safety.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <typeparam name="TEnum">The enum type to validate against.</typeparam>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class EnumAttribute<TEnum> : ValidationRuleAttribute where TEnum : struct, Enum
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new EnumValidationRule<TRequest, TProperty>(typeof(TEnum));
}
