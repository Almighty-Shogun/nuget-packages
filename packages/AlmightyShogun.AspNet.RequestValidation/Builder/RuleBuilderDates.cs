using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent date, date comparison, and time zone validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires a valid date or date/time value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Date()
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>());

        return this;
    }

    /// <summary>
    /// Requires a date string matching the specified format exactly.
    /// </summary>
    ///
    /// <param name="format">The required date format.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="format"/> is empty or whitespace.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DateFormat(string format)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(format));

        return this;
    }

    /// <summary>
    /// Requires the value to be after the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> After(DateTimeOffset date)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(DateMode.After, date));

        return this;
    }

    /// <summary>
    /// Requires the value to be after the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> After(DateTime date)
    {
        ValidationDate.TryGetDate(date, out DateTimeOffset dateTimeOffset);

        return After(dateTimeOffset);
    }

    /// <summary>
    /// Requires the value to be after another property's date.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The property expression providing the comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// The comparison property must contain a valid date or parseable date string.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> After<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(
            DateMode.After,
            ValidationField<TRequest>.From(compareExpression)
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to be after or equal to the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AfterOrEqual(DateTimeOffset date)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(DateMode.AfterOrEqual, date));

        return this;
    }

    /// <summary>
    /// Requires the value to be after or equal to the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AfterOrEqual(DateTime date)
    {
        ValidationDate.TryGetDate(date, out DateTimeOffset dateTimeOffset);

        return AfterOrEqual(dateTimeOffset);
    }

    /// <summary>
    /// Requires the value to be after or equal to another property's date.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The property expression providing the comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// The comparison property must contain a valid date or parseable date string.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> AfterOrEqual<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(
            DateMode.AfterOrEqual,
            ValidationField<TRequest>.From(compareExpression)
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to be before the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Before(DateTimeOffset date)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(DateMode.Before, date));

        return this;
    }

    /// <summary>
    /// Requires the value to be before the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Before(DateTime date)
    {
        ValidationDate.TryGetDate(date, out DateTimeOffset dateTimeOffset);

        return Before(dateTimeOffset);
    }

    /// <summary>
    /// Requires the value to be before another property's date.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The property expression providing the comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// The comparison property must contain a valid date or parseable date string.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Before<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(
            DateMode.Before,
            ValidationField<TRequest>.From(compareExpression)
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to be before or equal to the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> BeforeOrEqual(DateTimeOffset date)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(DateMode.BeforeOrEqual, date));

        return this;
    }

    /// <summary>
    /// Requires the value to be before or equal to the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> BeforeOrEqual(DateTime date)
    {
        ValidationDate.TryGetDate(date, out DateTimeOffset dateTimeOffset);

        return BeforeOrEqual(dateTimeOffset);
    }

    /// <summary>
    /// Requires the value to be before or equal to another property's date.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The property expression providing the comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// The comparison property must contain a valid date or parseable date string.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> BeforeOrEqual<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(
            DateMode.BeforeOrEqual,
            ValidationField<TRequest>.From(compareExpression)
        ));

        return this;
    }

    /// <summary>
    /// Requires the value to fall on the same UTC calendar date as the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DateEquals(DateTimeOffset date)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(DateMode.Equals, date));

        return this;
    }

    /// <summary>
    /// Requires the value to fall, in UTC, on the calendar date of the specified date.
    /// </summary>
    ///
    /// <param name="date">The fixed comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// A local or unspecified value, such as <see cref="DateTime.Today"/>, is compared by its own calendar date, not by its UTC
    /// instant.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DateEquals(DateTime date) => DateEquals(date.Kind is DateTimeKind.Utc
        ? new DateTimeOffset(date)
        : new DateTimeOffset(DateTime.SpecifyKind(date.Date, DateTimeKind.Utc)));

    /// <summary>
    /// Requires the value to fall on the same UTC calendar date as another property's date.
    /// </summary>
    ///
    /// <typeparam name="TCompare">The compared property type.</typeparam>
    /// <param name="compareExpression">The property expression providing the comparison date.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not reference a direct request property.
    /// </exception>
    ///
    /// <remarks>
    /// The comparison property must contain a valid date or parseable date string.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DateEquals<TCompare>(Expression<Func<TRequest, TCompare>> compareExpression)
    {
        _propertyRule.AddRule(new DateValidationRule<TRequest, TProperty>(
            DateMode.Equals,
            ValidationField<TRequest>.From(compareExpression)
        ));

        return this;
    }

    /// <summary>
    /// Requires a valid time zone identifier.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Timezone()
    {
        _propertyRule.AddRule(new TimezoneValidationRule<TRequest, TProperty>());

        return this;
    }
}
