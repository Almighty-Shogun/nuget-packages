using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value to be outside the configured set of forbidden values.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="values">The forbidden values.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotInAttribute(params object?[] values) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
    {
        TProperty?[] typedValues = new TProperty?[values.Length];

        for (var i = 0; i < values.Length; i++)
            typedValues[i] = (TProperty?)values[i];

        return new SetMembershipValidationRule<TRequest, TProperty>(typedValues, false);
    }
}
