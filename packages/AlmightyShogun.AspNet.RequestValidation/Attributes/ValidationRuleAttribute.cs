using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Base class for validation attributes. Each attribute stores its own arguments and creates its corresponding rule.
/// Presence attributes run before other attributes on the same property, regardless of declaration order,
/// prioritizing presence failures over format or size failures.
/// </summary>
/// 
/// <remarks>
/// The <c>private protected</c> constructor restricts inheritance to this assembly.
/// Extend validation through <see cref="CustomRuleAttribute"/> and <see cref="ICustomValidationRule{TRequest, TProperty}"/> instead.
/// </remarks>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public abstract class ValidationRuleAttribute : Attribute
{
    /// <summary>
    /// Initializes a validation attribute. Accessible only to derived types within this assembly.
    /// </summary>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private protected ValidationRuleAttribute() { }

    /// <summary>
    /// Creates the corresponding validation rule once per request type rather than per request.
    /// </summary>
    /// 
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <typeparam name="TProperty">The decorated property's type.</typeparam>
    /// <param name="property">
    /// The decorated property, providing metadata required by rules such as confirmation and enum validation.
    /// </param>
    /// 
    /// <returns>The validation rule for the decorated property.</returns>
    /// 
    /// <exception cref="ArgumentException">
    /// An invalid rule argument, such as a blank date format or an invalid regular expression pattern.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// An empty value set, a missing confirmation property on <typeparamref name="TRequest"/>,
    /// or an unsupported regular expression timeout.
    /// </exception>
    /// <exception cref="FormatException">
    /// A literal date target cannot be parsed using the invariant culture.
    /// </exception>
    /// <exception cref="InvalidCastException">
    /// A set-membership argument cannot be cast to <typeparamref name="TProperty"/>,
    /// such as <c>[In(1, 2)]</c> on a <c>long</c> property.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A referenced field does not exist on <typeparamref name="TRequest"/>, or a custom rule does not implement
    /// <see cref="ICustomValidationRule{TRequest, TProperty}"/> for the specified type arguments.
    /// </exception>
    /// <exception cref="OverflowException">
    /// A size argument exceeds the representable range of <c>decimal</c>.
    /// </exception>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal abstract IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        where TRequest : class;
}
