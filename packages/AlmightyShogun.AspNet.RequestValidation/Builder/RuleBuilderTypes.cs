namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent type and enum validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires a string or null value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Non-string values are rejected even when empty.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> String()
    {
        _propertyRule.AddRule(new TypeValidationRule<TRequest, TProperty>(TypeMode.String));

        return this;
    }

    /// <summary>
    /// Requires an enumerable value other than a string.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Array()
    {
        _propertyRule.AddRule(new TypeValidationRule<TRequest, TProperty>(TypeMode.Array));

        return this;
    }

    /// <summary>
    /// Requires an array or list-like value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> List()
    {
        _propertyRule.AddRule(new TypeValidationRule<TRequest, TProperty>(TypeMode.List));

        return this;
    }

    /// <summary>
    /// Requires a boolean value or text that parses as a boolean.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Null values, empty strings, and empty collections are allowed.
    /// Zero-length files are rejected.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Boolean()
    {
        _propertyRule.AddRule(new TypeValidationRule<TRequest, TProperty>(TypeMode.Boolean));

        return this;
    }

    /// <summary>
    /// Requires a defined enum value of <typeparamref name="TProperty"/>.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Enum()
    {
        _propertyRule.AddRule(new EnumValidationRule<TRequest, TProperty>(typeof(TProperty)));

        return this;
    }

    /// <summary>
    /// Requires a defined enum value of <typeparamref name="TEnum"/>.
    /// </summary>
    ///
    /// <typeparam name="TEnum">The enum type to validate against.</typeparam>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Enum<TEnum>() where TEnum : struct, Enum
    {
        _propertyRule.AddRule(new EnumValidationRule<TRequest, TProperty>(typeof(TEnum)));

        return this;
    }

    /// <summary>
    /// Requires a defined value of the specified enum type.
    /// </summary>
    ///
    /// <param name="enumType">The enum type to validate against.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Enum(Type enumType)
    {
        _propertyRule.AddRule(new EnumValidationRule<TRequest, TProperty>(enumType));

        return this;
    }
}
