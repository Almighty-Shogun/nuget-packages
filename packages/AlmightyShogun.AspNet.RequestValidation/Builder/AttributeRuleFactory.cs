using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates validation rules from attributes declared on request properties.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class AttributeRuleFactory
{
    /// <summary>
    /// Checks whether a request type has validation attributes on its public instance properties.
    /// </summary>
    ///
    /// <param name="requestType">The request type to inspect.</param>
    ///
    /// <returns><c>true</c> if any validation attributes exist; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool HasRules(Type requestType) => requestType
        .GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Any(property => property.GetCustomAttributes<ValidationRuleAttribute>(true).Any());

    /// <summary>
    /// Creates property validation rules from validation attributes.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    ///
    /// <returns>One property rule per attributed property, or an empty list if none exist.</returns>
    ///
    /// <remarks>
    /// Exceptions thrown by <see cref="ValidationRuleAttribute.CreateRules{TRequest, TProperty}"/> propagate unwrapped.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlyList<IRequestValidationRule<TRequest>> CreateRules<TRequest>() where TRequest : class =>
    [
        .. typeof(TRequest)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => (Property: property, Attributes: property.GetCustomAttributes<ValidationRuleAttribute>(true).ToArray()))
            .Where(rule => rule.Attributes.Length > 0)
            .Select(rule => CreatePropertyRule<TRequest>(rule.Property, rule.Attributes))
    ];

    /// <summary>
    /// Creates a property rule by invoking the typed factory through reflection.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="property">The attributed property.</param>
    /// <param name="attributes">The property's validation attributes.</param>
    ///
    /// <returns>The property rule populated with attribute-based validation rules.</returns>
    ///
    /// <remarks>
    /// Exceptions thrown by <see cref="ValidationRuleAttribute.CreateRules{TRequest, TProperty}"/> propagate unwrapped.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IRequestValidationRule<TRequest> CreatePropertyRule<TRequest>(
        PropertyInfo property,
        IReadOnlyList<ValidationRuleAttribute> attributes
    ) where TRequest : class => (IRequestValidationRule<TRequest>)typeof(AttributeRuleFactory)
        .GetMethod(nameof(CreateTypedPropertyRule), BindingFlags.Static | BindingFlags.NonPublic)!
        .MakeGenericMethod(typeof(TRequest), property.PropertyType)
        .Invoke(null, BindingFlags.DoNotWrapExceptions, null, [property, attributes], null)!;

    /// <summary>
    /// Creates a typed property rule and adds the validation rules created by each attribute.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="property">The attributed property.</param>
    /// <param name="attributes">The property's validation attributes.</param>
    ///
    /// <returns>The populated property rule.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static PropertyRule<TRequest, TProperty> CreateTypedPropertyRule<TRequest, TProperty>(
        PropertyInfo property,
        IReadOnlyList<ValidationRuleAttribute> attributes
    ) where TRequest : class
    {
        PropertyRule<TRequest, TProperty> rule = PropertyRule<TRequest, TProperty>.FromPropertyInfo(property);

        foreach (ValidationRuleAttribute attribute in attributes)
        {
            foreach (IPropertyValidationRule<TRequest, TProperty> attributeRule in attribute.CreateRules<TRequest, TProperty>(property))
            {
                rule.AddRule(attributeRule);
            }
        }

        return rule;
    }
}
