using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Base attribute for defining named custom validation attributes.
/// Derived attributes specify the custom validation rule type.
/// </summary>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public abstract class CustomRuleAttribute : ValidationRuleAttribute
{
    /// <summary>
    /// Initializes a new instance of the custom rule attribute.
    /// </summary>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    protected CustomRuleAttribute() { }

    /// <inheritdoc />
    internal sealed override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new CustomValidationRuleAdapter<TRequest, TProperty>(CreateCustomRule());

    /// <summary>
    /// Specifies the custom validation rule type used by the derived attribute.
    /// </summary>
    /// 
    /// <returns>The custom validation rule type.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    protected abstract Type CreateCustomRule();

    /// <summary>
    /// Resolves the specified rule type for use in a <see cref="CreateCustomRule"/> override.
    /// </summary>
    /// 
    /// <typeparam name="TRule">
    /// The custom rule type, resolved or activated through the dependency injection container.
    /// </typeparam>
    /// 
    /// <returns>The custom validation rule type.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    protected static Type CustomRule<TRule>() where TRule : class => typeof(TRule);
}

/// <summary>
/// Applies a custom validation rule specified by its type.
/// Multiple custom rules may be applied to the same property.
/// </summary>
/// 
/// <typeparam name="TRule">The custom validation rule type.</typeparam>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public sealed class CustomRuleAttribute<TRule> : CustomRuleAttribute where TRule : class
{
    /// <inheritdoc />
    protected override Type CreateCustomRule() => CustomRule<TRule>();
}
