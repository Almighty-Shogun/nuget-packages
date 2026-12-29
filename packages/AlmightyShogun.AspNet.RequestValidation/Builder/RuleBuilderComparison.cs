using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent acceptance, comparison, collection, regex, and custom validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires an accepted value, such as <c>true</c>, <c>yes</c>, <c>on</c>, or <c>1</c>.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Accepted()
    {
        _propertyRule.AddRule(new AcceptedValidationRule<TRequest, TProperty>());

        return this;
    }

    /// <summary>
    /// Requires an accepted value when another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that trigger validation; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality and rejects absent or empty values when the condition matches.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AcceptedIf<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Accepted,
            ConditionMode.If,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a declined value, such as <c>false</c>, <c>no</c>, <c>off</c>, or <c>0</c>.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Declined()
    {
        _propertyRule.AddRule(new DeclinedValidationRule<TRequest, TProperty>());

        return this;
    }

    /// <summary>
    /// Requires a declined value when another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that trigger validation; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality and rejects absent or empty values when the condition matches.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DeclinedIf<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Declined,
            ConditionMode.If,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to equal another property's value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The compared property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// Compares non-string numeric values as decimals when both conversions succeed;
    /// otherwise, uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> SameAs<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new FieldComparisonValidationRule<TRequest, TProperty, TCompare>(
            FieldComparisonMode.Same,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to differ from another property's value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The compared property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// Uses the equality semantics of <see cref="SameAs{TCompare}"/>, but passes when both values are null.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Different<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new FieldComparisonValidationRule<TRequest, TProperty, TCompare>(
            FieldComparisonMode.Different,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to match a confirmation property, resolved using
    /// the <c>Confirmation</c> suffix or <c>Confirm</c> prefix, in that order.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// No conventionally named confirmation property exists.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Confirmed()
    {
        _propertyRule.AddRule(new FieldComparisonValidationRule<TRequest, TProperty, TProperty>(_propertyRule.DeclaredName));

        return this;
    }

    /// <summary>
    /// Requires the value to match the specified confirmation property.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The confirmation property type.</typeparam>
    /// <param name="compareExpression">The confirmation property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// Bypasses the naming convention and uses the equality semantics of <see cref="SameAs{TCompare}"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Confirmed<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new FieldComparisonValidationRule<TRequest, TProperty, TCompare>(
            FieldComparisonMode.Confirmed,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to belong to a set of allowed values.
    /// </summary>
    ///
    /// <param name="values">The allowed values.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// <see cref="DateTime"/> values match by UTC instant: local values are converted to UTC and unspecified values count as UTC.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> In(params TProperty?[] values)
    {
        _propertyRule.AddRule(new SetMembershipValidationRule<TRequest, TProperty>(values, true));

        return this;
    }

    /// <summary>
    /// Requires the value not to belong to a set of forbidden values.
    /// </summary>
    ///
    /// <param name="values">The forbidden values.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// <see cref="DateTime"/> values match by UTC instant: local values are converted to UTC and unspecified values count as UTC.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> NotIn(params TProperty?[] values)
    {
        _propertyRule.AddRule(new SetMembershipValidationRule<TRequest, TProperty>(values, false));

        return this;
    }

    /// <summary>
    /// Requires the value to exist in another array-like request property.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The collection property type.</typeparam>
    /// <param name="compareExpression">The collection property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> InArray<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new InArrayValidationRule<TRequest, TProperty>(ValidationField<TRequest>.From(compareExpression)));

        return this;
    }

    /// <summary>
    /// Requires a dictionary-like value to contain at least one specified key.
    /// </summary>
    ///
    /// <param name="keys">The keys to check.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="keys"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> InArrayKeys(params string[] keys)
    {
        _propertyRule.AddRule(new ArrayKeysValidationRule<TRequest, TProperty>(ArrayKeyMode.AnyRequiredKey, keys));

        return this;
    }

    /// <summary>
    /// Requires a dictionary-like value to contain all specified keys.
    /// </summary>
    ///
    /// <param name="keys">The required keys.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="keys"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredArrayKeys(params string[] keys)
    {
        _propertyRule.AddRule(new ArrayKeysValidationRule<TRequest, TProperty>(ArrayKeyMode.AllRequiredKeys, keys));

        return this;
    }

    /// <summary>
    /// Requires all elements of an array-like value to be unique.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Distinct()
    {
        _propertyRule.AddRule(new DistinctValidationRule<TRequest, TProperty>());

        return this;
    }

    /// <summary>
    /// Requires the value to match a regular expression.
    /// </summary>
    ///
    /// <param name="pattern">The regular expression pattern.</param>
    /// <param name="options">The regular expression options.</param>
    /// <param name="description">
    /// An optional human-readable pattern description. When set, the failure uses the <c>.description</c> message key with the
    /// description as <c>{0}</c>.
    /// </param>
    /// <param name="matchTimeout">The match timeout, or <c>null</c> for one second.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="pattern"/> is invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="options"/> or <paramref name="matchTimeout"/> is invalid.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Regex(
        string pattern,
        RegexOptions options = RegexOptions.None,
        string? description = null,
        TimeSpan? matchTimeout = null
    )
    {
        _propertyRule.AddRule(new RegexValidationRule<TRequest, TProperty>(pattern, options, true, description, matchTimeout));

        return this;
    }

    /// <summary>
    /// Requires the value not to match a regular expression.
    /// </summary>
    ///
    /// <param name="pattern">The regular expression pattern.</param>
    /// <param name="options">The regular expression options.</param>
    /// <param name="description">
    /// An optional human-readable pattern description. When set, the failure uses the <c>.description</c> message key with the
    /// description as <c>{0}</c>.
    /// </param>
    /// <param name="matchTimeout">The match timeout, or <c>null</c> for one second.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="pattern"/> is invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="options"/> or <paramref name="matchTimeout"/> is invalid.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> NotRegex(
        string pattern,
        RegexOptions options = RegexOptions.None,
        string? description = null,
        TimeSpan? matchTimeout = null
    )
    {
        _propertyRule.AddRule(new RegexValidationRule<TRequest, TProperty>(pattern, options, false, description, matchTimeout));

        return this;
    }

    /// <summary>
    /// Adds an application-defined validation rule.
    /// </summary>
    ///
    /// <typeparam name="TRule">The custom validation rule type.</typeparam>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Resolves the rule from dependency injection or activates it using
    /// the service provider if unregistered.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> CustomRule<TRule>() where TRule : class, ICustomValidationRule<TRequest, TProperty>
    {
        _propertyRule.AddRule(new CustomValidationRuleAdapter<TRequest, TProperty, TRule>());

        return this;
    }
}
