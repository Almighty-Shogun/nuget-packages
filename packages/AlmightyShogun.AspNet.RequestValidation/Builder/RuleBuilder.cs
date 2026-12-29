namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides a fluent builder for configuring property validation rules.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Rules execute in declaration order within each priority group.
/// Most rules allow absent or empty values.
/// Use <see cref="RuleBuilder{TRequest,TProperty}.Required"/> for mandatory fields.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The property rule receiving the configured validation rules.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly PropertyRule<TRequest, TProperty> _propertyRule;

    /// <summary>
    /// Initializes a builder for the specified property rule.
    /// </summary>
    ///
    /// <param name="propertyRule">The property rule to configure.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal RuleBuilder(PropertyRule<TRequest, TProperty> propertyRule) => _propertyRule = propertyRule;

    /// <summary>
    /// Requires at least one configured rule set to pass.
    /// </summary>
    ///
    /// <param name="ruleSets">The callbacks configuring alternative rule sets.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Each callback configures an independent rule set for the same field.
    /// Absent and empty values are evaluated by the nested rules.
    /// An empty collection of rule sets accepts every value.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AnyOf(params Action<RuleBuilder<TRequest, TProperty>>[] ruleSets)
    {
        IReadOnlyList<IReadOnlyList<IPropertyValidationRule<TRequest, TProperty>>> configuredRuleSets =
        [
            .. ruleSets.Select(CreateRuleSet)
        ];

        _propertyRule.AddRule(new AnyOfValidationRule<TRequest, TProperty>(configuredRuleSets));

        return this;
    }

    /// <summary>
    /// Collects validation rules in a detached rule set.
    /// </summary>
    ///
    /// <param name="configure">The callback configuring the rule set.</param>
    ///
    /// <returns>The configured validation rules.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private IReadOnlyList<IPropertyValidationRule<TRequest, TProperty>> CreateRuleSet(Action<RuleBuilder<TRequest, TProperty>> configure)
    {
        PropertyRule<TRequest, TProperty> ruleSet = PropertyRule<TRequest, TProperty>.CreateRuleSet(_propertyRule.FieldName);

        configure(new RuleBuilder<TRequest, TProperty>(ruleSet));

        return ruleSet.Rules;
    }
}
