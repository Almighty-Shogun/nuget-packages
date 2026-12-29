using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent presence and conditional presence validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires a non-empty value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Null values, empty or whitespace-only strings, empty collections, and zero-length files are rejected.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Required()
    {
        _propertyRule.AddRule(new PresenceValidationRule<TRequest, TProperty>(PresenceMode.Required));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that trigger the requirement; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredIf<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Required,
            ConditionMode.If,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value unless another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that skip the requirement; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredUnless<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Required,
            ConditionMode.Unless,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when another property contains an accepted value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <remarks>
    /// Accepted values include <c>true</c>, <c>yes</c>, <c>on</c>, and <c>1</c>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredIfAccepted<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new ConditionalStateValidationRule<TRequest, TProperty, TCompare>(
            ConditionalStateTargetMode.Required,
            ConditionalStateMode.Accepted,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when another property contains a declined value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <remarks>
    /// Declined values include <c>false</c>, <c>no</c>, <c>off</c>, and <c>0</c>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredIfDeclined<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new ConditionalStateValidationRule<TRequest, TProperty, TCompare>(
            ConditionalStateTargetMode.Required,
            ConditionalStateMode.Declined,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when any specified property is non-empty.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredWith(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Required,
            MultiFieldPresenceTriggerMode.WithAny,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when all specified properties are non-empty.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredWithAll(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Required,
            MultiFieldPresenceTriggerMode.WithAll,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when any specified property is empty.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredWithout(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Required,
            MultiFieldPresenceTriggerMode.WithoutAny,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when all specified properties are empty.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> RequiredWithoutAll(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Required,
            MultiFieldPresenceTriggerMode.WithoutAll,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-empty value when the property is not null.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Filled()
    {
        _propertyRule.AddRule(new PresenceValidationRule<TRequest, TProperty>(PresenceMode.Filled));

        return this;
    }

    /// <summary>
    /// Requires a non-null value, allowing empty values.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Evaluates the bound property value rather than whether the client submitted the field.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Present()
    {
        _propertyRule.AddRule(new PresenceValidationRule<TRequest, TProperty>(PresenceMode.Present));

        return this;
    }

    /// <summary>
    /// Requires a non-null value when another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that trigger the requirement; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PresentIf<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Present,
            ConditionMode.If,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-null value unless another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that skip the requirement; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PresentUnless<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Present,
            ConditionMode.Unless,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-null value when any specified property is non-null.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PresentWith(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Present,
            MultiFieldPresenceTriggerMode.WithAny,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a non-null value when all specified properties are non-null.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> PresentWithAll(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Present,
            MultiFieldPresenceTriggerMode.WithAll,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a null value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Does not distinguish omitted fields from explicitly submitted null values.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Missing()
    {
        _propertyRule.AddRule(new PresenceValidationRule<TRequest, TProperty>(PresenceMode.Missing));

        return this;
    }

    /// <summary>
    /// Requires a null value when another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that trigger the requirement; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MissingIf<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Missing,
            ConditionMode.If,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a null value unless another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that skip the requirement; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MissingUnless<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Missing,
            ConditionMode.Unless,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires a null value when any specified property is non-null.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MissingWith(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Missing,
            MultiFieldPresenceTriggerMode.WithAny,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires a null value when all specified properties are non-null.
    /// </summary>
    ///
    /// <param name="compareExpressions">The controlling property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MissingWithAll(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Missing,
            MultiFieldPresenceTriggerMode.WithAll,
            compareExpressions
        ));

        return this;
    }

    /// <summary>
    /// Requires an empty or null value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Prohibited()
    {
        _propertyRule.AddRule(new PresenceValidationRule<TRequest, TProperty>(PresenceMode.Prohibited));

        return this;
    }

    /// <summary>
    /// Requires an empty or null value when another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that trigger prohibition; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> ProhibitedIf<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Prohibited,
            ConditionMode.If,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires an empty or null value unless another property equals any specified value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    /// <param name="values">The values that skip prohibition; <c>null</c> matches only a null property.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request, or <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Uses object equality.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> ProhibitedUnless<TCompare>(
        Expression<Func<TRequest, TCompare>> compareExpression,
        params TCompare?[]? values
    )
    {
        _propertyRule.AddRule(new ConditionalValidationRule<TRequest, TProperty, TCompare>(
            ConditionalTargetMode.Prohibited,
            ConditionMode.Unless,
            compareExpression,
            values
        ));

        return this;
    }

    /// <summary>
    /// Requires an empty or null value when another property contains an accepted value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> ProhibitedIfAccepted<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new ConditionalStateValidationRule<TRequest, TProperty, TCompare>(
            ConditionalStateTargetMode.Prohibited,
            ConditionalStateMode.Accepted,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires an empty or null value when another property contains a declined value.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The controlling property type.</typeparam>
    /// <param name="compareExpression">The controlling property expression.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> ProhibitedIfDeclined<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new ConditionalStateValidationRule<TRequest, TProperty, TCompare>(
            ConditionalStateTargetMode.Prohibited,
            ConditionalStateMode.Declined,
            compareExpression
        ));

        return this;
    }

    /// <summary>
    /// Requires all specified properties to be empty when this property is non-empty.
    /// </summary>
    ///
    /// <param name="compareExpressions">The prohibited property expressions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression in <paramref name="compareExpressions"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Prohibits(params Expression<Func<TRequest, object?>>[] compareExpressions)
    {
        _propertyRule.AddRule(new MultiFieldPresenceValidationRule<TRequest, TProperty>(
            MultiFieldPresenceTargetMode.Prohibits,
            MultiFieldPresenceTriggerMode.Prohibits,
            compareExpressions
        ));

        return this;
    }
}
