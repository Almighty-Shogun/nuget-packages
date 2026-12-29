namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent password validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Adds configurable password composition requirements.
    /// </summary>
    ///
    /// <param name="letters">Whether to require letters.</param>
    /// <param name="mixed">Whether to require uppercase and lowercase letters.</param>
    /// <param name="numbers">Whether to require numbers.</param>
    /// <param name="symbols">Whether to require punctuation or symbols.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// All requirements are enabled by default.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Password(bool letters = true, bool mixed = true, bool numbers = true, bool symbols = true)
    {
        if (letters)
        {
            _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Letters));
        }

        if (mixed)
        {
            _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Mixed));
        }

        if (numbers)
        {
            _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Numbers));
        }

        if (symbols)
        {
            _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Symbols));
        }

        return this;
    }

    /// <summary>
    /// Requires at least one letter.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PasswordLetters()
    {
        _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Letters));

        return this;
    }

    /// <summary>
    /// Requires at least one uppercase and one lowercase letter.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PasswordMixed()
    {
        _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Mixed));

        return this;
    }

    /// <summary>
    /// Requires at least one number.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PasswordNumbers()
    {
        _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Numbers));

        return this;
    }

    /// <summary>
    /// Requires at least one punctuation or symbol character.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PasswordSymbols()
    {
        _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Symbols));

        return this;
    }

    /// <summary>
    /// Requires mixed-case letters, at least one number, and at least one symbol.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PasswordSecure()
    {
        _propertyRule.AddRule(new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Secure));

        return this;
    }
}
