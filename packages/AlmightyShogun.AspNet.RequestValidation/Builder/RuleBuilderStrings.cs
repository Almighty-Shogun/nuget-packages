namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent string character and matching validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires only letters.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Alpha()
    {
        _propertyRule.AddRule(new StringCharacterValidationRule<TRequest, TProperty>(StringCharacterMode.Alpha));

        return this;
    }

    /// <summary>
    /// Requires only letters and numbers.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AlphaNumeric()
    {
        _propertyRule.AddRule(new StringCharacterValidationRule<TRequest, TProperty>(StringCharacterMode.AlphaNumeric));

        return this;
    }

    /// <summary>
    /// Requires only letters, numbers, dashes, and underscores.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AlphaDash()
    {
        _propertyRule.AddRule(new StringCharacterValidationRule<TRequest, TProperty>(StringCharacterMode.AlphaDash));

        return this;
    }

    /// <summary>
    /// Requires only ASCII characters.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Ascii()
    {
        _propertyRule.AddRule(new StringCharacterValidationRule<TRequest, TProperty>(StringCharacterMode.Ascii));

        return this;
    }

    /// <summary>
    /// Requires lowercase text containing at least one cased character.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Lowercase()
    {
        _propertyRule.AddRule(new StringCharacterValidationRule<TRequest, TProperty>(StringCharacterMode.Lowercase));

        return this;
    }

    /// <summary>
    /// Requires uppercase text containing at least one cased character.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Uppercase()
    {
        _propertyRule.AddRule(new StringCharacterValidationRule<TRequest, TProperty>(StringCharacterMode.Uppercase));

        return this;
    }

    /// <summary>
    /// Requires text to start with any specified prefix.
    /// </summary>
    ///
    /// <param name="prefixes">The allowed prefixes.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="prefixes"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> StartsWith(params string[] prefixes)
    {
        _propertyRule.AddRule(new StringMatchValidationRule<TRequest, TProperty>(StringMatchMode.StartWith, prefixes));

        return this;
    }

    /// <summary>
    /// Requires text to end with any specified suffix.
    /// </summary>
    ///
    /// <param name="suffixes">The allowed suffixes.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="suffixes"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> EndsWith(params string[] suffixes)
    {
        _propertyRule.AddRule(new StringMatchValidationRule<TRequest, TProperty>(StringMatchMode.EndWith, suffixes));

        return this;
    }

    /// <summary>
    /// Requires text not to start with any specified prefix.
    /// </summary>
    ///
    /// <param name="prefixes">The forbidden prefixes.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="prefixes"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DoesNotStartWith(params string[] prefixes)
    {
        _propertyRule.AddRule(new DoesNotValidationRule<TRequest, TProperty>(StringMatchMode.StartWith, prefixes));

        return this;
    }

    /// <summary>
    /// Requires text not to end with any specified suffix.
    /// </summary>
    ///
    /// <param name="suffixes">The forbidden suffixes.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="suffixes"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DoesNotEndWith(params string[] suffixes)
    {
        _propertyRule.AddRule(new DoesNotValidationRule<TRequest, TProperty>(StringMatchMode.EndWith, suffixes));

        return this;
    }

    /// <summary>
    /// Requires text or a collection to contain at least one specified value.
    /// </summary>
    ///
    /// <param name="requiredValues">The values to match.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="requiredValues"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Contains(params string[] requiredValues)
    {
        _propertyRule.AddRule(new StringMatchValidationRule<TRequest, TProperty>(StringMatchMode.Contain, requiredValues));

        return this;
    }

    /// <summary>
    /// Requires text or a collection not to contain any specified value.
    /// </summary>
    ///
    /// <param name="forbiddenValues">The forbidden values.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="forbiddenValues"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DoesNotContain(params string[] forbiddenValues)
    {
        _propertyRule.AddRule(new DoesNotValidationRule<TRequest, TProperty>(StringMatchMode.Contain, forbiddenValues));

        return this;
    }
}
