namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent numeric, size, and digit count validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires a numeric value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Numeric()
    {
        _propertyRule.AddRule(new NumberValidationRule<TRequest, TProperty>(NumberMode.Numeric));

        return this;
    }

    /// <summary>
    /// Requires an integer value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Integer()
    {
        _propertyRule.AddRule(new NumberValidationRule<TRequest, TProperty>(NumberMode.Integer));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to meet the specified minimum.
    /// </summary>
    ///
    /// <param name="min">The inclusive minimum.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Min(decimal min)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.Min, min));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value not to exceed the specified maximum.
    /// </summary>
    ///
    /// <param name="max">The inclusive maximum.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Max(decimal max)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.Max, max));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to fall within the specified inclusive range.
    /// </summary>
    ///
    /// <param name="min">The minimum size or value.</param>
    /// <param name="max">The maximum size or value.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="min"/> is greater than <paramref name="max"/>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Between(decimal min, decimal max)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);

        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.Between, min, max));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to equal the specified amount.
    /// </summary>
    ///
    /// <param name="size">The required size or value.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Size(decimal size)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.Size, size));

        return this;
    }

    /// <summary>
    /// Requires a numeric value with exactly the specified number of decimal places.
    /// </summary>
    ///
    /// <param name="places">The required decimal place count.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Decimal(int places)
    {
        _propertyRule.AddRule(new NumberValidationRule<TRequest, TProperty>(NumberMode.DecimalPlaces, places));

        return this;
    }

    /// <summary>
    /// Requires exactly the specified number of digits.
    /// </summary>
    ///
    /// <param name="digits">The required digit count, including leading zeroes in strings.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Digits(int digits)
    {
        _propertyRule.AddRule(new DigitCountValidationRule<TRequest, TProperty>(DigitMode.Exact, digits));

        return this;
    }

    /// <summary>
    /// Requires the digit count to fall within the specified inclusive range.
    /// </summary>
    ///
    /// <param name="min">The minimum digit count.</param>
    /// <param name="max">The maximum digit count.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="min"/> is greater than <paramref name="max"/>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> DigitsBetween(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);

        _propertyRule.AddRule(new DigitCountValidationRule<TRequest, TProperty>(DigitMode.Between, min, max));

        return this;
    }

    /// <summary>
    /// Requires at least the specified number of digits.
    /// </summary>
    ///
    /// <param name="min">The minimum digit count.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MinDigits(int min)
    {
        _propertyRule.AddRule(new DigitCountValidationRule<TRequest, TProperty>(DigitMode.Min, min));

        return this;
    }

    /// <summary>
    /// Requires at most the specified number of digits.
    /// </summary>
    ///
    /// <param name="max">The maximum digit count.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MaxDigits(int max)
    {
        _propertyRule.AddRule(new DigitCountValidationRule<TRequest, TProperty>(DigitMode.Max, max));

        return this;
    }

    /// <summary>
    /// Requires a numeric value to be a multiple of the specified number.
    /// </summary>
    ///
    /// <param name="multipleOf">The divisor.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MultipleOf(decimal multipleOf)
    {
        _propertyRule.AddRule(new NumberValidationRule<TRequest, TProperty>(NumberMode.MultipleOf, multipleOf));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to exceed the specified amount.
    /// </summary>
    ///
    /// <param name="value">The exclusive lower bound.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> GreaterThan(decimal value)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.GreaterThan, value));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to be greater than or equal to the specified amount.
    /// </summary>
    ///
    /// <param name="value">The inclusive lower bound.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> GreaterThanOrEqual(decimal value)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.GreaterThanOrEqual, value));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to be less than the specified amount.
    /// </summary>
    ///
    /// <param name="value">The exclusive upper bound.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> LessThan(decimal value)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.LessThan, value));

        return this;
    }

    /// <summary>
    /// Requires the size or numeric value to be less than or equal to the specified amount.
    /// </summary>
    ///
    /// <param name="value">The inclusive upper bound.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> LessThanOrEqual(decimal value)
    {
        _propertyRule.AddRule(new ComparableSizeValidationRule<TRequest, TProperty>(ComparableSizeMode.LessThanOrEqual, value));

        return this;
    }
}
